using System;

namespace Hackathon26Win07.Game.Core
{
    public enum HitShapeType { Circle, Box, Ellipse }

    public sealed class HitShape
    {
        public const int EllipseSegments = 24;

        public HitShapeType Type { get; }
        public float Radius { get; }
        public Vec2 Size { get; }
        public Vec2 Offset { get; }

        private HitShape(HitShapeType type, float radius, Vec2 size, Vec2 offset)
        {
            Type = type;
            Radius = radius;
            Size = size;
            Offset = offset;
        }

        public static HitShape Circle(float radius, Vec2 offset = default)
            => new HitShape(HitShapeType.Circle, radius, default, offset);

        public static HitShape Box(Vec2 size, Vec2 offset = default)
            => new HitShape(HitShapeType.Box, 0, size, offset);

        public static HitShape Ellipse(Vec2 size, Vec2 offset = default)
            => new HitShape(HitShapeType.Ellipse, 0, size, offset);
    }

    public sealed class HitShapeSet
    {
        public HitShape Pot { get; }
        public HitShape Fire { get; }
        public HitShape Bug { get; }
        public HitShape Falling { get; }
        public HitShape Port { get; }

        public HitShapeSet(HitShape pot, HitShape fire, HitShape bug, HitShape falling, HitShape port)
        {
            Pot = pot ?? throw new ArgumentNullException(nameof(pot));
            Fire = fire ?? throw new ArgumentNullException(nameof(fire));
            Bug = bug ?? throw new ArgumentNullException(nameof(bug));
            Falling = falling ?? throw new ArgumentNullException(nameof(falling));
            Port = port ?? throw new ArgumentNullException(nameof(port));
        }
    }
}
