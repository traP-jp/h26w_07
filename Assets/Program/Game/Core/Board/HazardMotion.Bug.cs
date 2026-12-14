using System;

namespace Hackathon26Win07.Game.Core.Board
{
    internal readonly struct BugState
    {
        public int Id { get; }
        public Vec2 Position { get; }
        public long ExitTick { get; }

        public BugState(int id, Vec2 position, long exitTick)
        {
            Id = id;
            Position = position;
            ExitTick = exitTick;
        }
    }

    internal static partial class HazardMotion
    {
        // 皿の保持と抽選順は呼び出し側で管理する。未出現なら lastSpawnTick は null で、抽選結果だけを見る。
        public static BugState? TrySpawnBug(int id, Vec2? spawnPosition, long tick,
            long? lastSpawnTick, long spawnIntervalTicks, long lifetimeTicks)
        {
            if (tick is < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            if (lastSpawnTick is < 0 || lastSpawnTick > tick) throw new ArgumentOutOfRangeException(nameof(lastSpawnTick));
            if (spawnIntervalTicks is <= 0) throw new ArgumentOutOfRangeException(nameof(spawnIntervalTicks));
            if (lifetimeTicks is <= 0) throw new ArgumentOutOfRangeException(nameof(lifetimeTicks));
            if (!spawnPosition.HasValue || (lastSpawnTick is long last && tick - last < spawnIntervalTicks))
                return null;
            var position = spawnPosition.Value;
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Z))
                throw new ArgumentOutOfRangeException(nameof(spawnPosition));
            return new BugState(id, position, checked(tick + lifetimeTicks));
        }

        // 退場Tickには接触させない。追尾の割合が0なら抽選方向、1なら鍋だけに向かう。
        public static BugState? MoveBug(BugState bug, long tick, Vec2 pot, float headingRadians,
            float speedPerTick, float tracking, GameRules rules)
        {
            if (tick >= bug.ExitTick) return null;
            if (!float.IsFinite(headingRadians)) throw new ArgumentOutOfRangeException(nameof(headingRadians));
            if (!(tracking >= 0f && tracking <= 1f)) throw new ArgumentOutOfRangeException(nameof(tracking));
            if (!(speedPerTick >= 0f) || float.IsInfinity(speedPerTick))
                throw new ArgumentOutOfRangeException(nameof(speedPerTick));

            double dx = (double)pot.X - bug.Position.X;
            double dz = (double)pot.Z - bug.Position.Z;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            double seek = distance > 0 ? Math.Min(1d, speedPerTick / distance) * tracking : 0d;
            double wander = speedPerTick * (1d - tracking);
            double x = bug.Position.X + dx * seek + Math.Cos(headingRadians) * wander;
            double z = bug.Position.Z + dz * seek + Math.Sin(headingRadians) * wander;
            var position = new Vec2(Math.Clamp((float)x, 0f, rules.BoardWidth),
                Math.Clamp((float)z, 0f, rules.BoardDepth));
            return new BugState(bug.Id, position, bug.ExitTick);
        }
    }
}
