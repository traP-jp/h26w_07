using System;
using System.Collections.Generic;

namespace Hackathon26Win07.Game.Core.Board
{
    internal static class Movement
    {
        public static Vec2 Step(Vec2 position, Vector2F direction, float distancePerTick,
            IReadOnlyList<Vec2> movableArea)
        {
            double x = direction.X;
            double z = direction.Y;
            double length = Math.Sqrt(x * x + z * z);
            if (!(length > 0d) || double.IsInfinity(length) || distancePerTick == 0f)
                return position;

            double scale = distancePerTick / length;
            double moveX = x * scale;
            double moveZ = z * scale;
            double allowed = FindAllowedFraction(position, moveX, moveZ, movableArea);
            var end = PositionAt(position, moveX, moveZ, allowed);
            if (Contains(movableArea, end.X, end.Z))
                return end;

            // 斜辺に沿って進むと、float に丸めた点は辺の両側に交互に現れる。
            // 移動を短くする前に、正確な終点を挟む隣の float も調べる。
            float otherX = OtherNeighbor(position.X + moveX * allowed, end.X);
            float otherZ = OtherNeighbor(position.Z + moveZ * allowed, end.Z);
            if (Contains(movableArea, otherX, end.Z))
                return new Vec2(otherX, end.Z);
            if (Contains(movableArea, end.X, otherZ))
                return new Vec2(end.X, otherZ);
            if (Contains(movableArea, otherX, otherZ))
                return new Vec2(otherX, otherZ);

            // 鋭角の頂点近くで周囲の候補がすべて外に出たときは、線分の内側に戻す。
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

        private static float OtherNeighbor(double value, float rounded)
        {
            if (value == rounded)
                return rounded;
            if (rounded == 0f)
                return value > 0d ? float.Epsilon : -float.Epsilon;
            int step = (value > rounded) == (rounded > 0f) ? 1 : -1;
            return BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(rounded) + step);
        }

        private static double FindAllowedFraction(Vec2 position, double moveX, double moveZ,
            IReadOnlyList<Vec2> area)
        {
            // 反時計回りの凸多角形。各辺の左側にいる間だけ進める。
            double fraction = 1d;
            for (int i = 0; i < area.Count; i++)
            {
                var a = area[i];
                var b = area[(i + 1) % area.Count];
                double edgeX = (double)b.X - a.X;
                double edgeZ = (double)b.Z - a.Z;
                double change = Cross(edgeX, edgeZ, moveX, moveZ);
                if (change >= 0d)
                    continue;

                double start = Cross(edgeX, edgeZ, (double)position.X - a.X, (double)position.Z - a.Z);
                fraction = Math.Min(fraction, start / -change);
            }
            return fraction;
        }

        private static bool Contains(IReadOnlyList<Vec2> area, double x, double z)
        {
            for (int i = 0; i < area.Count; i++)
            {
                var a = area[i];
                var b = area[(i + 1) % area.Count];
                if (Cross((double)b.X - a.X, (double)b.Z - a.Z, x - a.X, z - a.Z) < 0d)
                    return false;
            }
            return true;
        }

        private static Vec2 PositionAt(Vec2 start, double moveX, double moveZ, double fraction)
            => new Vec2((float)(start.X + moveX * fraction), (float)(start.Z + moveZ * fraction));

        private static double Cross(double ax, double az, double bx, double bz) => ax * bz - az * bx;
    }
}
