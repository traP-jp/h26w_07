using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core.Random;

namespace Hackathon26Win07.Game.Core.Order
{
    internal readonly struct OrderHistory
    {
        public decimal LastQuality { get; }
        public int ConsecutiveFailures { get; }

        private OrderHistory(decimal quality, int failures)
        {
            LastQuality = quality;
            ConsecutiveFailures = failures;
        }

        // 確定した皿だけを記録する。失敗は品質0として扱う。
        public OrderHistory Record(decimal quality, bool success) =>
            success ? new OrderHistory(quality, 0) : new OrderHistory(0, ConsecutiveFailures + 1);
    }

    internal readonly struct OrderSelection
    {
        public string DishId { get; }
        public int PickupRow { get; }
        public int DeliveryRow { get; }
        public RandomState Next { get; }

        public OrderSelection(string dishId, int pickup, int delivery, RandomState next)
        {
            DishId = dishId;
            PickupRow = pickup;
            DeliveryRow = delivery;
            Next = next;
        }
    }

    internal static class Difficulty
    {
        public static double Level(DifficultyRule rule, long elapsed, long duration, OrderHistory history)
        {
            decimal level = (decimal)rule.TimeWeight * elapsed / duration +
                (decimal)rule.QualityWeight * history.LastQuality;
            if (history.ConsecutiveFailures >= rule.FailureThreshold)
                level -= (decimal)rule.FailurePenalty;
            return (double)Math.Clamp(level, 0m, 1m);
        }

        // 料理・受取列・納品列の順で抽選。左右1口の仮配置でも消費順を変えない。
        public static OrderSelection SelectOrder(DifficultyRule rule, double level, int rows,
            int? previousDelivery, RandomState random)
        {
            if (rows != 1 && rows != 3) throw new ArgumentOutOfRangeException(nameof(rows));
            if (previousDelivery < 0 || previousDelivery >= rows)
                throw new ArgumentOutOfRangeException(nameof(previousDelivery));

            var (dish, afterDish) = random.Draw();
            var (pickup, afterPickup) = afterDish.Draw();
            var (delivery, next) = afterPickup.Draw();
            int left = ChooseRow(pickup, rows, previousDelivery);
            int right = ChooseRow(delivery, rows, left);
            return new OrderSelection(ChooseDish(rule.Dishes, level, dish), left, right, next);
        }

        static int ChooseRow(double sample, int rows, int? excluded)
        {
            if (rows == 1) return 0;
            int index = (int)(sample * (excluded.HasValue ? rows - 1 : rows));
            return index >= excluded ? index + 1 : index;
        }

        public static string ChooseDish(IReadOnlyList<DishWeight> dishes, double level, double sample)
        {
            double Weight(DishWeight dish) => dish.Early * (1 - level) + dish.Late * level;
            double total = 0;
            for (int i = 0; i < dishes.Count; i++) total += Weight(dishes[i]);

            double upper = 0;
            for (int i = 0; i < dishes.Count; i++)
            {
                upper += Weight(dishes[i]);
                if (sample < upper / total) return dishes[i].Id;
            }
            throw new ArgumentOutOfRangeException(nameof(sample));
        }

        public static bool SpawnBug(DifficultyRule rule, double level, double sample) =>
            sample < Chance(rule.EarlyBugChance, rule.LateBugChance, level);

        public static bool SpawnFall(DifficultyRule rule, double level, double sample) =>
            sample < Chance(rule.EarlyFallChance, rule.LateFallChance, level);

        static double Chance(float early, float late, double level) =>
            (double)((decimal)early + ((decimal)late - (decimal)early) * (decimal)level);
    }
}
