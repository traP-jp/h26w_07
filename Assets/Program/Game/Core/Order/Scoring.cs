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
        // overcookGrace は猶予の境目（進捗の比。1 = 完成）。100% を超えても境目までは品質を下げず、
        // 境目を超えたら境目からの差だけ下げる。1 なら完成からの差で下げる（仕様書 6.4・6.5）。
        public static DishResult Deliver(int baseScore, long heatedTicks, long requiredTicks,
            int bugs, decimal bugPenalty, float overcookGrace = 1f)
        {
            // 100% より前は完成までの差、境目を超えたら境目からの差、その間は0。混入分を加える。
            // 皿ごとの四捨五入まで分子を保つ。
            decimal loss = Distance(heatedTicks, requiredTicks, overcookGrace) + requiredTicks * bugPenalty * bugs;
            decimal earned = Math.Max(0m, requiredTicks - loss);
            int score = (int)Math.Round(baseScore * earned / requiredTicks, MidpointRounding.AwayFromZero);
            return new DishResult(score, earned / requiredTicks, bugs);
        }

        static decimal Distance(long heatedTicks, long requiredTicks, float overcookGrace)
        {
            if (heatedTicks < requiredTicks) return requiredTicks - heatedTicks;
            // 100% から境目までは0。境目ちょうども0で、超えた分だけ増える。
            // 超えたかどうかは、表示（進捗 > 境目）と同じ float の比で決める。猶予が小数の % でも
            // 品質が下がり始める Tick と演出が始まる Tick は同じになる。差の大きさだけ decimal で出す。
            if (!((float)heatedTicks / requiredTicks > overcookGrace)) return 0m;
            return Math.Max(0m, heatedTicks - requiredTicks * (decimal)overcookGrace);
        }

        public static ScoreTotals Add(ScoreTotals totals, DishResult result) =>
            new ScoreTotals(checked(totals.Score + result.Score),
                totals.SuccessCount + (result.Score > 0 ? 1 : 0),
                totals.FailureCount + (result.Score == 0 ? 1 : 0),
                totals.QualitySum + result.Quality);
    }
}
