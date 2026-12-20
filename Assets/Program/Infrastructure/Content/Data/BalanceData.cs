using System.ComponentModel;
using Newtonsoft.Json;

namespace Hackathon26Win07.Infrastructure.Content
{
    // 制作時の単位を保つ。Tick 数や割合への変換は RulesBuilder で行う。
    public enum HeatLevel { Low, Mid, High }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class BalanceData
    {
        [JsonProperty("$schema")]
        public string Schema { get; set; }
        public CoreData Core { get; set; }
        public PresentationData Presentation { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class CoreData
    {
        public SessionData Session { get; set; }
        public BoardData Board { get; set; }
        public MovementData Movement { get; set; }
        public HeatData Heat { get; set; }
        public HeatLevelsData HeatLevels { get; set; }
        public DishData[] Dishes { get; set; }
        public FlameStageData[] FlameStages { get; set; }
        public BurnData Burn { get; set; }
        public OvercookData Overcook { get; set; }

        // 適温から少し外れたときの調理（仕様書 6.2）。書かなければ許容幅なし（どれも0）。
        // 書かないデータは format でも書き足さないので、整形の検査に合う。
        [JsonProperty(Required = Required.DisallowNull, NullValueHandling = NullValueHandling.Ignore)]
        public CookingData Cooking { get; set; }

        public QualityData Quality { get; set; }
        public CustomerData Customer { get; set; }
        // 書かなければ 0 秒（今までどおり、合図なしですぐ始める）。core.opening ごと省いてもよい。null はエラー。
        [JsonProperty(Required = Required.DisallowNull)]
        public OpeningData Opening { get; set; } = new OpeningData();
        // 書かなければ false（今までどおり）。core.falling ごと省いてもよい。null はエラー。
        [JsonProperty(Required = Required.DisallowNull)]
        public CoreFallingData Falling { get; set; } = new CoreFallingData();
        public BugData Bug { get; set; }

        // W38 の単品見本では省略できる。指定時は抽選と妨害の調整値を一式で読む。
        [JsonProperty(Required = Required.DisallowNull, NullValueHandling = NullValueHandling.Ignore)]
        public DifficultyData Difficulty { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class DifficultyData
    {
        [Description("料理IDごとの序盤・終盤の抽選重み")]
        public OrdinalMap<DishWeightData> Dishes { get; set; }
        [Description("経過時間の重み（%）")]
        public decimal TimeWeightPct { get; set; }
        [Description("直近の品質の重み（%）")]
        public decimal QualityWeightPct { get; set; }
        [Description("難易度を下げる連続失敗回数")]
        public int FailureThreshold { get; set; }
        [Description("連続失敗時の難易度の減少量（%）")]
        public decimal FailurePenaltyPct { get; set; }
        [Description("序盤に虫が出現する確率（%）")]
        public decimal EarlyBugChancePct { get; set; }
        [Description("終盤に虫が出現する確率（%）")]
        public decimal LateBugChancePct { get; set; }
        [Description("序盤に落下物が出現する確率（%）")]
        public decimal EarlyFallChancePct { get; set; }
        [Description("終盤に落下物が出現する確率（%）")]
        public decimal LateFallChancePct { get; set; }
        [Description("落下物が油になる確率（%）")]
        public decimal OilChancePct { get; set; }
        [Description("虫が鍋を追う強さ（%）")]
        public decimal BugTrackingPct { get; set; }
        [Description("落下物の抽選間隔（秒）")]
        public decimal FallIntervalSec { get; set; }
        [Description("落下地点の予告時間（秒）")]
        public decimal WarningSec { get; set; }
        [Description("食材が受け取り口に到着するまでの時間（秒）")]
        public decimal ArrivalSec { get; set; }
        public IceData Ice { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class DishWeightData
    {
        [Description("序盤の重み")]
        public int Early { get; set; }
        [Description("終盤の重み")]
        public int Late { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class IceData
    {
        [Description("弱体化中の実効火力の倍率（%）")]
        public decimal PowerMultiplierPct { get; set; }
        [Description("火力低下の持続時間（秒）")]
        public decimal FireSec { get; set; }
        [Description("鍋の冷却量（℃）")]
        public float Cooling { get; set; }
        [Description("冷却の持続時間（秒）")]
        public decimal PotSec { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class SessionData
    {
        [Description("営業時間（秒）")]
        public decimal DurationSec { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class BoardData
    {
        [Description("調理台の幅（ユニット）")]
        public float Width { get; set; }
        [Description("調理台の奥行き（ユニット）")]
        public float Depth { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class MovementData
    {
        [Description("鍋の移動速度（ユニット/秒）")]
        public float PotSpeed { get; set; }
        [Description("火の移動速度（ユニット/秒）")]
        public float FireSpeed { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class HeatData
    {
        [Description("火から遠いときの温度（℃）")]
        public float AmbientTemp { get; set; }
        [Description("最大火力で重なったときの温度（℃）")]
        public float MaxTemp { get; set; }
        [Description("熱が届く距離（ユニット）")]
        public float ReachDistance { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class HeatLevelsData
    {
        public HeatRangeData Low { get; set; }
        public HeatRangeData Mid { get; set; }
        public HeatRangeData High { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class HeatRangeData
    {
        [Description("温度の下限（℃、境界を含む）")]
        public float MinTemp { get; set; }
        [Description("温度の上限（℃、境界を含む）")]
        public float MaxTemp { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class DishData
    {
        [Description("料理ID（snake_case）")]
        public string Id { get; set; }
        [Description("基礎点")]
        public int BaseScore { get; set; }
        [Description("受け取りからの制限時間（秒）")]
        public decimal TimeLimitSec { get; set; }
        [Description("調理順に並べた1〜2工程")]
        public StepData[] Steps { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class StepData
    {
        [Description("料理の中で一意な工程ID")]
        public string Id { get; set; }
        [Description("適温の区分")]
        public HeatLevel Heat { get; set; }
        [Description("適温で加熱する時間（秒）")]
        public decimal RequiredSec { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class FlameStageData
    {
        [Description("炎の段階が切り替わる実効火力の下限（%）")]
        public float MinPowerPct { get; set; }
        [Description("虫を焼ける段階か")]
        public bool BurnsBugs { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class BurnData
    {
        [Description("焦げの上限（秒）")]
        public decimal LimitSec { get; set; }
        [Description("焦げが回復する速さ（倍率）")]
        public float RecoveryRate { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class OvercookData
    {
        [Description("加熱しすぎになる進捗率（%）")]
        public decimal LimitPct { get; set; }
        // 書かなければ、読み込みで 100（完成の 100% を超えた分から下げる。仕様書どおり）として扱う。
        // 製品データは ContentTool の format で 100 が書き出されるので、書かないままだと validate の整形の検査に合わない。
        // 100 以上、limitPct より小さくする。さらに全料理で、境目を超える最初の Tick が、limitPct に達する Tick より前にあること（RulesBuilder の検証）。
        [Description("品質を下げない進捗率の上限（%）。猶予の境目で、加熱しすぎの演出もこの値を超えてから出す。完成が100")]
        [JsonProperty(Required = Required.DisallowNull)]
        public decimal GracePct { get; set; } = 100;
    }

    // 中の3つは書かなければ0（RulesBuilder で範囲を検証し、% を比に直す）。
    // 一部だけ書いたときは format が0を書き出すので、validate の整形の検査に合わせるには3つとも書く。
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class CookingData
    {
        [Description("適温の下限より下でも調理が進む幅（℃）。省略時は0")]
        [JsonProperty(Required = Required.DisallowNull)]
        public float LowToleranceTemp { get; set; }

        [Description("低温の許容幅の中で進む速さ（通常に対する%）。省略時は0")]
        [JsonProperty(Required = Required.DisallowNull)]
        public decimal LowSpeedPct { get; set; }

        [Description("適温の上限より上でも調理が進む幅（℃、焦げポイントはたまる）。省略時は0")]
        [JsonProperty(Required = Required.DisallowNull)]
        public float HighToleranceTemp { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class QualityData
    {
        [Description("虫1匹あたりの品質低下（%）")]
        public decimal BugPenaltyPct { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class CustomerData
    {
        [Description("客の反応時間（秒）")]
        public decimal ReactionSec { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class OpeningData
    {
        [Description("営業画面に入ってから開店するまでの時間（秒）。営業時間には含めない。0 なら合図なしですぐ始める")]
        [JsonProperty(Required = Required.DisallowNull)]
        public decimal Sec { get; set; }
    }

    // 型名は CoreFallingData にする（presentation の FallingData と同じ名前にすると Schema の生成で重複になる）。
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class CoreFallingData
    {
        // 書かなければどちらも false。製品データは ContentTool の format で書き出されるので明示する。
        [Description("氷の落ちる地点の奥行きを移動可能範囲の奥行きの中央にそろえ、左右の位置だけを抽選するか。氷の判定形状を奥行きいっぱいの帯にするときに true")]
        [JsonProperty(Required = Required.DisallowNull)]
        public bool IceFullDepth { get; set; }
        [Description("油の落ちる地点の奥行きを移動可能範囲の奥行きの中央にそろえ、左右の位置だけを抽選するか。油の判定形状を奥行きいっぱいの帯にするときに true")]
        [JsonProperty(Required = Required.DisallowNull)]
        public bool OilFullDepth { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class BugData
    {
        [Description("虫の出現間隔（秒）")]
        public decimal SpawnIntervalSec { get; set; }
        [Description("虫が退場するまでの時間（秒）")]
        public decimal LifetimeSec { get; set; }
        [Description("虫の移動速度（ユニット/秒）")]
        public float Speed { get; set; }
        // 次の2つは書かなければ 0（予告しない・避けない）。null はエラー。
        [Description("虫が出現する前に地点を予告する時間（秒）。0 なら予告しない")]
        [JsonProperty(Required = Required.DisallowNull)]
        public decimal WarningSec { get; set; }
        [Description("虫が出現する地点から外す、受け渡し口のまわりの距離（ユニット、境界を含む）。0 なら避けない")]
        [JsonProperty(Required = Required.DisallowNull)]
        public float PortClearance { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class PresentationData
    {
        [Description("表示専用の温度計の上下端（℃、全工程の適温帯を含む）")]
        public HeatRangeData Thermometer { get; set; }
        public ReactionTiersData ReactionTiers { get; set; }
        [Description("煙を出す焦げの割合（%）")]
        public float NearBurnSmokePct { get; set; }
        public ChillData Chill { get; set; }
        public FallingData Falling { get; set; }
        // 書かなければ既定の値。presentation.bug ごと省いてもよい。null はエラー。
        [JsonProperty(Required = Required.DisallowNull)]
        public PresentationBugData Bug { get; set; } = new PresentationBugData();
        // 書かなければ既定の値。presentation.startSignal ごと省いてもよい。null はエラー。
        [JsonProperty(Required = Required.DisallowNull)]
        public StartSignalData StartSignal { get; set; } = new StartSignalData();
        [JsonProperty(Required = Required.DisallowNull)]
        public EndSignalData EndSignal { get; set; } = new EndSignalData();
        public ResultData Result { get; set; }
    }

    // 型名は PresentationBugData にする（core の BugData と同じ名前にすると Schema の生成で重複になる）。
    [JsonObject(ItemRequired = Required.Always)]
    public sealed class PresentationBugData
    {
        [Description("虫の出現の予告の不透明度（%）")]
        [JsonProperty(Required = Required.DisallowNull)]
        public float WarningOpacityPct { get; set; } = 50;
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class StartSignalData
    {
        [Description("開店前の最後に「Ready?」を出す時間（秒）。core.opening.sec 以下。0 なら出さない")]
        [JsonProperty(Required = Required.DisallowNull)]
        public decimal ReadySec { get; set; }
        [Description("「GO!」を出す時間（秒）。最後の 0.25 秒で消える")]
        [JsonProperty(Required = Required.DisallowNull)]
        public decimal GoSec { get; set; } = 0.8m;
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class EndSignalData
    {
        [Description("営業終了時に「Finish!」を出す時間（秒）。0なら表示せず結果画面へ遷移する")]
        [JsonProperty(Required = Required.DisallowNull)]
        public decimal FinishSec { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class ReactionTiersData
    {
        [Description("最高の反応になる品質（%）")]
        public float GreatPct { get; set; }
        [Description("良い反応になる品質（%）")]
        public float GoodPct { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class ChillData
    {
        [Description("氷が当たった炎の大きさ（%）")]
        public float FlameScalePct { get; set; }
        [Description("氷が当たった炎の色（#RRGGBB）")]
        public string FlameTint { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class FallingData
    {
        [Description("予告の不透明度（%）")]
        public float WarningOpacityPct { get; set; }
        [Description("落下演出の時間（秒）")]
        public float DropSec { get; set; }
        [Description("落下演出の開始高さ（ユニット）")]
        public float DropElevation { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class ResultData
    {
        [Description("結果画面の立ち絵が喜ぶ得点の下限（点、境界を含む）")]
        public int HappyScore { get; set; }
        [Description("結果画面の立ち絵が悲しむ得点の上限（点、境界を含まない。happyScore 以下）")]
        public int SadScore { get; set; }
    }
}
