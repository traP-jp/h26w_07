using System.Linq;
using Hackathon26Win07.Game.Core.Random;

namespace Hackathon26Win07.Game.Core.Order
{
    // L0が調理後の値と、油・焦げ・加熱しすぎによる強制失敗の有無を渡す。
    internal readonly struct DishUpdate
    {
        public long HeatedTicks { get; }
        public decimal BurnPoints { get; }
        public int Bugs { get; }
        public DishFailure ForcedFailure { get; }
        // 低温の許容幅でたまった1 Tick 未満の端数。次の Tick に持ち越す。
        public decimal HeatCredit { get; }

        public DishUpdate(long heatedTicks, decimal burnPoints, int bugs, DishFailure forcedFailure,
            decimal heatCredit = 0m)
        {
            HeatedTicks = heatedTicks;
            BurnPoints = burnPoints;
            Bugs = bugs;
            ForcedFailure = forcedFailure;
            HeatCredit = heatCredit;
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
        public static OrderSelection Next(GameRules rules, long elapsed, OrderHistory history,
            int rows, int? previousDelivery, RandomState random)
        {
            // W38の1品の見本は難易度設定なしでも受け取れる。
            if (rules.Difficulty == null)
                return new OrderSelection(rules.Dishes.Keys.First(), 0, rows == 1 ? 0 : 1, random);
            double level = Difficulty.Level(rules.Difficulty, elapsed, rules.DurationTicks, history);
            return Difficulty.SelectOrder(rules.Difficulty, level, rows, previousDelivery, random);
        }

        public static (bool Bug, FallingKind? Fall, RandomState Next) DrawHazards(
            GameRules rules, long elapsed, OrderHistory history, bool tryBug, bool tryFall, RandomState random)
        {
            var rule = rules.Difficulty;
            double level = Difficulty.Level(rule, elapsed, rules.DurationTicks, history);
            bool bug = false;
            FallingKind? fall = null;
            if (tryBug)
            {
                var draw = random.Draw();
                bug = Difficulty.SpawnBug(rule, level, draw.Sample);
                random = draw.Next;
            }
            if (tryFall)
            {
                var draw = random.Draw();
                random = draw.Next;
                if (Difficulty.SpawnFall(rule, level, draw.Sample))
                {
                    var kind = random.Draw();
                    fall = kind.Sample < (double)(decimal)rule.OilChance ? FallingKind.Oil : FallingKind.Ice;
                    random = kind.Next;
                }
            }
            return (bug, fall, random);
        }

        public static OrderResult Step(OrderInput input, long timeLimit, long requiredTicks, int baseScore,
            decimal bugPenalty, long reactionTicks, decimal overcookGrace = 1m)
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
                ? Scoring.Deliver(baseScore, update.HeatedTicks, requiredTicks, update.Bugs, bugPenalty, overcookGrace)
                : new DishResult(decision.Value, update.Bugs);
            return OrderManagement.React(result, reactionTicks, Scoring.Add(input.Totals, result), true);
        }
    }
}
