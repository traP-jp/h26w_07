using System;

namespace Hackathon26Win07.Game.Core.Board
{
    internal static class Geometry
    {
        private static readonly Point[] EllipseDirections = CreateEllipseDirections();

        public static bool Overlaps(Vec2 firstPosition, HitShape first, Vec2 secondPosition, HitShape second)
        {
            var centerOffset = new Point(
                ((double)secondPosition.X - firstPosition.X) + ((double)second.Offset.X - first.Offset.X),
                ((double)secondPosition.Z - firstPosition.Z) + ((double)second.Offset.Z - first.Offset.Z));

            double bound = BoundingRadius(first) + BoundingRadius(second);
            if (first.Type == HitShapeType.Circle && second.Type == HitShapeType.Circle)
                return LengthSquared(centerOffset) <= bound * bound;

            // 四角の外接半径には平方根の丸めがある。境界付近は必ず下の形状別判定に渡す。
            if (LengthSquared(centerOffset) > bound * bound * (1d + 1e-14))
                return false;

            if (first.Type == HitShapeType.Box && second.Type == HitShapeType.Box)
                return Math.Abs(centerOffset.X) <= ((double)first.Size.X + second.Size.X) * 0.5d &&
                    Math.Abs(centerOffset.Z) <= ((double)first.Size.Z + second.Size.Z) * 0.5d;

            if (first.Type == HitShapeType.Circle)
                return CircleOverlapsShape(centerOffset.Negated(), first.Radius, second);
            if (second.Type == HitShapeType.Circle)
                return CircleOverlapsShape(centerOffset, second.Radius, first);

            Span<Point> firstVertices = stackalloc Point[HitShape.EllipseSegments];
            Span<Point> secondVertices = stackalloc Point[HitShape.EllipseSegments];
            var firstPolygon = firstVertices.Slice(0, WritePolygon(first, firstVertices));
            var secondPolygon = secondVertices.Slice(0, WritePolygon(second, secondVertices));
            return !HasSeparatingAxis(firstPolygon, secondPolygon, centerOffset) &&
                !HasSeparatingAxis(secondPolygon, firstPolygon, centerOffset.Negated());
        }

        private static double BoundingRadius(HitShape shape)
        {
            if (shape.Type == HitShapeType.Circle)
                return shape.Radius;
            if (shape.Type == HitShapeType.Box)
                return Math.Sqrt(LengthSquared(new Point(shape.Size.X, shape.Size.Z))) * 0.5d;
            return Math.Max(shape.Size.X, shape.Size.Z) * 0.5d;
        }

        private static bool CircleOverlapsShape(Point center, double radius, HitShape shape)
        {
            if (shape.Type == HitShapeType.Box)
            {
                double dx = Math.Max(0d, Math.Abs(center.X) - shape.Size.X * 0.5d);
                double dz = Math.Max(0d, Math.Abs(center.Z) - shape.Size.Z * 0.5d);
                return dx * dx + dz * dz <= radius * radius;
            }

            Span<Point> vertices = stackalloc Point[HitShape.EllipseSegments];
            WritePolygon(shape, vertices);
            double closestSquared = double.PositiveInfinity;
            Point closestAxis = default;
            for (int i = 0; i < vertices.Length; i++)
            {
                var a = vertices[i];
                var b = vertices[(i + 1) % vertices.Length];
                var outward = new Point(b.Z - a.Z, a.X - b.X);
                var toCenter = new Point(center.X - a.X, center.Z - a.Z);
                // 正規化した辺の外向き法線上で、円の手前端が辺を越えていれば離れている。
                if (Dot(toCenter, outward) / Math.Sqrt(LengthSquared(outward)) > radius)
                    return false;
                double squared = LengthSquared(toCenter);
                if (squared < closestSquared)
                {
                    closestAxis = toCenter;
                    closestSquared = squared;
                }
            }
            // 最寄りの頂点から円の中心へ向かう軸。辺の内側にある中心はここで除外しない。
            return Dot(center, closestAxis) <= Extent(vertices, closestAxis) + radius * Math.Sqrt(closestSquared);
        }

