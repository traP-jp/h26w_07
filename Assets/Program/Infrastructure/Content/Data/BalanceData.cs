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
        public QualityData Quality { get; set; }
        public CustomerData Customer { get; set; }
        public BugData Bug { get; set; }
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
        [Description("適温の下限（℃、境界を含む）")]
        public float MinTemp { get; set; }
        [Description("適温の上限（℃、境界を含む）")]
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
    public sealed class BugData
    {
        [Description("虫の出現間隔（秒）")]
        public decimal SpawnIntervalSec { get; set; }
        [Description("虫が退場するまでの時間（秒）")]
        public decimal LifetimeSec { get; set; }
        [Description("虫の移動速度（ユニット/秒）")]
        public float Speed { get; set; }
    }

    [JsonObject(ItemRequired = Required.Always)]
    public sealed class PresentationData
    {
        public ReactionTiersData ReactionTiers { get; set; }
        [Description("煙を出す焦げの割合（%）")]
        public float NearBurnSmokePct { get; set; }
        public ChillData Chill { get; set; }
        public FallingData Falling { get; set; }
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
}
