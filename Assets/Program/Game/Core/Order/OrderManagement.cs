using System;

namespace Hackathon26Win07.Game.Core.Order
{
    internal readonly struct DishState
    {
        public long RemainingTicks { get; }
        public long HeatedTicks { get; }
        public decimal BurnPoints { get; }
        public int Bugs { get; }
        // 低温の許容幅でたまった1 Tick 未満の端数。受け取った皿は0から始まる。
        public decimal HeatCredit { get; }

        public DishState(long remainingTicks, DishUpdate update)
        {
            RemainingTicks = remainingTicks;
            HeatedTicks = update.HeatedTicks;
            BurnPoints = update.BurnPoints;
            Bugs = update.Bugs;
            HeatCredit = update.HeatCredit;
        }
    }

    // 受取前に皿の期限を持たず、確定後は皿の代わりに結果だけを保持する。
    internal readonly struct OrderProgress
    {
        public long UntilArrival { get; }
        public DishState? Dish { get; }
        public DishResult? Result { get; }
        public long ReactionRemainingTicks { get; }

        private OrderProgress(long arrival, DishState? dish, DishResult? result, long reaction)
        {
            UntilArrival = arrival;
            Dish = dish;
            Result = result;
            ReactionRemainingTicks = reaction;
        }

        public static OrderProgress Waiting(long delay) => new OrderProgress(delay, null, null, 0);
        public static OrderProgress Holding(DishState dish) => new OrderProgress(0, dish, null, 0);
        public static OrderProgress Reacting(DishResult result, long ticks) => new OrderProgress(0, null, result, ticks);
    }

    internal static class OrderManagement
    {
        public static OrderProgress AwaitPickup(long untilArrival, bool touchesSpecifiedPort, bool interact,
            long timeLimit)
        {
            long remaining = Math.Max(0, untilArrival - 1);
            return remaining == 0 && touchesSpecifiedPort && interact
                ? OrderProgress.Holding(new DishState(timeLimit, default))
                : OrderProgress.Waiting(remaining);
        }

        // 期限の最終Tickも、強制失敗 → 納品 → 時間切れの順で一つだけを選ぶ。
        public static DishFailure? Decide(long remainingTicks, DishFailure forcedFailure,
            bool touchesSpecifiedPort, bool interact)
        {
            if (forcedFailure != DishFailure.None) return forcedFailure;
            if (touchesSpecifiedPort && interact) return DishFailure.None;
            if (remainingTicks <= 1) return DishFailure.Timeout;
            return null;
        }

        public static OrderResult React(DishResult result, long ticks, ScoreTotals totals, bool justCompleted)
        {
            bool next = ticks <= 0;
            var order = next ? OrderProgress.Waiting(0) : OrderProgress.Reacting(result, ticks);
            return new OrderResult(order, totals, justCompleted ? result : null, next);
        }
    }
}
