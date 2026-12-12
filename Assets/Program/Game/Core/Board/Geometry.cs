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

            if (first.Type == HitShapeType.Circle && second.Type == HitShapeType.Circle)
            {
                double radius = (double)first.Radius + second.Radius;
                return LengthSquared(centerOffset) <= radius * radius;
            }

            if (first.Type == HitShapeType.Circle)
                return CircleOverlapsPolygon(centerOffset.Negated(), first.Radius, second);
            if (second.Type == HitShapeType.Circle)
                return CircleOverlapsPolygon(centerOffset, second.Radius, first);

            Span<Point> firstVertices = stackalloc Point[HitShape.EllipseSegments];
            Span<Point> secondVertices = stackalloc Point[HitShape.EllipseSegments];
            var firstPolygon = firstVertices.Slice(0, WritePolygon(first, firstVertices));
            var secondPolygon = secondVertices.Slice(0, WritePolygon(second, secondVertices));
            return !HasSeparatingAxis(firstPolygon, secondPolygon, centerOffset) &&
                !HasSeparatingAxis(secondPolygon, firstPolygon, centerOffset.Negated());
        }

        private static bool CircleOverlapsPolygon(Point center, double radius, HitShape shape)
        {
            Span<Point> vertices = stackalloc Point[HitShape.EllipseSegments];
            int count = WritePolygon(shape, vertices);
            double radiusSquared = radius * radius;
            bool inside = true;
            for (int i = 0; i < count; i++)
            {
                var start = vertices[i];
                var end = vertices[(i + 1) % count];
                var edge = new Point(end.X - start.X, end.Z - start.Z);
                var toCenter = new Point(center.X - start.X, center.Z - start.Z);
                if (edge.X * toCenter.Z - edge.Z * toCenter.X < 0d)
                    inside = false;

                double alongEdge = Math.Clamp(Dot(toCenter, edge) / LengthSquared(edge), 0d, 1d);
                var toClosest = new Point(toCenter.X - alongEdge * edge.X, toCenter.Z - alongEdge * edge.Z);
                if (LengthSquared(toClosest) <= radiusSquared)
                    return true;
            }
            return inside;
        }

        private static bool HasSeparatingAxis(ReadOnlySpan<Point> polygon, ReadOnlySpan<Point> other,
            Point centerOffset)
        {
            for (int i = 0; i < polygon.Length; i++)
            {
                var start = polygon[i];
                var end = polygon[(i + 1) % polygon.Length];
                var axis = new Point(start.Z - end.Z, end.X - start.X);
                var (min, max) = Project(polygon, axis);
                var (otherMin, otherMax) = Project(other, axis);
                double shift = Dot(centerOffset, axis);
                if (max < otherMin + shift || otherMax + shift < min)
                    return true;
            }
            return false;
        }

        private static (double Min, double Max) Project(ReadOnlySpan<Point> vertices, Point axis)
        {
            double min = Dot(vertices[0], axis);
            double max = min;
            for (int i = 1; i < vertices.Length; i++)
            {
                double projection = Dot(vertices[i], axis);
                min = Math.Min(min, projection);
                max = Math.Max(max, projection);
            }
            return (min, max);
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
