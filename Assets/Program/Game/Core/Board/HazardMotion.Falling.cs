using System;

namespace Hackathon26Win07.Game.Core.Board
{
    internal readonly struct FallingWarning
    {
        public int Id { get; }
        public FallingKind Kind { get; }
        public Vec2 Position { get; }
        public long ImpactTick { get; }

        public FallingWarning(int id, FallingKind kind, Vec2 position, long impactTick)
        {
            Id = id;
            Kind = kind;
            Position = position;
            ImpactTick = impactTick;
        }
    }

    internal static partial class HazardMotion
    {
        public static FallingWarning Schedule(int id, FallingKind kind, Vec2 position, long tick, long warningTicks)
        {
            long impact = warningTicks > 0 ? checked(tick + warningTicks) :
                throw new ArgumentOutOfRangeException(nameof(warningTicks));
            return new FallingWarning(id, kind, position, impact);
        }

        public static bool HasLanded(FallingWarning warning, long tick) => tick >= warning.ImpactTick;
    }
}
