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

        public string FindProblem()
        {
            static bool Positive(float value) => value > 0 && float.IsFinite(value);
            if (Type == HitShapeType.Circle && !Positive(Radius))
                return "半径には 0 より大きい有限の値を指定してください。";
            if (Type != HitShapeType.Circle && (!Positive(Size.X) || !Positive(Size.Z)))
                return "幅と奥行きには 0 より大きい有限の値を指定してください。";
            if (!float.IsFinite(Offset.X) || !float.IsFinite(Offset.Z))
                return "ずれには有限の値を指定してください。";
            return null;
        }

        public Vec2[] Outline() => Board.Geometry.Outline(this);

        public static bool Overlaps(HitShape a, Vec2 pa, HitShape b, Vec2 pb)
            => Board.Geometry.Overlaps(pa, a, pb, b);
    }

    public sealed class HitShapeSet
    {
        public HitShape Pot { get; }
        public HitShape Fire { get; }
        public HitShape Bug { get; }
        // 氷・油の落ちる範囲。形は種類ごとに決める（仕様書 10.2）
        public HitShape Ice { get; }
        public HitShape Oil { get; }
        public HitShape Port { get; }

        public HitShapeSet(HitShape pot, HitShape fire, HitShape bug, HitShape ice, HitShape oil, HitShape port)
        {
            Pot = pot ?? throw new ArgumentNullException(nameof(pot));
            Fire = fire ?? throw new ArgumentNullException(nameof(fire));
            Bug = bug ?? throw new ArgumentNullException(nameof(bug));
            Ice = ice ?? throw new ArgumentNullException(nameof(ice));
            Oil = oil ?? throw new ArgumentNullException(nameof(oil));
            Port = port ?? throw new ArgumentNullException(nameof(port));
        }
    }
}
