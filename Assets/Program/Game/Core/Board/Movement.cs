using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core.Board
{
    internal static class Movement
    {
        public static Vec2 Step(Vec2 position, Vector2F direction, float unitsPerSecond,
            IReadOnlyList<Vec2> movableArea)
        {
            double x = direction.X;
            double z = direction.Y;
            double length = Math.Sqrt(x * x + z * z);
            if (!(length > 0d) || double.IsInfinity(length) || unitsPerSecond == 0f)
                return position;

            double scale = unitsPerSecond / (GameRules.TicksPerSecond * length);
            double moveX = x * scale;
            double moveZ = z * scale;
            double allowed = FindAllowedFraction(position, moveX, moveZ, movableArea);
            var end = PositionAt(position, moveX, moveZ, allowed);
            if (Contains(movableArea, end.X, end.Z))
                return end;

            // 境界上の点を float に戻した際、範囲外に丸められたら範囲内の点まで戻す。
            double lower = 0d;
            var inside = position;
            for (int i = 0; i < 32; i++)
            {
                double middle = (lower + allowed) * 0.5d;
                var candidate = PositionAt(position, moveX, moveZ, middle);
                if (Contains(movableArea, candidate.X, candidate.Z))
                {
                    lower = middle;
                    inside = candidate;
                }
                else
                {
                    allowed = middle;
                }
            }
            return inside;
        }

        private static double FindAllowedFraction(Vec2 position, double moveX, double moveZ,
            IReadOnlyList<Vec2> area)
        {
            List<double> crossings = null;
            for (int i = 0; i < area.Count; i++)
            {
                var a = area[i];
                var b = area[(i + 1) % area.Count];
                double edgeX = (double)b.X - a.X;
                double edgeZ = (double)b.Z - a.Z;
                double determinant = Cross(moveX, moveZ, edgeX, edgeZ);
                if (determinant == 0d)
                    continue;

                double offsetX = (double)a.X - position.X;
                double offsetZ = (double)a.Z - position.Z;
                double alongMove = Cross(offsetX, offsetZ, edgeX, edgeZ) / determinant;
                double alongEdge = Cross(offsetX, offsetZ, moveX, moveZ) / determinant;
                if (alongMove > 0d && alongMove < 1d && alongEdge >= 0d && alongEdge <= 1d)
                {
                    crossings ??= new List<double>();
                    crossings.Add(alongMove);
                }
            }

            double start = 0d;
            if (crossings != null)
            {
                crossings.Sort();
                foreach (double end in crossings)
                {
                    if (start == end)
                        continue;
                    if (!IntervalIsInside(start, end))
                        return start;
                    start = end;
                }
            }
            return IntervalIsInside(start, 1d) ? 1d : start;

            // 交点間では内外が変わらない。頂点に触れて内側に戻る移動は継続できる。
            bool IntervalIsInside(double from, double to)
            {
                double middle = (from + to) * 0.5d;
                return Contains(area, position.X + moveX * middle, position.Z + moveZ * middle);
            }
        }

        private static bool Contains(IReadOnlyList<Vec2> area, double x, double z)
        {
            bool inside = false;
            for (int i = 0; i < area.Count; i++)
            {
                var a = area[i];
                var b = area[(i + 1) % area.Count];
                double side = Cross((double)b.X - a.X, (double)b.Z - a.Z, x - a.X, z - a.Z);
                if (side == 0d && x >= Math.Min(a.X, b.X) && x <= Math.Max(a.X, b.X) &&
                    z >= Math.Min(a.Z, b.Z) && z <= Math.Max(a.Z, b.Z))
                    return true;

                if ((a.Z > z) != (b.Z > z) && (side > 0d) == (b.Z > a.Z))
                    inside = !inside;
            }
            return inside;
        }

        private static Vec2 PositionAt(Vec2 start, double moveX, double moveZ, double fraction)
            => new Vec2((float)(start.X + moveX * fraction), (float)(start.Z + moveZ * fraction));

        private static double Cross(double ax, double az, double bx, double bz) => ax * bz - az * bx;
    }
}
