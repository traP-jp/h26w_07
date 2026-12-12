using System;

namespace Hackathon26Win07.Game.Core
{
    public sealed class GameRules
    {
        public const int TicksPerSecond = 60;

        public long DurationTicks { get; }
        public string RandomEventPolicyId { get; }
        public float BoardWidth { get; }
        public float BoardDepth { get; }

        public GameRules(long durationTicks, string randomEventPolicyId, float boardWidth, float boardDepth)
        {
            DurationTicks = durationTicks > 0 ? durationTicks : throw new ArgumentOutOfRangeException(nameof(durationTicks));
            if (!(boardWidth > 0f) || float.IsInfinity(boardWidth)) throw new ArgumentOutOfRangeException(nameof(boardWidth));
            if (!(boardDepth > 0f) || float.IsInfinity(boardDepth)) throw new ArgumentOutOfRangeException(nameof(boardDepth));
            RandomEventPolicyId = randomEventPolicyId ?? throw new ArgumentNullException(nameof(randomEventPolicyId));
            BoardWidth = boardWidth;
            BoardDepth = boardDepth;
        }
    }
}
