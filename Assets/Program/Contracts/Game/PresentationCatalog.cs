using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Game.Core;

namespace Hackathon26Win07.Contracts.Game
{
    // 画像はパスで渡す。Sprite の生成とキャッシュは Infrastructure.Content が担う。
    public sealed class SlotVisual
    {
        public string Image { get; }
        public float Scale { get; }
        public Vector2F Pivot { get; }
        public int Order { get; }
        public float Elevation { get; }
        public bool Shadow { get; }
        // 画像が未設定または見つからないときに使う、3840×2160 の原画上の寸法（Scale 適用前）。
        public int DummyWidthPx { get; }
        public int DummyHeightPx { get; }

        public SlotVisual(string image, float scale, Vector2F pivot, int order, float elevation, bool shadow,
            int dummyWidthPx, int dummyHeightPx)
        {
            if (dummyWidthPx <= 0) throw new ArgumentOutOfRangeException(nameof(dummyWidthPx));
            if (dummyHeightPx <= 0) throw new ArgumentOutOfRangeException(nameof(dummyHeightPx));
            Image = image;
            Scale = scale;
            Pivot = pivot;
            Order = order;
            Elevation = elevation;
            Shadow = shadow;
            DummyWidthPx = dummyWidthPx;
            DummyHeightPx = dummyHeightPx;
        }
    }

    public sealed class StageVisualRule
    {
        readonly GameRules rules;

        // 投影元の論理寸法（ユニット）は判定と共有し、投影先の四隅とは独立に扱う。
        public float BoardWidth => rules.BoardWidth;
        public float BoardDepth => rules.BoardDepth;
        public Vector2F FrontLeft { get; }
        public Vector2F FrontRight { get; }
        public Vector2F BackRight { get; }
        public Vector2F BackLeft { get; }
        public Vec2 ArtAnchor { get; }
        public float ShadowOpacity { get; }
        public float ShadowFadeElevation { get; }

        // 画像の歪み（制作データ管理設計書 12.2）の強さ k（0〜1）。1 で計算どおり、0.5 で半分、0 で歪めない。
        // ShadowOpacity と同じく、制作データの割合（%）を読み込み時に変換した値。省略すると 1。
        // 口の絵と、氷と油の予告の絵には効かない（StageProjection.Distortion）。
        public float DistortionStrength { get; }

