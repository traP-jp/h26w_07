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
