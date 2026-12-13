using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core
{
    public sealed class DishRule
    {
        public string Id { get; }
        public int BaseScore { get; }
        public long TimeLimitTicks { get; }
        public IReadOnlyList<StepRule> Steps { get; }

        public DishRule(string id, int baseScore, long timeLimitTicks, IEnumerable<StepRule> steps)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            BaseScore = baseScore;
            TimeLimitTicks = timeLimitTicks;
            Steps = new SnapshotList<StepRule>(steps);
        }
    }
}
