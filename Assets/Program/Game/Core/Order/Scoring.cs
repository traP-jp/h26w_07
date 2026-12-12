using System;

namespace Hackathon26Win07.Game.Core.Order
{
    internal enum DishFailure { None, Oil, Burn, Overcook, ZeroScore, Timeout }

    internal readonly struct DishResult
    {
        public int Score { get; }
        public decimal Quality { get; }
        public DishFailure Failure { get; }
        public int Bugs { get; }

        public DishResult(DishFailure failure, int bugs = 0)
        {
            Bugs = bugs;
            Score = 0;
            Quality = 0m;
            Failure = failure;
        }

        public DishResult(int score, decimal quality, int bugs)
        {
            Bugs = bugs;
            Score = score;
            Quality = score > 0 ? quality : 0m;
            Failure = score > 0 ? DishFailure.None : DishFailure.ZeroScore;
        }
    }

    internal readonly struct ScoreTotals
    {
        public int Score { get; }
        public int SuccessCount { get; }
        public int FailureCount { get; }
        public decimal QualitySum { get; }
        public float? AverageQuality => SuccessCount + FailureCount == 0 ? null :
            (float)(QualitySum / (SuccessCount + FailureCount));

        public ScoreTotals(int score, int successes, int failures, decimal qualitySum)
        {
            Score = score;
            SuccessCount = successes;
            FailureCount = failures;
            QualitySum = qualitySum;
        }
    }

    internal static class Scoring
    {
        public static DishResult Deliver(int baseScore, long heatedTicks, long requiredTicks,
            int bugs, decimal bugPenalty)
        {
            // 完成からの距離と混入分だけ品質を下げる。皿ごとの四捨五入まで分子を保つ。
            decimal loss = Math.Abs(heatedTicks - requiredTicks) + requiredTicks * bugPenalty * bugs;
            decimal earned = Math.Max(0m, requiredTicks - loss);
            int score = (int)Math.Round(baseScore * earned / requiredTicks, MidpointRounding.AwayFromZero);
            return new DishResult(score, earned / requiredTicks, bugs);
        }

        public static ScoreTotals Add(ScoreTotals totals, DishResult result) =>
            new ScoreTotals(checked(totals.Score + result.Score),
                totals.SuccessCount + (result.Score > 0 ? 1 : 0),
                totals.FailureCount + (result.Score == 0 ? 1 : 0),
                totals.QualitySum + result.Quality);
    }
}
