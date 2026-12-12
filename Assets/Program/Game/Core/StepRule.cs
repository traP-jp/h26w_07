using System;

namespace Hackathon26Win07.Game.Core
{
    public readonly struct StepRule
    {
        public string Id { get; }
        public long RequiredTicks { get; }
        public float MinTemperature { get; }
        public float MaxTemperature { get; }

        public StepRule(string id, long requiredTicks, float minTemperature, float maxTemperature)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            RequiredTicks = requiredTicks > 0 ? requiredTicks : throw new ArgumentOutOfRangeException(nameof(requiredTicks));
            MinTemperature = minTemperature;
            MaxTemperature = maxTemperature;
        }
    }
}
