using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core
{
    public readonly struct DishWeight
    {
        public string Id { get; }
        public int Early { get; }
        public int Late { get; }

        public DishWeight(string id, int early, int late)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Early = early >= 0 ? early : throw new ArgumentOutOfRangeException(nameof(early));
            Late = late >= 0 ? late : throw new ArgumentOutOfRangeException(nameof(late));
        }
    }

    public sealed class DifficultyRule
    {
        public IReadOnlyList<DishWeight> Dishes { get; }
        public float TimeWeight { get; }
        public float QualityWeight { get; }
        public int FailureThreshold { get; }
        public float FailurePenalty { get; }
        public float EarlyBugChance { get; }
        public float LateBugChance { get; }
        public float EarlyFallChance { get; }
        public float LateFallChance { get; }
        public float OilChance { get; }
        public float BugTracking { get; }
        public long FallIntervalTicks { get; }
        public long WarningTicks { get; }
        public long ArrivalTicks { get; }
        public IceRule Ice { get; }

        public DifficultyRule(IEnumerable<DishWeight> dishes, float timeWeight, float qualityWeight,
            int failureThreshold, float failurePenalty, float earlyBugChance, float lateBugChance,
            float earlyFallChance, float lateFallChance, float oilChance, float bugTracking,
            long fallIntervalTicks, long warningTicks, long arrivalTicks, IceRule ice)
        {
            Dishes = new SnapshotList<DishWeight>(dishes);
            long early = 0;
            long late = 0;
            foreach (var dish in Dishes)
            {
                early += dish.Early;
                late += dish.Late;
            }
            if (early == 0 || late == 0)
                throw new ArgumentException("序盤・終盤の各重みの合計には正の値が必要です。", nameof(dishes));
            TimeWeight = Ratio(timeWeight, nameof(timeWeight));
            QualityWeight = Ratio(qualityWeight, nameof(qualityWeight));
            FailureThreshold = (int)Positive(failureThreshold, nameof(failureThreshold));
            FailurePenalty = Ratio(failurePenalty, nameof(failurePenalty));
            EarlyBugChance = Ratio(earlyBugChance, nameof(earlyBugChance));
            LateBugChance = Ratio(lateBugChance, nameof(lateBugChance));
            EarlyFallChance = Ratio(earlyFallChance, nameof(earlyFallChance));
            LateFallChance = Ratio(lateFallChance, nameof(lateFallChance));
            OilChance = Ratio(oilChance, nameof(oilChance));
            BugTracking = Ratio(bugTracking, nameof(bugTracking));
            FallIntervalTicks = Positive(fallIntervalTicks, nameof(fallIntervalTicks));
            WarningTicks = Positive(warningTicks, nameof(warningTicks));
            ArrivalTicks = Positive(arrivalTicks, nameof(arrivalTicks));
            Ice = ice;
        }

        static float Ratio(float value, string key) =>
            value >= 0 && value <= 1 ? value : throw new ArgumentOutOfRangeException(key);

        static long Positive(long value, string key) =>
            value > 0 ? value : throw new ArgumentOutOfRangeException(key);
    }
}
