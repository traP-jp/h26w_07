using System;

namespace Hackathon26Win07.Game.TypeIII
{
    // 皿の残り時間の円（仕様書 12.1、W89・W94・W100、#218）の割合を出す。
    // 分母は制作データの料理の制限時間（GameRules.Dishes[dishId].TimeLimitTicks）、分子は WorldState の残り Tick。
    // 状態を持たないので、営業の途中で表示を作り直しても、最新の WorldState だけで同じ割合に戻る（D03 #121）。
    public static class DishTimerFraction
    {
        // 1 が満タン、0 が時間切れ。残りが 0 以下なら 0。
        // 制限時間が分からない（null か 0 以下）ときは、0 で割らずに満タン（1）にする。制限時間を超える残りは 1 に収める
        public static float Of(long remainingTicks, long? timeLimitTicks)
        {
            if (remainingTicks <= 0) return 0f;
            if (timeLimitTicks == null || timeLimitTicks.Value <= 0) return 1f;
            return Math.Min(1f, (float)remainingTicks / timeLimitTicks.Value);
        }
    }
}
