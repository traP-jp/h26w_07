namespace Hackathon26Win07.Game.Core.Order
{
    // L0が調理後の値と、油・焦げ・加熱しすぎによる強制失敗の有無を渡す。
    internal readonly struct DishUpdate
    {
        public long HeatedTicks { get; }
        public decimal BurnPoints { get; }
        public int Bugs { get; }
        public DishFailure ForcedFailure { get; }

        public DishUpdate(long heatedTicks, decimal burnPoints, int bugs, DishFailure forcedFailure)
        {
            HeatedTicks = heatedTicks;
            BurnPoints = burnPoints;
            Bugs = bugs;
            ForcedFailure = forcedFailure;
        }
    }

    internal readonly struct OrderInput
    {
        public OrderProgress Order { get; }
        public ScoreTotals Totals { get; }
        public bool TouchesSpecifiedPort { get; }
        public bool Interact { get; }
        public DishUpdate Update { get; }

        public OrderInput(OrderProgress order, ScoreTotals totals, bool touchesSpecifiedPort,
            bool interact, DishUpdate update)
        {
            Order = order;
            Totals = totals;
            TouchesSpecifiedPort = touchesSpecifiedPort;
            Interact = interact;
            Update = update;
        }
    }

    internal readonly struct OrderResult
    {
        public OrderProgress Order { get; }
        public ScoreTotals Totals { get; }
        public DishResult? Completed { get; }
        public bool NeedsNextOrder { get; }

        public OrderResult(OrderProgress order, ScoreTotals totals, DishResult? completed = null,
            bool needsNextOrder = false)
        {
            Order = order;
            Totals = totals;
            Completed = completed;
            NeedsNextOrder = needsNextOrder;
        }
    }

    internal static class OrderDispatcher
    {
        public static OrderResult Step(OrderInput input, long timeLimit, long requiredTicks, int baseScore,
            decimal bugPenalty, long reactionTicks)
        {
            var order = input.Order;
            if (order.Result is DishResult previous)
                return OrderManagement.React(previous, order.ReactionRemainingTicks - 1, input.Totals, false);

            if (!(order.Dish is DishState dish))
            {
                var pickup = OrderManagement.AwaitPickup(order.UntilArrival, input.TouchesSpecifiedPort,
                    input.Interact, timeLimit);
                return new OrderResult(pickup, input.Totals);
            }

            var update = input.Update;
            var decision = OrderManagement.Decide(dish.RemainingTicks, update.ForcedFailure,
                input.TouchesSpecifiedPort, input.Interact);
            if (!decision.HasValue)
            {
                var held = new DishState(dish.RemainingTicks - 1, update);
                return new OrderResult(OrderProgress.Holding(held), input.Totals);
            }

            var result = decision.Value == DishFailure.None
                ? Scoring.Deliver(baseScore, update.HeatedTicks, requiredTicks, update.Bugs, bugPenalty)
                : new DishResult(decision.Value);
            return OrderManagement.React(result, reactionTicks, Scoring.Add(input.Totals, result), true);
        }
    }
}
