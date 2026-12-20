using System.Collections.Generic;
using UnityEngine;

namespace Hackathon26Win07.EditorTools
{
    // 共通フォント1書体の設定（W47、#220）。1書体につき Font Asset は1つで、画面や大きさの違いでは増やさない。
    // 値を変えたら SharedFontBuilder.BuildAll で作り直す。手順と選んだ理由は Assets/Fonts/README.md
    internal sealed class SharedFontDefinition
    {
        internal const string Directory = "Assets/Fonts";

        // 見出し。ほかの2書体に無い字を補う
        const string HeadingName = "Heading SDF";
        const string CommonCharacters = Directory + "/CharacterSets/common.txt";

        static readonly Color Ink = new Color32(0x3A, 0x22, 0xA6, 0xFF);
        // 開始の合図だけのふちの色（W56）
        static readonly Color SignalInk = new Color32(0x39, 0x23, 0x9E, 0xFF);
        static readonly Color NumberFace = new Color32(0xFF, 0xD2, 0x8E, 0xFF);

        internal static IReadOnlyList<SharedFontDefinition> All { get; } = new[]
        {
            // 字の色は文字側（Vertex Color）で付けるので、Face は白。
            // 無い8字は、書体に登録はあるが中身が空。本文と補い合う循環を作らず、TMP が最後に探す既定フォント（本文）で出す
            new SharedFontDefinition(HeadingName, Directory + "/Source/Kuramubon.otf", CommonCharacters,
                48, 16, 4096, 4096, "‖〓゛゜＋＾｀￣", null, null, new[]
                {
                    new SharedFontOutline("Outline", Color.white, Ink, 29.9f, 3f, 4.25f),    // 料理名
                    new SharedFontOutline("Outline 91", Color.white, Ink, 38f, 3f, 4.25f),   // 鍋の台詞
                    new SharedFontOutline("Outline 65", Color.white, Ink, 27f, 3f, 4.25f),   // 客の反応
                    new SharedFontOutline("Outline 80", Color.white, Ink, 33.33f, 3f, 0f),   // 停止メニューのボタン。影なし
                }),
            // 元の書体名は予約名なので、Font Asset の中の書体名も変える。
            // 書体の × は仮の箱の形なので、一覧に入れず、見出しの書体で補う
            new SharedFontDefinition("HudNumber SDF", Directory + "/Source/LondrinaSolid-Black.ttf",
                Directory + "/CharacterSets/number.txt",
                100, 39, 2048, 1024, "", "HudNumber", HeadingName, new[]
                {
                    new SharedFontOutline("Outline", NumberFace, Ink, 39f, 3f, 5f),          // 得点
                    new SharedFontOutline("Outline 145", NumberFace, Ink, 60.45f, 3f, 5f),   // 営業の残り時間
                    new SharedFontOutline("Outline 62", NumberFace, Ink, 25.74f, 3f, 5f),    // 注文の残り時間
                    // 開始の合図。ふちと影は字の大きさに比例させるので、Ready?（330）と GO!（540）で共用する。
                    // 白く光らせるため Face は白にし、色は文字側（Vertex Color）で付ける
                    new SharedFontOutline("Outline Signal", Color.white, SignalInk, 225f, 8.1f, 15.39f,
                        shadowDownOnly: true),
                }),
            // 本文はふちも影も付けないので、プリセットを作らず Font Asset のマテリアルをそのまま使う。
            // \u212B（Å）は、見た目が同じ U+00C5 と取り違えないよう番号で書く
            new SharedFontDefinition("Body SDF", Directory + "/Source/ZenMaruGothic-Bold.ttf", CommonCharacters,
                68, 6, 4096, 4096, "―\u212Bゕゖ剝塡頰＄－～", null, HeadingName, new SharedFontOutline[0]),
            // ボタン・見出し・項目名（W72、v1.1 の「v2 カプセル統一」の画面）。ふちも影も付けない。
            // 書体に無い75字（記号）は見出しの書体で補う
            new SharedFontDefinition("Pop SDF", Directory + "/Source/MochiyPopOne-Regular.ttf", CommonCharacters,
                60, 6, 4096, 4096,
                "‖†‡‰※℃\u212B⇒⇔∀∂∃∇∈∋√∝∞∠∧∨∩∪∫∬∴∵∽≒≠≡≦≧≪≫⊂⊃⊆⊇⊥⌒■□▲△▼▽◆◇○◎●◯★☆♭♯〒〓゛゜＂＃＄＇＊－＜＞＾＿｀｜￣￥",
                null, HeadingName, new SharedFontOutline[0]),
        };

        internal SharedFontDefinition(string assetName, string sourcePath, string characterListPath,
            int samplingPointSize, int atlasPadding, int atlasWidth, int atlasHeight,
            string knownMissing, string familyNameOverride, string fallbackAssetName,
            IReadOnlyList<SharedFontOutline> outlines)
        {
            AssetName = assetName;
            SourcePath = sourcePath;
            CharacterListPath = characterListPath;
            SamplingPointSize = samplingPointSize;
            AtlasPadding = atlasPadding;
            AtlasWidth = atlasWidth;
            AtlasHeight = atlasHeight;
            KnownMissing = knownMissing;
            FamilyNameOverride = familyNameOverride;
            FallbackAssetName = fallbackAssetName;
            Outlines = outlines;
        }

        internal string AssetName { get; }
        internal string SourcePath { get; }
        internal string CharacterListPath { get; }
        internal int SamplingPointSize { get; }
        internal int AtlasPadding { get; }
        internal int AtlasWidth { get; }
        internal int AtlasHeight { get; }

        // 一覧にあるが、書体に無いか、正しく出ない（中身が空・仮の箱）と分かっている字。Font Asset に入れず、ほかの書体で補う
        internal string KnownMissing { get; }

        // null なら、書体名を変えない
        internal string FamilyNameOverride { get; }

        // 無い字を補う Font Asset。null なら設定せず、TMP の既定フォント（Body SDF）だけで補う
        internal string FallbackAssetName { get; }

        // 空なら、プリセットを作らない
        internal IReadOnlyList<SharedFontOutline> Outlines { get; }

        internal string AssetPath(string directory) => $"{directory}/{AssetName}.asset";

        internal string PresetPath(string directory, SharedFontOutline outline) =>
            $"{directory}/Materials/{AssetName} - {outline.Name}.mat";
    }

    // ふちと影のプリセット1つ。TMP のふちは字の大きさに比例して太るので、同じ太さにするために使う大きさごとに作る。
    // 後ろの3つは 1600×900 のモックの px（3840×2160 では 2.4 倍）。影は右と下へ同じ長さだけずらし、ぼかさない。
    // shadowDownOnly なら、影を真下にだけずらす
    internal sealed class SharedFontOutline
    {
        internal SharedFontOutline(string name, Color face, Color edge, float baseFontSize, float edgeWidth,
            float shadowOffset, bool shadowDownOnly = false)
        {
            Name = name;
            Face = face;
            Edge = edge;
            BaseFontSize = baseFontSize;
            EdgeWidth = edgeWidth;
            ShadowOffset = shadowOffset;
            ShadowDownOnly = shadowDownOnly;
        }

        internal string Name { get; }
        internal Color Face { get; }
        internal Color Edge { get; }
        internal float BaseFontSize { get; }
        internal float EdgeWidth { get; }
        internal float ShadowOffset { get; }
        internal bool ShadowDownOnly { get; }
    }
}
