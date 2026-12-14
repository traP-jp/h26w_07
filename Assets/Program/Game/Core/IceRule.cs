using System;

namespace Hackathon26Win07.Game.Core
{
    // 効果時間は命中した通常Tickを含む。制作時の秒・百分率は読込時に変換済み。
    public readonly struct IceRule
    {
        public float PowerMultiplier { get; }
        public long FireTicks { get; }
        public float Cooling { get; }
        public long PotTicks { get; }

        public IceRule(float powerMultiplier, long fireTicks, float cooling, long potTicks)
        {
            if (!(powerMultiplier >= 0f && powerMultiplier <= 1f))
                throw new ArgumentOutOfRangeException(nameof(powerMultiplier));
            if (!(cooling >= 0f) || float.IsInfinity(cooling))
                throw new ArgumentOutOfRangeException(nameof(cooling));
            PowerMultiplier = powerMultiplier;
            FireTicks = fireTicks > 0 ? fireTicks : throw new ArgumentOutOfRangeException(nameof(fireTicks));
            Cooling = cooling;
            PotTicks = potTicks > 0 ? potTicks : throw new ArgumentOutOfRangeException(nameof(potTicks));
        }
    }
}
