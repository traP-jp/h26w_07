using System.Collections.Generic;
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
        // 虫の地点を引く回数の上限。避ける場所が広すぎても止まるようにする。
        const int BugPositionAttempts = 16;

        public static (Vec2 Position, RandomState Next) ChoosePosition(GameRules rules, RandomState random)
        {
            var (x, afterX) = random.Draw();
            var (z, next) = afterX.Draw();
            return (new Vec2((float)(x * rules.BoardWidth), (float)(z * rules.BoardDepth)), next);
        }

        // 落下物の地点。判定形状が移動可能範囲からはみ出さない所だけから選ぶ（仕様書 10.2）。収まる所がなければ null。
        // 引き直さずに収まる範囲へ写すので、種類・形・結果によらず乱数は左右・奥行きの2回だけ引く。
        public static (Vec2? Position, RandomState Next) ChooseFallPosition(GameRules rules, FallingKind kind,
            LayoutRule layout, HitShapeSet shapes, RandomState random)
        {
            var (x, afterX) = random.Draw();
            var (z, next) = afterX.Draw();
            bool ice = kind == FallingKind.Ice;
            return (Geometry.PlaceInside(layout.MovableArea, ice ? shapes.Ice : shapes.Oil,
                ice ? rules.IceFullDepth : rules.OilFullDepth, x, z), next);
        }

        // 虫が出現する地点。左右すべての受け渡し口から PortClearance 以内（ちょうどを含む）なら左右・奥行きの組を引き直す。
        // 上限まで引いても決まらなければ null を返し、その回は虫を出さない。
        public static (Vec2? Position, RandomState Next) ChooseBugPosition(GameRules rules,
            IReadOnlyList<Vec2> ports, RandomState random)
        {
            for (int i = 0; i < BugPositionAttempts; ++i)
            {
                var point = ChoosePosition(rules, random);
                if (!IsNearPort(point.Position, ports, rules.Bug.PortClearance)) return point;
                random = point.Next;
            }
            return (null, random);
        }

        static bool IsNearPort(Vec2 position, IReadOnlyList<Vec2> ports, float clearance)
        {
            if (clearance <= 0f) return false;
            for (int i = 0; i < ports.Count; ++i)
            {
                double dx = (double)position.X - ports[i].X;
                double dz = (double)position.Z - ports[i].Z;
                if (dx * dx + dz * dz <= (double)clearance * clearance) return true;
            }
            return false;
        }

        public static FallingWarning Warn(int id, FallingKind kind, Vec2 position, long tick, long delay)
            => HazardMotion.Schedule(id, kind, position, tick, delay);

        // 抽選した Tick に作る。寿命は予告が終わって出現した時から数える。
        public static BugState? SpawnBug(int id, Vec2 position, long tick, long? lastSpawn, BugRule rule)
            => HazardMotion.TrySpawnBug(id, position, tick, lastSpawn, rule.SpawnIntervalTicks,
                checked(rule.WarningTicks + rule.LifetimeTicks));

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
