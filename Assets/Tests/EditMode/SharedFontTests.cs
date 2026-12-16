using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hackathon26Win07.EditorTools;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Hackathon26Win07.Tests.EditMode
{
    // W47（#220）：全画面が使う共通フォントと、TMP の初期設定。
    // Assets/Fonts/ と text.json は読むだけで、足りない字を自動で足さない。落ちたら共通フォント管理者に連絡する（Assets/Fonts/README.md）
    [Category("W47")]
    public sealed class SharedFontTests
    {
        const string Heading = "Heading SDF";
        const string HudNumber = "HudNumber SDF";
        const string Body = "Body SDF";
        const string TmpDirectory = "Assets/TextMesh Pro";
        const string TemporaryParent = "Assets/Tests/EditMode";

        string _temporary;

        [TearDown]
        public void TearDown()
        {
            if (_temporary == null) return;
            string directory = _temporary;
            _temporary = null;
            if (!AssetDatabase.DeleteAsset(directory)) Assert.Fail("テスト用のフォルダを消せませんでした: " + directory);
        }

        // ---- 収録 ----

        [TestCase(Heading)]
        [TestCase(Body)]
        public void TextJsonIsCovered(string fontName)
        {
            const string path = ContentFiles.ResourcesDirectory + "/text.json";
            string text = Regex.Replace(File.ReadAllText(path), @"\\u([0-9A-Fa-f]{4})",
                m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber)).ToString());
            AssertCovered(fontName, new[] { (path, text) });
        }

        [TestCase(Heading)]
        [TestCase(Body)]
        public void PrefabTextsAreCovered(string fontName)
        {
            var texts = new List<(string source, string text)>();
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                texts.AddRange(prefab.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                    .Select(x => ($"{path} の {x.name}", x.text)));
                texts.AddRange(prefab.GetComponentsInChildren<TMP_Text>(true)
                    .Select(x => ($"{path} の {x.name}", x.text)));
            }
            Assert.That(texts.Count(x => !string.IsNullOrEmpty(x.text)), Is.GreaterThan(0), "Prefab の固定文言を1件も読めていない");
            AssertCovered(fontName, texts);
        }

        [TestCase(Heading)]
        [TestCase(HudNumber)]
        [TestCase(Body)]
        public void RuntimeTextsAreCovered(string fontName)
        {
            AssertCovered(fontName, new[] { "0123456789", "2:15", "1,240", "--", "100%", "--%" }
                .Select(x => ("実行時に出す文字", x)));
        }

        [TestCaseSource(nameof(FontNames))]
        public void CharacterListsAreCovered(string fontName)
        {
            SharedFontDefinition definition = Definition(fontName);
            ISet<uint> contained = Contained(fontName);
            string missing = ToText(SharedFontBuilder.ReadCharacters(definition.CharacterListPath)
                .Where(c => !contained.Contains(c)));
            string known = ToText(definition.KnownMissing.Select(c => (uint)c));
            Assert.That(missing, Is.EqualTo(known), $"{fontName} に無い字が、記録（KnownMissing）と違う");
            if (known.Length > 0)
                AssertCovered(definition.FallbackAssetName, new[] { ($"{fontName} に無い字", known) });
        }

        [Test]
        public void NumberFontHasAsciiAndSymbols()
        {
            string expected = string.Concat(Enumerable.Range(0x20, 0x7E - 0x20 + 1).Select(c => (char)c)) + "×";
            AssertCovered(HudNumber, new[] { ("英数字と基本の記号", expected) });
        }

        [Test]
        public void MissingReportNamesFontAndCharacter()
        {
            var texts = new[] { ("text.json", "炒める") };
            var contained = new HashSet<uint> { 'め', 'る' };
            string report = MissingReport(Body, contained, texts);
            Assert.That(report, Does.Contain(Body));
            Assert.That(report, Does.Contain("炒"));
            Assert.That(report, Does.Contain("U+7092"));
            Assert.That(report, Does.Contain("text.json"));
            Assert.That(report, Does.Not.Contain("め"), "入っている字まで、足りないと書いている");

            contained.Add('炒');
            Assert.That(MissingReport(Body, contained, texts), Is.Empty);
        }

        // ---- Font Asset ----

        [TestCaseSource(nameof(FontNames))]
        public void FontAssetsAreStaticSingleAtlas(string fontName)
        {
            SharedFontDefinition definition = Definition(fontName);
            TMP_FontAsset fontAsset = LoadFont(fontName);
            Assert.That(fontAsset.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static));
            Assert.That(fontAsset.sourceFontFile == null, Is.True, "元のフォントがビルドに入る");
            Assert.That(fontAsset.isMultiAtlasTexturesEnabled, Is.False);
            Assert.That(fontAsset.atlasTextures, Has.Length.EqualTo(1));

            Texture2D atlas = fontAsset.atlasTextures[0];
            Assert.That(atlas != null, Is.True, "アトラスが保存されていない");
            Assert.That((atlas.width, atlas.height), Is.EqualTo((definition.AtlasWidth, definition.AtlasHeight)));
            Assert.That(AssetDatabase.IsSubAsset(atlas), Is.True);
            Assert.That(AssetDatabase.GetAssetPath(atlas), Is.EqualTo(AssetDatabase.GetAssetPath(fontAsset)));

            // 「Londrina Solid」は予約名なので、作ったものの名前に使わない（OFL 1.1 の条件3）
            IEnumerable<string> names = new[]
                { fontAsset.name, atlas.name, fontAsset.material.name, fontAsset.faceInfo.familyName }
                .Concat(PresetPaths().Select(Path.GetFileNameWithoutExtension));
            foreach (string name in names) Assert.That(name, Does.Not.Contain("londrina").IgnoreCase);
        }

        [Test]
        public void OnlyThreeFontAssetsExist()
        {
            string[] paths = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.StartsWith("Assets/_Sandbox/", StringComparison.Ordinal)).ToArray();
            Assert.That(paths, Is.EquivalentTo(new[]
            {
                "Assets/Fonts/Heading SDF.asset", "Assets/Fonts/HudNumber SDF.asset", "Assets/Fonts/Body SDF.asset",
            }), "1書体につき Font Asset は1つ。ふちや影の違いはマテリアルプリセットで作る");
        }

        [Test]
        public void FallbackOrderHasNoCycle()
        {
            Assert.That(Fallbacks(LoadFont(HudNumber)), Is.EqualTo(new[] { LoadFont(Heading) }));
            Assert.That(Fallbacks(LoadFont(Body)), Is.EqualTo(new[] { LoadFont(Heading) }));
            Assert.That(Fallbacks(LoadFont(Heading)), Is.Empty);
            Assert.That(TMP_Settings.fallbackFontAssets == null || TMP_Settings.fallbackFontAssets.Count == 0, Is.True);
            foreach (string fontName in FontNames()) AssertNoCycle(LoadFont(fontName), new List<TMP_FontAsset>());
        }

        // ---- プリセットと初期設定 ----

        // 大きさ・ふち・影は、決まった見た目（KURABE.md 3章）の 3840×2160 の px
        [TestCase(Heading, "Outline", 71.8f, 7.2f, 10.2f, "FFFFFF")]
        [TestCase(Heading, "Outline 91", 91.2f, 7.2f, 10.2f, "FFFFFF")]
        [TestCase(Heading, "Outline 65", 64.8f, 7.2f, 10.2f, "FFFFFF")]
        [TestCase(HudNumber, "Outline", 93.6f, 7.2f, 12f, "FFD28E")]
        [TestCase(HudNumber, "Outline 145", 145.1f, 7.2f, 12f, "FFD28E")]
        [TestCase(HudNumber, "Outline 62", 61.8f, 7.2f, 12f, "FFD28E")]
        public void PresetsKeepStyleAndAtlas(string fontName, string presetName, float size, float edge, float shadow,
            string face)
        {
            TMP_FontAsset fontAsset = LoadFont(fontName);
            string path = $"Assets/Fonts/Materials/{fontName} - {presetName}.mat";
            var preset = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.That(preset != null, Is.True, "プリセットが無い: " + path);
            Assert.That(preset.shader.name, Is.EqualTo("TextMeshPro/Distance Field"));
            Assert.That(preset.GetTexture("_MainTex"), Is.SameAs(fontAsset.atlasTextures[0]));
            Assert.That(preset.GetFloat("_GradientScale"), Is.EqualTo(fontAsset.atlasPadding + 1));
            Assert.That(preset.IsKeywordEnabled("OUTLINE_ON"), Is.True);
            Assert.That(preset.IsKeywordEnabled("UNDERLAY_ON"), Is.True);
            Assert.That(ColorUtility.ToHtmlStringRGB(preset.GetColor("_FaceColor")), Is.EqualTo(face));
            Assert.That(ColorUtility.ToHtmlStringRGB(preset.GetColor("_OutlineColor")), Is.EqualTo("3A22A6"));
            Assert.That(ColorUtility.ToHtmlStringRGB(preset.GetColor("_UnderlayColor")), Is.EqualTo("3A22A6"));

            float width = preset.GetFloat("_OutlineWidth");
            Assert.That(width, Is.GreaterThan(0f));
            Assert.That(preset.GetFloat("_FaceDilate"), Is.EqualTo(width), "字の太さが変わる");
            Assert.That(preset.GetFloat("_UnderlaySoftness"), Is.Zero);

            // シェーダーが使う値（比率を掛けたもの）を、字の大きさに対する比に直して比べる
            float unit = preset.GetFloat("_GradientScale") / fontAsset.faceInfo.pointSize;
            float ratioA = preset.GetFloat("_ScaleRatioA") * unit;
            float ratioC = preset.GetFloat("_ScaleRatioC") * unit;
            Assert.That(2f * width * ratioA, Is.EqualTo(edge / size).Within(0.002f), "ふちの幅");
            Assert.That(width * ratioA + preset.GetFloat("_UnderlayDilate") * ratioC,
                Is.EqualTo(edge / size).Within(0.002f), "影の太さが、ふちまで含めた形と違う");
            Assert.That(preset.GetFloat("_UnderlayOffsetX") * ratioC, Is.EqualTo(shadow / size).Within(0.002f), "影の右へのずれ");
            Assert.That(preset.GetFloat("_UnderlayOffsetY") * ratioC, Is.EqualTo(-shadow / size).Within(0.002f), "影の下へのずれ");
        }

        [Test]
        public void BodyHasNoOutlineAndNoPreset()
        {
            Material material = LoadFont(Body).material;
            Assert.That(material.IsKeywordEnabled("OUTLINE_ON"), Is.False);
            Assert.That(material.IsKeywordEnabled("UNDERLAY_ON"), Is.False);
            Assert.That(material.GetFloat("_OutlineWidth"), Is.Zero);
            Assert.That(PresetPaths().Where(p => Path.GetFileName(p).StartsWith(Body, StringComparison.Ordinal)), Is.Empty);
        }

        [Test]
        public void TmpSettingsAreMinimal()
        {
            Assert.That(TMP_Settings.instance != null, Is.True, "TMP Settings が無いと、エディタが取り込みを促す");
            Assert.That(TMP_Settings.defaultFontAsset, Is.SameAs(LoadFont(Body)));
            Assert.That(TMP_Settings.defaultSpriteAsset == null, Is.True);
            string[] extra = AssetDatabase.FindAssets("", new[] { TmpDirectory }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("Examples & Extras") || p.Contains("LiberationSans") || p.Contains("EmojiOne")).ToArray();
            Assert.That(extra, Is.Empty);
        }

        [TestCase("OFL_Kuramubon.txt")]
        [TestCase("OFL_LondrinaSolid.txt")]
        [TestCase("OFL_ZenMaruGothic.txt")]
        public void LicensesAreBundled(string file)
        {
            string path = SharedFontDefinition.Directory + "/Licenses/" + file;
            Assert.That(File.Exists(path), Is.True, "ライセンスの文が無い: " + path);
            string text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Copyright"));
            Assert.That(text, Does.Contain("SIL OPEN FONT LICENSE Version 1.1"));
        }

        // ---- 作り直し ----

        [Test]
        public void RebuildKeepsGuidAndFileIds()
        {
            _temporary = AssetDatabase.GUIDToAssetPath(
                AssetDatabase.CreateFolder(TemporaryParent, "W47_" + Guid.NewGuid().ToString("N")));
            SharedFontDefinition definition = Definition(HudNumber);

            string[] first = Identities(definition, SharedFontBuilder.Build(definition, _temporary));
            TMP_FontAsset rebuilt = SharedFontBuilder.Build(definition, _temporary);

            Assert.That(Identities(definition, rebuilt), Is.EqualTo(first));
            foreach (Material preset in Presets(definition, _temporary))
                Assert.That(preset.GetTexture("_MainTex"), Is.SameAs(rebuilt.atlasTextures[0]));
            Assert.That(rebuilt.material.GetTexture("_MainTex"), Is.SameAs(rebuilt.atlasTextures[0]));
        }

        // ---- 共通 ----

        static IEnumerable<string> FontNames() => SharedFontDefinition.All.Select(x => x.AssetName);

        static SharedFontDefinition Definition(string fontName) =>
            SharedFontDefinition.All.Single(x => x.AssetName == fontName);

        static TMP_FontAsset LoadFont(string fontName)
        {
            string path = $"Assets/Fonts/{fontName}.asset";
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            Assert.That(fontAsset != null, Is.True, "Font Asset が無い: " + path);
            return fontAsset;
        }

        // HasCharacter と characterLookupTable は、補った字のキャッシュを含むことがあるので使わない
        static ISet<uint> Contained(string fontName) =>
            new HashSet<uint>(LoadFont(fontName).characterTable.Select(x => x.unicode));

        static void AssertCovered(string fontName, IEnumerable<(string source, string text)> texts)
        {
            string report = MissingReport(fontName, Contained(fontName), texts);
            Assert.That(report, Is.Empty, report);
        }

        // 足りない字が無ければ空文字。改行などの制御文字は数えない
        static string MissingReport(string fontName, ISet<uint> contained, IEnumerable<(string source, string text)> texts)
        {
            var sources = new SortedDictionary<uint, SortedSet<string>>();
            foreach ((string source, string text) in texts)
            {
                for (int i = 0; i < (text?.Length ?? 0); i++)
                {
                    if (char.IsControl(text[i])) continue;
                    uint unicode = (uint)char.ConvertToUtf32(text, i);
                    if (char.IsHighSurrogate(text[i])) i++;
                    if (contained.Contains(unicode)) continue;
                    if (!sources.TryGetValue(unicode, out SortedSet<string> found))
                        sources.Add(unicode, found = new SortedSet<string>(StringComparer.Ordinal));
                    found.Add(source);
                }
            }
            if (sources.Count == 0) return "";
            return $"{fontName} に無い字が {sources.Count} 字ある。共通フォント管理者に連絡する（Assets/Fonts/README.md）\n" +
                string.Join("\n", sources.Select(x =>
                    $"{char.ConvertFromUtf32((int)x.Key)}（U+{x.Key:X4}） 出どころ: {string.Join("、", x.Value)}"));
        }

        static string ToText(IEnumerable<uint> characters) =>
            string.Concat(characters.OrderBy(c => c).Select(c => char.ConvertFromUtf32((int)c)));

        static TMP_FontAsset[] Fallbacks(TMP_FontAsset fontAsset) =>
            fontAsset.fallbackFontAssetTable?.ToArray() ?? Array.Empty<TMP_FontAsset>();

        static void AssertNoCycle(TMP_FontAsset fontAsset, List<TMP_FontAsset> visited)
        {
            Assert.That(visited, Has.No.Member(fontAsset), "補う先が循環している");
            visited.Add(fontAsset);
            foreach (TMP_FontAsset next in Fallbacks(fontAsset)) AssertNoCycle(next, visited);
            visited.RemoveAt(visited.Count - 1);
        }

        static IEnumerable<string> PresetPaths() =>
            AssetDatabase.FindAssets("t:Material", new[] { "Assets/Fonts/Materials" }).Select(AssetDatabase.GUIDToAssetPath);

        static IEnumerable<Material> Presets(SharedFontDefinition definition, string directory) =>
            definition.Outlines.Select(x => AssetDatabase.LoadAssetAtPath<Material>(definition.PresetPath(directory, x)));

        static string[] Identities(SharedFontDefinition definition, TMP_FontAsset fontAsset)
        {
            var objects = new List<UnityEngine.Object> { fontAsset, fontAsset.atlasTextures[0], fontAsset.material };
            objects.AddRange(Presets(definition, DirectoryOf(fontAsset)));
            return objects.Select(x =>
            {
                Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(x, out string guid, out long fileId), Is.True);
                return $"{guid}:{fileId}";
            }).ToArray();
        }

        static string DirectoryOf(TMP_FontAsset fontAsset) =>
            Path.GetDirectoryName(AssetDatabase.GetAssetPath(fontAsset)).Replace('\\', '/');
    }
}
