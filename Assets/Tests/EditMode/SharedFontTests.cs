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
using GameUiTextKeys = Hackathon26Win07.Contracts.Game.GameUiTextKeys;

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
        const string Pop = "Pop SDF";
        // Pop SDF に無くてよい75字（Assets/Fonts/README.md）。68字は見出しで補い、見出しにも無い7字は本文で出る
        const string PopFilledByHeading = "†‡‰※℃\u212B⇒⇔∀∂∃∇∈∋√∝∞∠∧∨∩∪∫∬∴∵∽≒≠≡≦≧≪≫⊂⊃⊆⊇⊥⌒■□▲△▼▽◆◇○◎●◯★☆♭♯〒＂＃＄＇＊－＜＞＿｜￥";
        const string PopFilledByBody = "‖〓゛゜＾｀￣";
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
        [TestCase(Pop)]
        public void TextJsonIsCovered(string fontName)
        {
            const string path = ContentFiles.ResourcesDirectory + "/text.json";
            string text = Regex.Replace(File.ReadAllText(path), @"\\u([0-9A-Fa-f]{4})",
                m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber)).ToString());
            AssertCovered(fontName, new[] { (path, text) });
        }

        // 開始・終了の合図は数字の書体で出す。上の検査は見出しと本文だけを見るので、文言を変えたときの漏れをここで見つける
        [TestCase(GameUiTextKeys.SignalReady)]
        [TestCase(GameUiTextKeys.SignalGo)]
        [TestCase(GameUiTextKeys.SignalFinish)]
        public void SignalTextsAreCoveredByNumberFont(string key)
        {
            ContentData content = ContentData.Read(ContentFiles.ReadFrom(ContentFiles.ResourcesDirectory));
            string text = content.Text.Ui[key];
            Assert.That(text, Is.Not.Empty, key);
            AssertCovered(HudNumber, new[] { ($"text.json の {key}", text) });
        }

        [TestCase(Heading)]
        [TestCase(Body)]
        [TestCase(Pop)]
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
            AssertPrefabTextsCovered(fontName, texts);
        }

        static void AssertPrefabTextsCovered(string fontName, IReadOnlyCollection<(string source, string text)> texts)
        {
            // 表示時に文言を設定する Prefab は、保存時の文言がすべて空でもよい。
            Assert.That(texts.Count, Is.GreaterThan(0), "Prefab の文字部品が1件も見つからない");
            AssertCovered(fontName, texts);
        }

        // 上の検査は見出しと本文だけを見る。保存した文言を、その部品に割り当てた書体（数字を含む）で見る
        [TestCaseSource(nameof(FontNames))]
        public void PrefabTextsAreCoveredByAssignedFont(string fontName)
        {
            TMP_FontAsset fontAsset = LoadFont(fontName);
            var texts = new List<(string source, string text)>();
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                texts.AddRange(prefab.GetComponentsInChildren<TMP_Text>(true)
                    .Where(x => x.font == fontAsset)
                    .Select(x => ($"{path} の {x.name}", x.text)));
            }
            // Pop SDF は、画面（W73〜W76）が割り当てるまで、使う Prefab が無い
            if (fontName == Pop && texts.Count == 0)
                Assert.Ignore("Pop SDF を使う Prefab がまだ無い（W73〜W76 が割り当てる）");
            AssertPrefabTextsCovered(fontName, texts);
        }

        [Test]
        public void PrefabTextCheckRequiresComponents()
        {
            var error = Assert.Throws<AssertionException>(() =>
                AssertPrefabTextsCovered(Body, Array.Empty<(string, string)>()));
            Assert.That(error.Message, Does.Contain("文字部品"));
        }

        [Test]
        public void PrefabTextCheckAllowsAllLabelsToBeEmpty()
        {
            AssertPrefabTextsCovered(Body, new[] { ("Score", ""), ("Time", "") });
        }

        [Test]
        public void PrefabTextCheckReportsUncoveredLabel()
        {
            var error = Assert.Throws<AssertionException>(() =>
                AssertPrefabTextsCovered(Body, new[] { ("Score", ""), ("Time", "\U0010FFFF") }));
            Assert.That(error.Message, Does.Contain("U+10FFFF"));
            Assert.That(error.Message, Does.Contain("Time"));
        }

        [TestCase(Heading)]
        [TestCase(HudNumber)]
        [TestCase(Body)]
        [TestCase(Pop)]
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
            string known = ToText(SharedFontBuilder.ToCodePoints(definition.KnownMissing));
            Assert.That(missing, Is.EqualTo(known), $"{fontName} に無い字が、記録（KnownMissing）と違う");
            if (known.Length == 0) return;
            string fallbackName = definition.FallbackAssetName ?? Body;
            ISet<uint> fallback = Contained(fallbackName);
            string rest = ToText(SharedFontBuilder.ToCodePoints(known).Where(c => !fallback.Contains(c)));
            // 補う先にも無い字は、TMP が最後に探す既定フォント（本文）で出る
            AssertCovered(Body, new[] { ($"{fontName} にも {fallbackName} にも無い字", rest) });
        }

        // common.txt から誤って消した字は、一覧と Font Asset の両方から消えるので、上のテストでは分からない。
        // SharedFontJoyoKanji.txt は、common.txt と別に持つ常用漢字（2010年）の一覧。
        // Unicode の Unihan（kJoyoKanji）から作り、共通フォントに収録していない 𠮟 だけを許容字体の 叱 に替えた
        [TestCase(Heading)]
        [TestCase(Body)]
        [TestCase(Pop)]
        public void CharacterListHasKanaAndJoyoKanji(string fontName)
        {
            string path = Definition(fontName).CharacterListPath;
            var listed = new HashSet<uint>(SharedFontBuilder.ReadCharacters(path));
            uint[] joyo = SharedFontBuilder.ReadCharacters(TemporaryParent + "/SharedFontJoyoKanji.txt");
            Assert.That(joyo, Has.Length.EqualTo(2136), "常用漢字の一覧が欠けている");

            string report = MissingReport(path, listed, new[]
            {
                ("英数字と基本の記号", Characters(0x20, 0x7E)),
                ("ひらがな", Characters(0x3041, 0x3096)),
                ("カタカナ", Characters(0x30A1, 0x30FA)),
                ("常用漢字", ToText(joyo)),
            });
            Assert.That(report, Is.Empty, report);
        }

        // 登録があっても、中身が空の字や仮の箱の字は、そのまま描かれてしまう
        [TestCaseSource(nameof(FontNames))]
        public void RegisteredCharactersHaveShape(string fontName)
        {
            Assert.That(ToText(SharedFontGlyphCheck.FindBroken(LoadFont(fontName))), Is.Empty,
                $"{fontName} に、中身が空か仮の箱の字がある。SharedFontDefinition の KnownMissing に足して作り直す（Assets/Fonts/README.md）");
        }

        // 実際に文字を置いて、TMP が選ぶ Font Asset を確かめる。見出しに無い字は、TMP が最後に探す既定フォント（本文）で出る。
        // Pop SDF に無い字は見出しで補い、見出しにも無い7字は本文で出る
        [TestCase(HudNumber, "×", Heading)]
        [TestCase(Heading, "‖〓゛゜＋＾｀￣", Body)]
        [TestCase(Body, "―\u212Bゕゖ剝塡頰＄－～", Heading)]
        [TestCase(Pop, PopFilledByHeading, Heading)]
        [TestCase(Pop, PopFilledByBody, Body)]
        public void MissingCharactersAreDrawnByOtherFont(string fontName, string characters, string expectedFont)
        {
            var gameObject = new GameObject("W47") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var label = gameObject.AddComponent<TextMeshPro>();
                label.font = LoadFont(fontName);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.text = characters;
                label.ForceMeshUpdate();
                Assert.That(label.textInfo.characterCount, Is.EqualTo(characters.Length));
                for (int i = 0; i < characters.Length; i++)
                {
                    TMP_CharacterInfo info = label.textInfo.characterInfo[i];
                    Assert.That(info.character, Is.EqualTo(characters[i]), "ほかの字（□ など）に置き換わった");
                    Assert.That(info.fontAsset.name, Is.EqualTo(expectedFont), characters[i].ToString());
                    Assert.That(info.isVisible, Is.True, characters[i].ToString());
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        // ContainedOrFilled は KnownMissing のうち見出しにある字を足りている字に数えるので、KnownMissing をここで決まった字に縛る（事後審査 M04 B2）。
        // 縛らないと、Pop SDF から本文の字（あ など）を落として KnownMissing に足しても、ほかの試験は通ってしまう
        [Test]
        public void PopKnownMissingIsOnlyTheFixedSymbols()
        {
            string expected = ToText(SharedFontBuilder.ToCodePoints(PopFilledByHeading + PopFilledByBody));
            Assert.That(expected, Has.Length.EqualTo(75));
            Assert.That(ToText(SharedFontBuilder.ToCodePoints(Definition(Pop).KnownMissing)), Is.EqualTo(expected),
                "Pop SDF に無くてよい字は、見出しで補う68字と本文で出る7字だけ。本文の字を KnownMissing に足さない（Assets/Fonts/README.md）");
        }

        [Test]
        public void NumberFontHasAsciiAndSymbols()
        {
            AssertCovered(HudNumber, new[] { ("英数字と基本の記号", Characters(0x20, 0x7E)) });
            // 書体の × は仮の箱の形なので入れない。入れると、見出しの書体で補われなくなる
            Assert.That(LoadFont(HudNumber).characterTable.Select(x => x.unicode), Has.No.Member((uint)'×'));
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
            Assert.That(atlas.isReadable, Is.False, "ビルドでアトラスがメモリに二重に載る");

            // 「Londrina Solid」は予約名なので、作ったものの名前に使わない（OFL 1.1 の条件3）
            IEnumerable<string> names = new[]
                { fontAsset.name, atlas.name, fontAsset.material.name, fontAsset.faceInfo.familyName }
                .Concat(PresetPaths().Select(Path.GetFileNameWithoutExtension));
            foreach (string name in names) Assert.That(name, Does.Not.Contain("londrina").IgnoreCase);
        }

        [Test]
        public void OnlyFourFontAssetsExist()
        {
            string[] paths = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.StartsWith("Assets/_Sandbox/", StringComparison.Ordinal)).ToArray();
            Assert.That(paths, Is.EquivalentTo(new[]
            {
                "Assets/Fonts/Heading SDF.asset", "Assets/Fonts/HudNumber SDF.asset", "Assets/Fonts/Body SDF.asset",
                "Assets/Fonts/Pop SDF.asset",
            }), "1書体につき Font Asset は1つ。ふちや影の違いはマテリアルプリセットで作る");
        }

        [Test]
        public void FallbackOrderHasNoCycle()
        {
            Assert.That(Fallbacks(LoadFont(HudNumber)), Is.EqualTo(new[] { LoadFont(Heading) }));
            Assert.That(Fallbacks(LoadFont(Body)), Is.EqualTo(new[] { LoadFont(Heading) }));
            Assert.That(Fallbacks(LoadFont(Pop)), Is.EqualTo(new[] { LoadFont(Heading) }));
            Assert.That(Fallbacks(LoadFont(Heading)), Is.Empty);
            Assert.That(TMP_Settings.fallbackFontAssets == null || TMP_Settings.fallbackFontAssets.Count == 0, Is.True);
            foreach (string fontName in FontNames()) AssertNoCycle(LoadFont(fontName), new List<TMP_FontAsset>());
        }

        // ---- プリセットと初期設定 ----

        // 大きさ・ふち・影は、決まった見た目（KURABE.md 3章）の 3840×2160 の px
        [TestCase(Heading, "Outline", 71.8f, 7.2f, 10.2f, "FFFFFF")]
        [TestCase(Heading, "Outline 91", 91.2f, 7.2f, 10.2f, "FFFFFF")]
        [TestCase(Heading, "Outline 65", 64.8f, 7.2f, 10.2f, "FFFFFF")]
        [TestCase(Heading, "Outline 80", 80f, 7.2f, 0f, "FFFFFF")]
        [TestCase(HudNumber, "Outline", 93.6f, 7.2f, 12f, "FFD28E")]
        [TestCase(HudNumber, "Outline 145", 145.1f, 7.2f, 12f, "FFD28E")]
        [TestCase(HudNumber, "Outline 62", 61.8f, 7.2f, 12f, "FFD28E")]
        // 開始の合図（W56）。GO! の大きさで、字の高さ（388.8px）に対してふち5%、影は真下へ9.5%
        [TestCase(HudNumber, "Outline Signal", 540f, 19.44f, 36.936f, "FFFFFF", "39239E", 0f)]
        public void PresetsKeepStyleAndAtlas(string fontName, string presetName, float size, float edge, float shadow,
            string face, string edgeColor = "3A22A6", float shadowRight = float.NaN)
        {
            TMP_FontAsset fontAsset = LoadFont(fontName);
            string path = $"Assets/Fonts/Materials/{fontName} - {presetName}.mat";
            var preset = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.That(preset != null, Is.True, "プリセットが無い: " + path);
            Assert.That(preset.shader.name, Is.EqualTo("TextMeshPro/Distance Field"));
            Assert.That(preset.GetTexture("_MainTex"), Is.EqualTo(fontAsset.atlasTextures[0]));
            Assert.That(preset.GetFloat("_GradientScale"), Is.EqualTo(fontAsset.atlasPadding + 1));
            Assert.That(preset.IsKeywordEnabled("OUTLINE_ON"), Is.True);
            Assert.That(preset.IsKeywordEnabled("UNDERLAY_ON"), Is.True);
            Assert.That(ColorUtility.ToHtmlStringRGB(preset.GetColor("_FaceColor")), Is.EqualTo(face));
            Assert.That(ColorUtility.ToHtmlStringRGB(preset.GetColor("_OutlineColor")), Is.EqualTo(edgeColor));
            Assert.That(ColorUtility.ToHtmlStringRGB(preset.GetColor("_UnderlayColor")), Is.EqualTo(edgeColor));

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
            // 影は、指定がなければ右へも下と同じだけずれる
            float right = float.IsNaN(shadowRight) ? shadow : shadowRight;
            Assert.That(preset.GetFloat("_UnderlayOffsetX") * ratioC, Is.EqualTo(right / size).Within(0.002f), "影の右へのずれ");
            Assert.That(preset.GetFloat("_UnderlayOffsetY") * ratioC, Is.EqualTo(-shadow / size).Within(0.002f), "影の下へのずれ");
        }

        // 定義から消したプリセットの .mat は、作り直しても更新されない。画面が古い値のまま使い続けないよう、残りを見つける
        [Test]
        public void PresetFilesMatchDefinitions()
        {
            Assert.That(PresetPaths(), Is.EquivalentTo(SharedFontDefinition.All.SelectMany(
                    x => x.Outlines.Select(outline => x.PresetPath(SharedFontDefinition.Directory, outline)))),
                "Materials/ のプリセットが SharedFontDefinition と違う。余る .mat は、使う画面が無いことを確かめてから消す");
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
            Assert.That(TMP_Settings.defaultFontAsset, Is.EqualTo(LoadFont(Body)));
            Assert.That(TMP_Settings.defaultSpriteAsset == null, Is.True);
            string[] extra = AssetDatabase.FindAssets("", new[] { TmpDirectory }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("Examples & Extras") || p.Contains("LiberationSans") || p.Contains("EmojiOne")).ToArray();
            Assert.That(extra, Is.Empty);
        }

        [TestCase("OFL_Kuramubon.txt")]
        [TestCase("OFL_LondrinaSolid.txt")]
        [TestCase("OFL_ZenMaruGothic.txt")]
        [TestCase("OFL_MochiyPopOne.txt")]
        public void LicensesAreBundled(string file)
        {
            string path = SharedFontDefinition.Directory + "/Licenses/" + file;
            Assert.That(File.Exists(path), Is.True, "ライセンスの文が無い: " + path);
            string text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("Copyright"));
            Assert.That(text, Does.Contain("SIL OPEN FONT LICENSE Version 1.1"));
        }

        // ---- 作り直し ----

        // 中身が空の字（見出しの ＋）と、仮の箱の字（数字の ×）は、ファイルを作る前に止める
        [TestCase(Heading, "あ＋", "U+FF0B", "U+3042")]
        [TestCase(HudNumber, "1×", "U+00D7", "U+0031")]
        public void BuildRejectsBrokenCharacters(string fontName, string characters, string broken, string sound)
        {
            CreateTemporaryFolder();
            SharedFontDefinition definition = TemporaryDefinition(fontName, characters);

            var exception = Assert.Throws<InvalidOperationException>(() => SharedFontBuilder.Build(definition, _temporary));
            Assert.That(exception.Message, Does.Contain(broken));
            Assert.That(exception.Message, Does.Not.Contain(sound), "正しく出る字まで、出ないと書いている");
            Assert.That(File.Exists(definition.AssetPath(_temporary)), Is.False, "止める前に Font Asset を作っている");
        }

        // 𠮟（U+20B9F）は char 2つで表す字。2つに分けると、書体に無いと書いても除かれない
        [Test]
        public void BuildSkipsKnownMissingOutsideBmp()
        {
            CreateTemporaryFolder();
            TMP_FontAsset built = SharedFontBuilder.Build(TemporaryDefinition(HudNumber, "1𠮟", "𠮟"), _temporary);
            Assert.That(ToText(built.characterTable.Select(x => x.unicode)), Is.EqualTo("1"));
        }

        // U+256DA は、下の16ビットが 囚（U+56DA）と同じ。囚 と取り違えると、箱の形を見逃す
        [Test]
        public void SquareCharacterIsNotConfusedOutsideBmp()
        {
            CreateTemporaryFolder();
            TMP_FontAsset built = SharedFontBuilder.Build(TemporaryDefinition(Heading, "囚"), _temporary);
            Assert.That(SharedFontGlyphCheck.FindBroken(built), Is.Empty);

            built.characterTable.Single().unicode = 0x256DA;
            Assert.That(SharedFontGlyphCheck.FindBroken(built), Is.EqualTo(new[] { 0x256DAu }));
        }

        // 字を足して作り直すと、中身は新しくなり、GUID・fileID・補う先はそのまま残る
        [Test]
        public void RebuildKeepsGuidAndFileIds()
        {
            CreateTemporaryFolder();
            SharedFontOutline[] outlines = Definition(HudNumber).Outlines.ToArray();
            SharedFontDefinition definition = TemporaryDefinition(HudNumber, "12", "", outlines);
            TMP_FontAsset built = SharedFontBuilder.Build(definition, _temporary);
            string[] first = Identities(definition, built);
            built.fallbackFontAssetTable = new List<TMP_FontAsset> { LoadFont(Heading) };
            EditorUtility.SetDirty(built);
            AssetDatabase.SaveAssetIfDirty(built);

            definition = TemporaryDefinition(HudNumber, "123", "", outlines);
            TMP_FontAsset rebuilt = SharedFontBuilder.Build(definition, _temporary);

            Assert.That(Identities(definition, rebuilt), Is.EqualTo(first));
            Assert.That(ToText(rebuilt.characterTable.Select(x => x.unicode)), Is.EqualTo("123"), "足した字が入っていない");
            Assert.That(SharedFontGlyphCheck.FindBroken(rebuilt), Is.Empty, "アトラスが古いまま");
            Assert.That(Fallbacks(rebuilt), Is.EqualTo(new[] { LoadFont(Heading) }), "補う先が消えた");
            foreach (Material preset in Presets(definition, _temporary))
                Assert.That(preset.GetTexture("_MainTex"), Is.EqualTo(rebuilt.atlasTextures[0]));
            Assert.That(rebuilt.material.GetTexture("_MainTex"), Is.EqualTo(rebuilt.atlasTextures[0]));

            // 既にあるアセットの中身を置き換える経路（BuildAll が通る経路）でも、ファイルに保存する
            AssertSaved(rebuilt);
            AssertSaved(rebuilt.atlasTextures[0]);
            AssertSaved(rebuilt.material);
            foreach (Material preset in Presets(definition, _temporary)) AssertSaved(preset);
        }

        // 作り直しは、作ったアセットだけを保存する。編集中のほかのアセットを勝手に保存しない
        [Test]
        public void BuildSavesOnlyItsOwnAssets()
        {
            CreateTemporaryFolder();
            Material unrelated = CreateUnsavedMaterial(out string unrelatedPath, out string savedText);
            SharedFontDefinition definition = TemporaryDefinition(HudNumber, "12", "", Definition(HudNumber).Outlines.ToArray());

            TMP_FontAsset built = SharedFontBuilder.Build(definition, _temporary);

            AssertStillUnsaved(unrelated, unrelatedPath, savedText);
            AssertSaved(built);
            AssertSaved(built.atlasTextures[0]);
            AssertSaved(built.material);
            foreach (Material preset in Presets(definition, _temporary)) AssertSaved(preset);
        }

        // 補う先の設定も、設定した Font Asset だけを保存する
        [Test]
        public void SetFallbacksSavesOnlyItsOwnAssets()
        {
            CreateTemporaryFolder();
            SharedFontDefinition source = TemporaryDefinition(HudNumber, "1");
            TMP_FontAsset built = SharedFontBuilder.Build(source, _temporary);
            var definition = new SharedFontDefinition(source.AssetName, source.SourcePath, source.CharacterListPath,
                source.SamplingPointSize, source.AtlasPadding, source.AtlasWidth, source.AtlasHeight, "",
                source.FamilyNameOverride, Heading, source.Outlines);
            Material unrelated = CreateUnsavedMaterial(out string unrelatedPath, out string savedText);

            SharedFontBuilder.SetFallbacks(new[] { definition },
                new Dictionary<string, TMP_FontAsset> { { HudNumber, built }, { Heading, LoadFont(Heading) } });

            AssertStillUnsaved(unrelated, unrelatedPath, savedText);
            AssertSaved(built);
            Assert.That(File.ReadAllText(AssetDatabase.GetAssetPath(built)),
                Does.Contain(AssetDatabase.AssetPathToGUID($"Assets/Fonts/{Heading}.asset")), "補う先がファイルに書かれていない");
        }

        // 補う先の名前を引けないときは、どの Font Asset の補う先も変えずに止める（メモリ上でも空にしない）
        [Test]
        public void SetFallbacksChangesNothingWhenNameIsMissing()
        {
            CreateTemporaryFolder();
            SharedFontDefinition source = TemporaryDefinition(HudNumber, "1");
            TMP_FontAsset first = SharedFontBuilder.Build(source, _temporary);
            const string otherName = "W47 Other SDF";
            TMP_FontAsset second = SharedFontBuilder.Build(new SharedFontDefinition(otherName, source.SourcePath,
                source.CharacterListPath, source.SamplingPointSize, source.AtlasPadding, source.AtlasWidth,
                source.AtlasHeight, "", source.FamilyNameOverride, null, source.Outlines), _temporary);
            second.fallbackFontAssetTable = new List<TMP_FontAsset> { LoadFont(Heading) };
            EditorUtility.SetDirty(second);
            AssetDatabase.SaveAssetIfDirty(second);

            var definitions = new[]
            {
                new SharedFontDefinition(HudNumber, source.SourcePath, source.CharacterListPath,
                    source.SamplingPointSize, source.AtlasPadding, source.AtlasWidth, source.AtlasHeight, "",
                    source.FamilyNameOverride, Heading, source.Outlines),
                new SharedFontDefinition(otherName, source.SourcePath, source.CharacterListPath,
                    source.SamplingPointSize, source.AtlasPadding, source.AtlasWidth, source.AtlasHeight, "",
                    source.FamilyNameOverride, "Missing SDF", source.Outlines),
            };
            var built = new Dictionary<string, TMP_FontAsset>
                { { HudNumber, first }, { otherName, second }, { Heading, LoadFont(Heading) } };

            var exception = Assert.Throws<KeyNotFoundException>(() => SharedFontBuilder.SetFallbacks(definitions, built));
            Assert.That(exception.Message, Does.Contain("Missing SDF"));
            Assert.That(Fallbacks(first), Is.Empty, "先に処理した書体の補う先を変えた");
            AssertSaved(first);
            Assert.That(Fallbacks(second), Is.EqualTo(new[] { LoadFont(Heading) }), "補う先をメモリ上で空にした");
            AssertSaved(second);
        }

        // BuildAll はテストから呼べない（本物の Assets/Fonts を書き換える）ので、編集中のほかのアセットまで
        // 保存する SaveAssets() が共通フォントの道具に入っていないことを、ソースで確かめる
        [Test]
        public void SharedFontToolsDoNotSaveAllAssets()
        {
            string[] files = Directory.GetFiles("Assets/Program/EditorTools", "SharedFont*.cs");
            Assert.That(files, Is.Not.Empty, "共通フォントの道具のソースが見つからない");
            foreach (string file in files)
                Assert.That(Regex.IsMatch(File.ReadAllText(file), @"\bSaveAssets\s*\("), Is.False,
                    "SaveAssets() は編集中のほかのアセットまで保存する。SaveAssetIfDirty で作ったものだけを保存する: " + file);
        }

        // ---- 共通 ----
        // 同じアセットでも C# 側のオブジェクトは別になることがあるので、アセットどうしは Is.SameAs でなく Is.EqualTo で比べる

        void CreateTemporaryFolder() => _temporary = AssetDatabase.GUIDToAssetPath(
            AssetDatabase.CreateFolder(TemporaryParent, "W47_" + Guid.NewGuid().ToString("N")));

        // 本物と同じ書体・設定で、収録する字だけを変えた定義。字の一覧は一時フォルダに書く
        SharedFontDefinition TemporaryDefinition(string fontName, string characters, string knownMissing = "",
            params SharedFontOutline[] outlines)
        {
            string list = _temporary + "/characters.txt";
            File.WriteAllText(list, characters);
            SharedFontDefinition source = Definition(fontName);
            return new SharedFontDefinition(source.AssetName, source.SourcePath, list, source.SamplingPointSize,
                source.AtlasPadding, 512, 512, knownMissing, source.FamilyNameOverride, null, outlines);
        }

        // 一時フォルダに保存済みのマテリアルを作り、値を変えて未保存（dirty）にする。保存済みのファイルの中身を返す
        Material CreateUnsavedMaterial(out string path, out string savedText)
        {
            path = _temporary + "/Unrelated.mat";
            var material = new Material(Shader.Find("TextMeshPro/Distance Field"));
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssetIfDirty(material);
            savedText = File.ReadAllText(path);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.375f);
            EditorUtility.SetDirty(material);
            Assert.That(EditorUtility.IsDirty(material), Is.True, "テストの前提: 未保存にできていない");
            return material;
        }

        static void AssertStillUnsaved(Material material, string path, string savedText)
        {
            Assert.That(File.ReadAllText(path), Is.EqualTo(savedText), "関係の無いアセットまで保存した: " + path);
            Assert.That(EditorUtility.IsDirty(material), Is.True, "関係の無いアセットまで保存した: " + path);
        }

        static void AssertSaved(UnityEngine.Object asset) =>
            Assert.That(EditorUtility.IsDirty(asset), Is.False, "保存されていない: " + asset.name);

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

        // HasCharacter と characterLookupTable は、補った字のキャッシュを含むことがあるので使わない。
        // 登録があっても、空白でないのにグリフの大きさが無い字は、入っていないとみなす
        static ISet<uint> Contained(string fontName) =>
            new HashSet<uint>(LoadFont(fontName).characterTable
                .Where(x => char.IsWhiteSpace(char.ConvertFromUtf32((int)x.unicode), 0)
                    || (x.glyph.glyphRect.width > 0 && x.glyph.glyphRect.height > 0))
                .Select(x => x.unicode));

        // Pop SDF に無い記号は、見出しで補う決まり。記録（KnownMissing）にあって見出しに入っている字は、足りない字に数えない
        static ISet<uint> ContainedOrFilled(string fontName)
        {
            ISet<uint> contained = Contained(fontName);
            if (fontName != Pop) return contained;
            ISet<uint> heading = Contained(Heading);
            contained.UnionWith(SharedFontBuilder.ToCodePoints(Definition(Pop).KnownMissing).Where(c => heading.Contains(c)));
            return contained;
        }

        static void AssertCovered(string fontName, IEnumerable<(string source, string text)> texts)
        {
            string report = MissingReport(fontName, ContainedOrFilled(fontName), texts);
            Assert.That(report, Is.Empty, report);
        }

        // 足りない字が無ければ空文字。改行などの制御文字は数えない
        static string MissingReport(string fontName, ISet<uint> contained, IEnumerable<(string source, string text)> texts)
        {
            var sources = new SortedDictionary<uint, SortedSet<string>>();
            foreach ((string source, string text) in texts)
            {
                foreach (uint unicode in SharedFontBuilder.ToCodePoints(text ?? ""))
                {
                    if (unicode <= char.MaxValue && char.IsControl((char)unicode)) continue;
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

        static string Characters(int first, int last) =>
            string.Concat(Enumerable.Range(first, last - first + 1).Select(c => (char)c));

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
