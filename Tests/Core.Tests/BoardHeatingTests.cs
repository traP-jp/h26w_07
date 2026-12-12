using System;
using System.Collections.Generic;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    [TestFixture]
    public sealed class BoardHeatingTests
    {
        private static readonly Vec2[] MovableArea =
        {
            new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f),
            new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f)
        };

        [TestCase(3f, 0f, 0f, 0f)]
        [TestCase(3f, 1f, 0f, 0.6f)]
        [TestCase(3f, 1f, 1f, 0.6f)]
        [TestCase(6f, 0f, 0f, 0f)]
        [TestCase(6f, 1f, 0f, 1.2f)]
        [TestCase(6f, 1f, 1f, 1.2f)]
        public void C01_01_MovementSpeedIsIndependentOfDirection(float speed, float x, float z, float expected)
        {
            var start = new Vec2(6f, 3f);
            var position = start;
            for (int tick = 0; tick < 12; tick++)
                position = Movement.Step(position, new Vector2F(x, z), speed, MovableArea);

            var dx = position.X - start.X;
            var dz = position.Z - start.Z;
            Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.EqualTo(expected).Within(0.00001d));
        }

        [TestCase(0.55f, 3f, -1f, 0f, 0.5f, 3f)]
        [TestCase(11.45f, 3f, 1f, 0f, 11.5f, 3f)]
        [TestCase(6f, 0.55f, 0f, -1f, 6f, 0.5f)]
        [TestCase(6f, 5.45f, 0f, 1f, 6f, 5.5f)]
        [TestCase(0.5f, 0.5f, -1f, -1f, 0.5f, 0.5f)]
        [TestCase(11.5f, 0.5f, 1f, -1f, 11.5f, 0.5f)]
        [TestCase(11.5f, 5.5f, 1f, 1f, 11.5f, 5.5f)]
        [TestCase(0.5f, 5.5f, -1f, 1f, 0.5f, 5.5f)]
        public void C01_02_MovementStopsAtEdgesAndCorners(float x, float z, float moveX, float moveZ,
            float expectedX, float expectedZ)
        {
            var position = new Vec2(x, z);
            var direction = new Vector2F(moveX, moveZ);
            var pot = Movement.Step(position, direction, 6f, MovableArea);
            var fire = Movement.Step(position, direction, 9f, MovableArea);

            AssertPosition(pot, expectedX, expectedZ);
            AssertPosition(fire, expectedX, expectedZ);
        }

        [Test]
        public void C01_02_PotAndFireCanMoveToTheSamePosition()
        {
            var pot = Movement.Step(new Vec2(5.5f, 3f), new Vector2F(1f, 0f), 30f, MovableArea);
            var fire = Movement.Step(new Vec2(6.5f, 3f), new Vector2F(-1f, 0f), 30f, MovableArea);

            AssertPosition(pot, 6f, 3f);
            AssertPosition(fire, 6f, 3f);
        }

        [Test]
        public void C01_02_MovementCanFollowAnEdge()
        {
            var position = Movement.Step(new Vec2(0.5f, 2f), new Vector2F(0f, 1f), 60f, MovableArea);
            AssertPosition(position, 0.5f, 3f);
        }

        [Test]
        public void C01_02_MovementStopsAtAnAngledEdge()
        {
            var area = new[] { new Vec2(1f, 1f), new Vec2(5f, 1f), new Vec2(1f, 5f) };
            var position = Movement.Step(new Vec2(2f, 2f), new Vector2F(1f, 0f), 180f, area);
            AssertPosition(position, 4f, 2f);
        }

        private static IEnumerable<TestCaseData> PortContacts()
        {
            var types = new[] { HitShapeType.Circle, HitShapeType.Box, HitShapeType.Ellipse };
            foreach (var pot in types)
            foreach (var port in types)
            {
                yield return new TestCaseData(pot, port, 0.76f, false).SetName($"C01-03 {pot}/{port} separated");
                yield return new TestCaseData(pot, port, 0.75f, true).SetName($"C01-03 {pot}/{port} tangent");
                yield return new TestCaseData(pot, port, 0.74f, true).SetName($"C01-03 {pot}/{port} overlapping");
            }
        }

        [TestCaseSource(nameof(PortContacts))]
        public void C01_03_ContactIncludesBoundaryForAllShapePairs(HitShapeType potType, HitShapeType portType,
            float centerDistance, bool expected)
        {
            var pot = CreateShape(potType, 0.5f, new Vec2(0.125f, -0.25f));
            var port = CreateShape(portType, 0.25f, new Vec2(-0.125f, 0.125f));
            var potPosition = new Vec2(centerDistance - 0.125f, 3.25f);
            var portPosition = new Vec2(0.125f, 2.875f);

            Assert.That(Geometry.Overlaps(potPosition, pot, portPosition, port), Is.EqualTo(expected));
        }

        [TestCase(0.97f, true)]
        [TestCase(0.9875f, false)]
        public void C01_03_EllipseUsesTheInscribedPolygon(float x, bool expected)
        {
            var ellipse = HitShape.Ellipse(new Vec2(2f, 2f));
            var circle = HitShape.Circle(0.001f);
            // 後者の小円は真円の内側に収まるが、0度と15度の頂点を結ぶ辺の外にある。
            Assert.That(Geometry.Overlaps(default, ellipse, new Vec2(x, 0.13f), circle), Is.EqualTo(expected));
        }

        [TestCase(1f, -1f, 0.5f, true)]
        [TestCase(0.5f, 1f, 1f, false)]
        public void C01_04_OnlyTheSpecifiedPortIsCheckedAfterMovement(float startX, float moveX,
            float expectedX, bool expectedContact)
        {
            var pot = new Vec2(startX, 3f);
            var fire = new Vec2(6f, 3f);
            var spawns = new Dictionary<string, Vec2> { [SpawnIds.Pot] = pot, [SpawnIds.Fire] = fire };
            var layout = new LayoutRule(MovableArea, spawns, new[] { new Vec2(0f, 3f), new Vec2(1f, 3f) });
            var other = HitShape.Circle(0.25f);
            var shapes = new HitShapeSet(HitShape.Circle(0.5f), other, other, other, other);
            var input = new BoardInput(pot, fire, new Vector2F(moveX, 0f), new Vector2F(0f, 1f), 0);

            var result = BoardDispatcher.Step(input, layout, shapes, 30f, 15f);

            Assert.That(result.TouchesSpecifiedPort, Is.EqualTo(expectedContact));
            AssertPosition(result.PotPosition, expectedX, 3f);
            AssertPosition(result.FirePosition, 6f, 3.25f);
        }

        [TestCase(0f, 0f)]
        [TestCase(null, 0.8f)]
        [TestCase(1f, 1f)]
        public void C01_05_AbsolutePowerIncludesZero(float? target, float expected)
        {
            var input = new FireInput(default, target, 0f);
            Assert.That(Heating.UpdateSetPower(0.8f, input), Is.EqualTo(expected));
        }

        [TestCase(0.75f, 0.5f, -0.25f, 1f, 0.75f)]
        [TestCase(0.25f, -0.5f, 0.25f, 0f, 0.25f)]
        public void C01_06_ExcessPowerDeltaIsDiscarded(float start, float firstDelta, float secondDelta,
            float expectedFirst, float expectedSecond)
        {
            var first = Heating.UpdateSetPower(start, new FireInput(default, null, firstDelta));
            var second = Heating.UpdateSetPower(first, new FireInput(default, null, secondDelta));

            Assert.That(first, Is.EqualTo(expectedFirst));
            Assert.That(second, Is.EqualTo(expectedSecond));
        }

        [TestCase(0f, 2f, 0.5f, 95f, TestName = "C01-07 Temperature rises when distance decreases")]
        [TestCase(3f, 4f, 0.75f, 76.25f, TestName = "C01-07 Temperature rises when effective power increases")]
        public void C01_07_BaseTemperatureIncreasesWithHeating(float x, float z, float power, float expected)
        {
            var baseline = Heating.CalculateBaseTemperature(default, new Vec2(3f, 4f), 0.5f, 20f, 220f, 8f);
            var temperature = Heating.CalculateBaseTemperature(default, new Vec2(x, z), power, 20f, 220f, 8f);

            Assert.That(baseline, Is.EqualTo(57.5f).Within(0.0001f));
            Assert.That(temperature, Is.EqualTo(expected).Within(0.0001f));
            Assert.That(temperature, Is.GreaterThan(baseline));
        }

        [TestCase(220f)]
        [TestCase(247.5f)]
        public void C01_08_OverlappingCentersAtFullPowerGiveConfiguredMaximum(float maximum)
        {
            var center = new Vec2(6f, 3f);
            Assert.That(Heating.CalculateBaseTemperature(center, center, 1f, 20f, maximum, 8f),
                Is.EqualTo(maximum));
        }

        private static HitShape CreateShape(HitShapeType type, float halfWidth, Vec2 offset)
        {
            var size = new Vec2(halfWidth * 2f, halfWidth * 1.5f);
            return type switch
            {
                HitShapeType.Circle => HitShape.Circle(halfWidth, offset),
                HitShapeType.Box => HitShape.Box(size, offset),
                HitShapeType.Ellipse => HitShape.Ellipse(size, offset),
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
        }

        private static void AssertPosition(Vec2 position, float x, float z)
        {
            Assert.That(position.X, Is.EqualTo(x));
            Assert.That(position.Z, Is.EqualTo(z));
        }
    }
}
