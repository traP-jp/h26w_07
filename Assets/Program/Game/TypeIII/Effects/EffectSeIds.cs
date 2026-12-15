using Hackathon26Win07.Contracts.Common;

namespace Hackathon26Win07.Game.TypeIII
{
    // 既存の呼び出し側の名前を保ち、音声IDは共通定義を使う。
    public static class EffectSeIds
    {
        public const string BugBurned = AudioIds.BugBurned;
        public const string DeliverySucceeded = AudioIds.DeliverySucceeded;
        public const string NearBurnWarning = AudioIds.BurnWarning;
        // 調理音。StartLoopSe・StopLoopSe に渡すループ用
        public const string CookingLoop = AudioIds.Cooking;
    }
}
