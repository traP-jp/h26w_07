using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace Hackathon26Win07.EditorTools
{
    // 共通フォント（W47、#220）の Static Font Asset と、ふち・影のプリセットを作り直す。共通フォント管理者だけが使う。
    // 画面の Prefab が GUID と fileID で参照しているので、既にあるアセットは消さず、同じオブジェクトの中身だけを置き換える
    public static class SharedFontBuilder
    {
        const string MenuPath = ContentWindow.MenuRoot + "共通フォントを作り直す（管理者だけ）";
        const string ShaderName = "TextMeshPro/Distance Field";

        [MenuItem(MenuPath, priority = 100)]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("共通フォントを作り直す",
                "全画面が使う共通フォントを作り直す。1回で約70MBの差分になるので、共通フォント管理者だけが行う。",
                "作り直す", "やめる")) return;

            var built = new Dictionary<string, TMP_FontAsset>();
            foreach (SharedFontDefinition definition in SharedFontDefinition.All)
                built.Add(definition.AssetName, Build(definition, SharedFontDefinition.Directory));

            SetFallbacks(SharedFontDefinition.All, built);
            // ここで AssetDatabase.SaveAssets を呼ばない。編集中のほかのアセットまで保存してしまう。
            // Build と SetFallbacks が、作ったものだけを SaveAssetIfDirty で保存する
            Debug.Log("共通フォントを作り直した: " +
                string.Join("、", built.Select(x => $"{x.Key} {x.Value.characterTable.Count}字")));
        }

        // definitions の Font Asset に補う先（Fallback）を設定して保存する。built は名前から Font Asset を引く
        internal static void SetFallbacks(IEnumerable<SharedFontDefinition> definitions,
            IReadOnlyDictionary<string, TMP_FontAsset> built)
        {
            SharedFontDefinition[] list = definitions.ToArray();
            // 名前を引けないときは、どの Font Asset も変える前に止める。途中で止めると、メモリ上でだけ補う先が変わる
            string[] unknown = list.SelectMany(x => new[] { x.AssetName, x.FallbackAssetName })
                .Where(x => x != null && !built.ContainsKey(x)).Distinct().ToArray();
            if (unknown.Length > 0)
                throw new KeyNotFoundException("補う先の設定で、Font Asset を名前から引けない: " + string.Join("、", unknown));

            foreach (SharedFontDefinition definition in list)
            {
                TMP_FontAsset fontAsset = built[definition.AssetName];
                var table = new List<TMP_FontAsset>();
                if (definition.FallbackAssetName != null) table.Add(built[definition.FallbackAssetName]);
                fontAsset.fallbackFontAssetTable = table;
                EditorUtility.SetDirty(fontAsset);
                AssetDatabase.SaveAssetIfDirty(fontAsset);
            }
        }

        // 1書体の Font Asset とプリセットを作る。補う先（Fallback）は変えない
        internal static TMP_FontAsset Build(SharedFontDefinition definition, string outputDirectory)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(definition.SourcePath);
            if (font == null) throw new FileNotFoundException("元のフォントが無い", definition.SourcePath);
            // 影が収まらない設定は、既にあるファイルに触る前に止める
            foreach (SharedFontOutline outline in definition.Outlines) ThrowIfShadowOverflows(definition, outline);

            TMP_FontAsset temporary = TMP_FontAsset.CreateFontAsset(font, definition.SamplingPointSize,
                definition.AtlasPadding, GlyphRenderMode.SDFAA, definition.AtlasWidth, definition.AtlasHeight,
                AtlasPopulationMode.Dynamic, false);
            if (temporary == null) throw new InvalidOperationException("元のフォントを読めない: " + definition.SourcePath);
            Texture2D temporaryAtlas = temporary.atlasTextures[0];
            Material temporaryMaterial = temporary.material;
            try
            {
                uint[] known = ToCodePoints(definition.KnownMissing).ToArray();
                uint[] undrawable = AddCharacters(temporary,
                    ReadCharacters(definition.CharacterListPath).Except(known).ToArray());
                if (undrawable.Length > 0)
                    throw new InvalidOperationException($"{definition.AssetName}: 正しく出ない字がある" +
                        $"（書体に無い、中身が空、仮の箱、アトラスに入り切らない、のどれか）: {Describe(undrawable)}");
                ThrowIfKnownMissingIsDrawable(definition, font, known);

                // Static にすると、元のフォントへの実行時の参照が外れ、ビルドに入らなくなる
                temporary.atlasPopulationMode = AtlasPopulationMode.Static;
                if (definition.FamilyNameOverride != null)
                {
                    FaceInfo faceInfo = temporary.faceInfo;
                    faceInfo.familyName = definition.FamilyNameOverride;
                    temporary.faceInfo = faceInfo;
                }
                temporaryMaterial.shader = FindShader();
                ShaderUtilities.UpdateShaderRatios(temporaryMaterial);

                TMP_FontAsset fontAsset = Save(definition, temporary, outputDirectory);
                // プリセットを全部作り終えてから保存する。途中で例外が出たとき、Font Asset だけが先に保存されないようにする
                List<Material> presets = definition.Outlines
                    .Select(outline => SavePreset(definition, outline, fontAsset, outputDirectory)).ToList();
                // 編集中のほかのアセットまで保存しないよう、SaveAssets を使わず、作ったものだけを保存する
                AssetDatabase.SaveAssetIfDirty(fontAsset);
                foreach (Material preset in presets) AssetDatabase.SaveAssetIfDirty(preset);
                return fontAsset;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temporaryAtlas);
                UnityEngine.Object.DestroyImmediate(temporaryMaterial);
                UnityEngine.Object.DestroyImmediate(temporary);
            }
        }

        // 一覧の改行だけを除く。空白も収録する字として扱う
        internal static uint[] ReadCharacters(string path)
        {
            string text = File.ReadAllText(path, new UTF8Encoding(false, true));
            return ToCodePoints(text).Where(c => c != '\r' && c != '\n').Distinct().OrderBy(c => c).ToArray();
        }

        // 文字列を1字ずつの番号に分ける。𠮟（U+20B9F）のように char 2つで表す字も1字にする
        internal static IEnumerable<uint> ToCodePoints(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                yield return (uint)char.ConvertToUtf32(text, i);
                if (char.IsHighSurrogate(text[i])) i++;
            }
        }

        static TMP_FontAsset Save(SharedFontDefinition definition, TMP_FontAsset temporary, string outputDirectory)
        {
            string path = definition.AssetPath(outputDirectory);
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            Texture2D atlas;
            Material material;
            List<TMP_FontAsset> fallback = null;
            if (fontAsset == null)
            {
                fontAsset = ScriptableObject.CreateInstance<TMP_FontAsset>();
                atlas = new Texture2D(1, 1, TextureFormat.Alpha8, false);
                material = new Material(FindShader());
                AssetDatabase.CreateAsset(fontAsset, path);
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
                AssetDatabase.AddObjectToAsset(material, fontAsset);
            }
            else
            {
                atlas = fontAsset.atlasTextures[0];
                material = fontAsset.material;
                // 下の CopySerialized は、このリスト自体も書き換えるので、写しを取っておく
                fallback = fontAsset.fallbackFontAssetTable?.ToList();
            }

            EditorUtility.CopySerialized(temporary.atlasTextures[0], atlas);
            EditorUtility.CopySerialized(temporary.material, material);
            EditorUtility.CopySerialized(temporary, fontAsset);

            // 写すと一時のオブジェクトを指すので、アセットの中のものにつなぎ直す
            fontAsset.name = definition.AssetName;
            atlas.name = definition.AssetName + " Atlas";
            material.name = definition.AssetName + " Material";
            material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            fontAsset.atlasTextures = new[] { atlas };
            fontAsset.material = material;
            fontAsset.fallbackFontAssetTable = fallback ?? new List<TMP_FontAsset>();

            // 読み取り可のままだと、ビルドでアトラスがメモリに二重に載る
            using (var serializedAtlas = new SerializedObject(atlas))
            {
                serializedAtlas.FindProperty("m_IsReadable").boolValue = false;
                serializedAtlas.ApplyModifiedPropertiesWithoutUndo();
            }
            fontAsset.ReadFontAssetDefinition();
            EditorUtility.SetDirty(atlas);
            EditorUtility.SetDirty(material);
            EditorUtility.SetDirty(fontAsset);
            return fontAsset;
        }

        static Material SavePreset(SharedFontDefinition definition, SharedFontOutline outline, TMP_FontAsset fontAsset,
            string outputDirectory)
        {
            string path = definition.PresetPath(outputDirectory, outline);
            var preset = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (preset == null)
            {
                string directory = outputDirectory + "/Materials";
                if (!AssetDatabase.IsValidFolder(directory)) AssetDatabase.CreateFolder(outputDirectory, "Materials");
                preset = new Material(fontAsset.material);
                AssetDatabase.CreateAsset(preset, path);
            }
            preset.shader = fontAsset.material.shader;
            preset.CopyPropertiesFromMaterial(fontAsset.material);

            preset.EnableKeyword(ShaderUtilities.Keyword_Outline);
            preset.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            preset.SetColor(ShaderUtilities.ID_FaceColor, outline.Face);
            preset.SetColor(ShaderUtilities.ID_OutlineColor, outline.Edge);
            preset.SetColor(ShaderUtilities.ID_UnderlayColor, outline.Edge);

            // TMP は値に比率（_ScaleRatioA・C）を掛けて使うので、px の比（em）になるように割り戻す。
            // ふちは字の内側にも広がるので、同じ値だけ字を太らせて、外側だけに出す
            float unit = definition.SamplingPointSize / (float)(definition.AtlasPadding + 1);
            float edge = outline.EdgeWidth / outline.BaseFontSize;
            float shadow = outline.ShadowOffset / outline.BaseFontSize;
            float width = OutlineWidth(definition, outline);
            preset.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            preset.SetFloat(ShaderUtilities.ID_FaceDilate, width);
            ShaderUtilities.UpdateShaderRatios(preset);
            float ratio = preset.GetFloat(ShaderUtilities.ID_ScaleRatio_C);
            preset.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, outline.ShadowDownOnly ? 0f : shadow * unit / ratio);
            preset.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -shadow * unit / ratio);
            preset.SetFloat(ShaderUtilities.ID_UnderlayDilate, edge * unit / (2f * ratio));
            preset.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
            ShaderUtilities.UpdateShaderRatios(preset);
            if (!Mathf.Approximately(ratio, preset.GetFloat(ShaderUtilities.ID_ScaleRatio_C)))
                throw new InvalidOperationException($"{preset.name}: 影の値が TMP の上限に当たった");
            EditorUtility.SetDirty(preset);
            return preset;
        }

        static float OutlineWidth(SharedFontDefinition definition, SharedFontOutline outline) =>
            outline.EdgeWidth / outline.BaseFontSize * definition.SamplingPointSize / (2f * definition.AtlasPadding);

        // ふちと影が Padding に収まるか。0.8125 は、TMP が太字のために空けておく分を 1 から引いた値
        static void ThrowIfShadowOverflows(SharedFontDefinition definition, SharedFontOutline outline)
        {
            float reach = (outline.ShadowOffset + outline.EdgeWidth / 2f) / outline.BaseFontSize * definition.SamplingPointSize;
            float room = definition.AtlasPadding * (0.8125f - OutlineWidth(definition, outline));
            if (reach > room)
                throw new InvalidOperationException($"{definition.AssetName} - {outline.Name}: " +
                    $"ふちと影が Padding に収まらない（要る {reach:F2}、使える {room:F2}）。Padding を増やす");
        }

        // 字を足し、正しく出ない字を返す
        static uint[] AddCharacters(TMP_FontAsset fontAsset, uint[] characters)
        {
            fontAsset.TryAddCharacters(characters, out uint[] missing, false);
            return (missing ?? Array.Empty<uint>()).Union(SharedFontGlyphCheck.FindBroken(fontAsset)).ToArray();
        }

        // 元のフォントを新しい版に替えたときに、KnownMissing の消し忘れに気づけるようにする
        static void ThrowIfKnownMissingIsDrawable(SharedFontDefinition definition, Font font, uint[] known)
        {
            if (known.Length == 0) return;
            TMP_FontAsset probe = TMP_FontAsset.CreateFontAsset(font, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, false);
            try
            {
                uint[] drawable = known.Except(AddCharacters(probe, known)).ToArray();
                if (drawable.Length > 0)
                    throw new InvalidOperationException(
                        $"{definition.AssetName}: KnownMissing に、正しく出る字がある: {Describe(drawable)}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe.atlasTextures[0]);
                UnityEngine.Object.DestroyImmediate(probe.material);
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        static string Describe(IEnumerable<uint> characters)
        {
            string text = string.Join(" ", characters.OrderBy(c => c)
                .Select(c => $"{char.ConvertFromUtf32((int)c)}(U+{c:X4})"));
            return text.Length == 0 ? "なし" : text;
        }

        static Shader FindShader()
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("TMP のシェーダーが無い: " + ShaderName);
            return shader;
        }
    }
}
