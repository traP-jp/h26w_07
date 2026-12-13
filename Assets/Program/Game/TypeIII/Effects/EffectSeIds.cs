namespace Hackathon26Win07.Game.TypeIII
{
    // Game の SE の仮 ID（サウンド発注書の効果音に対応）。
    // 正式な定義元は Contracts.Common（#122）。そちらに定数ができたら、この値をそれに差し替える。
    public static class EffectSeIds
    {
        public const string BugBurned = "se.bug_burned";
        public const string DeliverySucceeded = "se.delivery_succeeded";
        public const string NearBurnWarning = "se.near_burn_warning";
        // 調理音。StartLoopSe・StopLoopSe に渡すループ用
        public const string CookingLoop = "se.cooking";
    }
}