        private static bool HasSeparatingAxis(ReadOnlySpan<Point> polygon, ReadOnlySpan<Point> other,
            Point centerOffset)
        {
            for (int i = 0; i < polygon.Length; i++)
            {
                var start = polygon[i];
                var end = polygon[(i + 1) % polygon.Length];
                // 凸多角形の辺が支持線。辺の始点を原点とし、接点どうしを別々に射影する丸めを避ける。
                var outward = new Point(end.Z - start.Z, start.X - end.X);
                bool separated = true;
                foreach (var vertex in other)
                {
                    var relative = new Point(centerOffset.X + vertex.X - start.X,
                        centerOffset.Z + vertex.Z - start.Z);
                    if (Dot(relative, outward) <= 0d)
                    {
                        separated = false;
                        break;
                    }
                }
                if (separated)
                    return true;
            }
            return false;
        }

        // 四角と内接24角形は原点対称。射影区間は [-extent, extent] になる。
        private static double Extent(ReadOnlySpan<Point> vertices, Point axis)
        {
            double extent = 0d;
            for (int i = 0; i < vertices.Length; i++)
                extent = Math.Max(extent, Dot(vertices[i], axis));
            return extent;
        }

        // 四角・楕円は判定と同じ頂点を使う。円だけは輪郭表示用に標本化する。
        internal static Vec2[] Outline(HitShape shape)
        {
            Span<Point> vertices = stackalloc Point[HitShape.EllipseSegments];
            int count = shape.Type == HitShapeType.Circle ? 64 : WritePolygon(shape, vertices);
            var outline = new Vec2[count];
            for (int i = 0; i < count; i++)
            {
                double angle = 2 * Math.PI * i / count;
                var point = shape.Type == HitShapeType.Circle
                    ? new Point(shape.Radius * Math.Cos(angle), shape.Radius * Math.Sin(angle))
                    : vertices[i];
                outline[i] = new Vec2((float)(point.X + shape.Offset.X), (float)(point.Z + shape.Offset.Z));
            }
            return outline;
        }

        private static int WritePolygon(HitShape shape, Span<Point> vertices)
        {
            double halfWidth = shape.Size.X * 0.5d;
            double halfDepth = shape.Size.Z * 0.5d;
            if (shape.Type == HitShapeType.Box)
            {
                vertices[0] = new Point(-halfWidth, -halfDepth);
                vertices[1] = new Point(halfWidth, -halfDepth);
                vertices[2] = new Point(halfWidth, halfDepth);
                vertices[3] = new Point(-halfWidth, halfDepth);
                return 4;
            }

            for (int i = 0; i < EllipseDirections.Length; i++)
            {
                var direction = EllipseDirections[i];
                vertices[i] = new Point(halfWidth * direction.X, halfDepth * direction.Z);
            }
            return EllipseDirections.Length;
        }

        private static Point[] CreateEllipseDirections()
        {
            var directions = new Point[HitShape.EllipseSegments];
            int quarter = directions.Length / 4;
            // 第1象限を回転して、軸上の頂点と向かい合う点を正確にそろえる。
            for (int i = 0; i < quarter; i++)
            {
                double angle = i * 2d * Math.PI / directions.Length;
                double x = Math.Cos(angle);
                double z = Math.Sin(angle);
                directions[i] = new Point(x, z);
                directions[i + quarter] = new Point(-z, x);
                directions[i + quarter * 2] = new Point(-x, -z);
                directions[i + quarter * 3] = new Point(z, -x);
            }
            return directions;
        }

        private static double Dot(Point a, Point b) => a.X * b.X + a.Z * b.Z;
        private static double LengthSquared(Point point) => Dot(point, point);

        private readonly struct Point
        {
            public double X { get; }
            public double Z { get; }

            public Point(double x, double z)
            {
                X = x;
                Z = z;
            }

            public Point Negated() => new Point(-X, -Z);
        }
    }
}
