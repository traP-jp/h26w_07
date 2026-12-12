using System;

namespace Hackathon26Win07.Game.Core
{
    public sealed class GameStatistics
    {
        public int Score { get; }
        public int SuccessCount { get; }
        public int FailureCount { get; }
        public float? AverageQuality { get; }
        public long PlayedTicks { get; }

        public GameStatistics(int score, int successCount, int failureCount, float? averageQuality, long playedTicks)
        {
            SuccessCount = successCount >= 0 ? successCount : throw new ArgumentOutOfRangeException(nameof(successCount));
            FailureCount = failureCount >= 0 ? failureCount : throw new ArgumentOutOfRangeException(nameof(failureCount));
            PlayedTicks = playedTicks >= 0 ? playedTicks : throw new ArgumentOutOfRangeException(nameof(playedTicks));

            // 未完了は平均なし。失敗した注文も分母に含むので、全件失敗は 0%（D03）。
            bool hasCompletedOrder = successCount > 0 || failureCount > 0;
            if (hasCompletedOrder != averageQuality.HasValue ||
                (averageQuality.HasValue && !(averageQuality >= 0f && averageQuality <= 1f)) ||
                (successCount == 0 && failureCount > 0 && averageQuality != 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(averageQuality));
            }

            Score = score;
            AverageQuality = averageQuality;
        }
    }

    public sealed class GameResult
    {
        public GameStatistics Statistics { get; }

        internal GameResult(GameStatistics statistics)
        {
            Statistics = statistics ?? throw new ArgumentNullException(nameof(statistics));
        }
    }
}
