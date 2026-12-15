using System;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class HitShapeAuthoringTests
    {
        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NaN)]
        public void RejectsInvalidDimensionsAndKeepsValidShapes(float invalid)
        {
            Assert.That(HitShape.Circle(invalid).FindProblem(), Is.Not.Null);
            Assert.That(HitShape.Box(new Vec2(1, invalid)).FindProblem(), Is.Not.Null);
            Assert.That(HitShape.Ellipse(new Vec2(invalid, 1)).FindProblem(), Is.Not.Null);
            Assert.That(HitShape.Circle(1).FindProblem(), Is.Null);
            Assert.That(HitShape.Box(new Vec2(1, 2)).FindProblem(), Is.Null);
            Assert.That(HitShape.Ellipse(new Vec2(1, 2)).FindProblem(), Is.Null);
        }

        [Test]
        public void OutlineIncludesTheOffsetAndUsesTheSameInscribedPolygonAsContact()
        {
            var offset = new Vec2(1, -2);
            var ellipse = HitShape.Ellipse(new Vec2(2, 4), offset);
            var points = ellipse.Outline();
            Assert.That(points, Has.Length.EqualTo(24));
            for (int i = 0; i < points.Length; i++)
            {
                double angle = 2 * Math.PI * i / points.Length;
                Assert.That(points[i].X, Is.EqualTo(1 + Math.Cos(angle)).Within(0.000001));
                Assert.That(points[i].Z, Is.EqualTo(-2 + 2 * Math.Sin(angle)).Within(0.000001));
            }
            var circle = HitShape.Circle(0.5f);
            Assert.That(HitShape.Overlaps(ellipse, default, circle, new Vec2(2.5f, -2)), Is.True);
            Assert.That(HitShape.Overlaps(ellipse, default, circle, new Vec2(2.51f, -2)), Is.False);
            Assert.That(HitShape.Box(new Vec2(2, 4), offset).Outline(), Is.EqualTo(new[]
            {
                new Vec2(0, -4), new Vec2(2, -4), new Vec2(2, 0), new Vec2(0, 0)
            }));
            Assert.That(HitShape.Circle(0.5f, offset).Outline()[0], Is.EqualTo(new Vec2(1.5f, -2)));
        }
    }
}