        public StageVisualRule(GameRules rules, Vector2F frontLeft, Vector2F frontRight, Vector2F backRight,
            Vector2F backLeft, Vec2 artAnchor, float shadowOpacity, float shadowFadeElevation,
            float distortionStrength = 1f)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            FrontLeft = frontLeft;
            FrontRight = frontRight;
            BackRight = backRight;
            BackLeft = backLeft;
            ArtAnchor = artAnchor;
            ShadowOpacity = shadowOpacity;
            ShadowFadeElevation = shadowFadeElevation;
            DistortionStrength = distortionStrength;
        }
    }

    // 割合は読み込み時に 0〜1 に変換した値。演出の時間は秒。
    public sealed class PresentationRules
    {
        public float GreatThreshold { get; }
        public float GoodThreshold { get; }
        public float NearBurnSmokeThreshold { get; }
        public float ChillFlameScale { get; }
        public string ChillFlameTint { get; }
        public float WarningOpacity { get; }
        public float DropSeconds { get; }
        public float DropElevation { get; }
        public float ThermometerMinTemp { get; }
        public float ThermometerMaxTemp { get; }
        // 料理全体の進捗（1 = 完成）がこの値を超えたら「加熱しすぎ」の表示（煙・振動）を出す。ちょうどの値は完成のまま。
        // 盤面と HUD で共有する。読み込みは、Core の品質の猶予（GameRules.OvercookGrace、core.overcook.gracePct）と同じ値を入れる。
        // 指定しない契約では 1（完成の 100% を超えたら表示。仕様書 12.2）。
        public float OverheatDisplayThreshold { get; }
        // 虫の出現の予告で、虫の絵を薄く描く不透明度（0〜1、仕様書 10.1）。落下の予告の WarningOpacity とは別の値。
        public float BugWarningOpacity { get; }
        // 開始の合図（仕様書 12.3）。開店前の最後の StartReadySeconds 秒に「Ready?」を、開店してから StartGoSeconds 秒だけ「GO!」を出す。
        // 0 秒の「Ready?」は出さない。いつ開店するかは Core（WorldState.OpeningTicks と ShopOpened）が決める。
        public float StartReadySeconds { get; }
        public float StartGoSeconds { get; }
        public float EndFinishSeconds { get; }
        // 得点が ResultHappyScore 以上なら喜ぶ、ResultSadScore 未満なら悲しむ。指定しない契約では常にふだん。
        public int ResultHappyScore { get; }
        public int ResultSadScore { get; }

        public PresentationRules(float greatThreshold, float goodThreshold, float nearBurnSmokeThreshold,
            float chillFlameScale, string chillFlameTint, float warningOpacity, float dropSeconds, float dropElevation)
            : this(greatThreshold, goodThreshold, nearBurnSmokeThreshold, chillFlameScale, chillFlameTint,
                warningOpacity, dropSeconds, dropElevation, 0, 0) { }

        public PresentationRules(float greatThreshold, float goodThreshold, float nearBurnSmokeThreshold,
            float chillFlameScale, string chillFlameTint, float warningOpacity, float dropSeconds, float dropElevation,
            float thermometerMinTemp, float thermometerMaxTemp)
            : this(greatThreshold, goodThreshold, nearBurnSmokeThreshold, chillFlameScale, chillFlameTint,
                warningOpacity, dropSeconds, dropElevation, thermometerMinTemp, thermometerMaxTemp, 1f) { }

        public PresentationRules(float greatThreshold, float goodThreshold, float nearBurnSmokeThreshold,
            float chillFlameScale, string chillFlameTint, float warningOpacity, float dropSeconds, float dropElevation,
            float thermometerMinTemp, float thermometerMaxTemp, float overheatDisplayThreshold,
            float bugWarningOpacity = 0.5f, float startReadySeconds = 0f, float startGoSeconds = 0.8f,
            int resultHappyScore = int.MaxValue, int resultSadScore = int.MinValue, float endFinishSeconds = 0f)
        {
            GreatThreshold = greatThreshold;
            GoodThreshold = goodThreshold;
            NearBurnSmokeThreshold = nearBurnSmokeThreshold;
            ChillFlameScale = chillFlameScale;
            ChillFlameTint = chillFlameTint;
            WarningOpacity = warningOpacity;
            DropSeconds = dropSeconds;
            DropElevation = dropElevation;
            ThermometerMinTemp = thermometerMinTemp;
            ThermometerMaxTemp = thermometerMaxTemp;
            OverheatDisplayThreshold = overheatDisplayThreshold;
            BugWarningOpacity = bugWarningOpacity;
            StartReadySeconds = startReadySeconds;
            StartGoSeconds = startGoSeconds;
            EndFinishSeconds = endFinishSeconds;
            ResultHappyScore = resultHappyScore;
            ResultSadScore = resultSadScore;
        }
    }

    public sealed class PresentationCatalog
    {
        public StageVisualRule Stage { get; }
        public PresentationRules Rules { get; }
        public IReadOnlyDictionary<string, SlotVisual> Slots { get; }
        public IReadOnlyDictionary<string, string> Names { get; }
        public IReadOnlyDictionary<string, string> UiTexts { get; }
        public IReadOnlyDictionary<string, IReadOnlyList<string>> Lines { get; }
        // 虫を焼却できる炎の段階の下限（0〜1）。焼却判定と同じ GameRules の値を使う。
        public float BugBurnThreshold { get; }
        // 客の見た目の一覧（客 ID）。並べた客は CustomerCalm などの4枚のスロットを持つ（W66）。一覧が無ければ空。
        public IReadOnlyList<string> Customers { get; }

        public PresentationCatalog(StageVisualRule stage, PresentationRules rules,
            IReadOnlyDictionary<string, SlotVisual> slots, IReadOnlyDictionary<string, string> names,
            IReadOnlyDictionary<string, string> uiTexts, IReadOnlyDictionary<string, IReadOnlyList<string>> lines)
            : this(stage, rules, slots, names, uiTexts, lines, 0) { }

        public PresentationCatalog(StageVisualRule stage, PresentationRules rules,
            IReadOnlyDictionary<string, SlotVisual> slots, IReadOnlyDictionary<string, string> names,
            IReadOnlyDictionary<string, string> uiTexts, IReadOnlyDictionary<string, IReadOnlyList<string>> lines,
            float bugBurnThreshold, IReadOnlyList<string> customers = null)
        {
            BugBurnThreshold = bugBurnThreshold;
            Customers = new SnapshotList<string>(customers ?? Array.Empty<string>());
            Stage = stage ?? throw new ArgumentNullException(nameof(stage));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Slots = new SnapshotDictionary<SlotVisual>(slots);
            Names = new SnapshotDictionary<string>(names);
            UiTexts = new SnapshotDictionary<string>(uiTexts);
            // 台詞の配列もコピーする。外側だけを読み取り専用にしても元のリストを書き換えられる。
            Lines = new SnapshotDictionary<IReadOnlyList<string>>(lines.Select(pair =>
                new KeyValuePair<string, IReadOnlyList<string>>(pair.Key, new SnapshotList<string>(pair.Value))));
        }
    }
}
