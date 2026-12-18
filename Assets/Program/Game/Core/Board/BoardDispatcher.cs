using Hackathon26Win07.Game.Core.Random;

namespace Hackathon26Win07.Game.Core.Board
{
    internal readonly struct BoardInput
    {
        public Vec2 PotPosition { get; }
        public Vec2 FirePosition { get; }
        public Vector2F PotMove { get; }
        public Vector2F FireMove { get; }
        public int? SpecifiedPortIndex { get; }

        public BoardInput(Vec2 potPosition, Vec2 firePosition, Vector2F potMove, Vector2F fireMove,
            int? specifiedPortIndex)
        {
            PotPosition = potPosition;
            FirePosition = firePosition;
            PotMove = potMove;
            FireMove = fireMove;
            SpecifiedPortIndex = specifiedPortIndex;
        }
    }

    internal readonly struct BoardResult
    {
        public Vec2 PotPosition { get; }
        public Vec2 FirePosition { get; }
        public bool TouchesSpecifiedPort { get; }

        public BoardResult(Vec2 potPosition, Vec2 firePosition, bool touchesSpecifiedPort)
        {
            PotPosition = potPosition;
            FirePosition = firePosition;
            TouchesSpecifiedPort = touchesSpecifiedPort;
        }
    }

    internal static partial class BoardDispatcher
    {
        public static (Vec2 Position, RandomState Next) ChoosePosition(GameRules rules, RandomState random)
        {
            var (x, afterX) = random.Draw();
            var (z, next) = afterX.Draw();
            return (new Vec2((float)(x * rules.BoardWidth), (float)(z * rules.BoardDepth)), next);
        }

        // 落下物の地点。奥行きいっぱいの帯でも左右・奥行きの2回を引き（乱数の消費を変えない）、奥行きの値だけを中央に替える。
        public static (Vec2 Position, RandomState Next) ChooseFallPosition(GameRules rules, RandomState random)
        {
            var point = ChoosePosition(rules, random);
            if (!rules.FallingFullDepth) return point;
            return (new Vec2(point.Position.X, rules.BoardDepth / 2f), point.Next);
        }

        public static FallingWarning Warn(int id, FallingKind kind, Vec2 position, long tick, long delay)
            => HazardMotion.Schedule(id, kind, position, tick, delay);

        public static BugState? SpawnBug(int id, Vec2 position, long tick, long? lastSpawn, BugRule rule)
            => HazardMotion.TrySpawnBug(id, position, tick, lastSpawn, rule.SpawnIntervalTicks, rule.LifetimeTicks);

        public static BoardResult Step(BoardInput input, LayoutRule layout, HitShapeSet hitShapes,
            float potDistancePerTick, float fireDistancePerTick)
        {
            var pot = Movement.Step(input.PotPosition, input.PotMove, potDistancePerTick, layout.MovableArea);
            var fire = Movement.Step(input.FirePosition, input.FireMove, fireDistancePerTick, layout.MovableArea);
            var touchesPort = input.SpecifiedPortIndex is int portIndex &&
                Geometry.Overlaps(pot, hitShapes.Pot, layout.Ports[portIndex], hitShapes.Port);

            return new BoardResult(pot, fire, touchesPort);
        }
    }
}
