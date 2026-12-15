using System;
using Hackathon26Win07.Game.Core;
using UnityEngine;

namespace Hackathon26Win07.Game.TypeII
{
    [Serializable]
    public struct HitShapeData
    {
        public HitShapeType type;
        public float radius;
        public Vector2 size;
        public Vector2 offset;

        // Vector2 の y は論理座標の奥行き Z。Transform の位置・倍率は含めない。
        public HitShape ToShape()
        {
            var center = new Vec2(offset.x, offset.y);
            var dimensions = new Vec2(size.x, size.y);
            return type switch
            {
                HitShapeType.Circle => HitShape.Circle(radius, center),
                HitShapeType.Box => HitShape.Box(dimensions, center),
                HitShapeType.Ellipse => HitShape.Ellipse(dimensions, center),
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
        }
    }

    [DisallowMultipleComponent]
    public sealed class HitShapeAuthoring : MonoBehaviour
    {
        [SerializeField] private HitShapeData shape = new HitShapeData { radius = 0.5f, size = Vector2.one };

        public HitShapeData Shape
        {
            get => shape;
            set => shape = value;
        }

        public HitShape ToShape()
        {
            var value = shape.ToShape();
            string problem = value.FindProblem();
            if (problem != null) throw new InvalidOperationException($"{name}: {problem}");
            return value;
        }
    }
}
