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
        [Category("C01-01")]
        public void MovementSpeedIsIndependentOfDirection(float speed, float x, float z, float expected)
        {
            var start = new Vec2(6f, 3f);
            var position = start;
            for (int tick = 0; tick < 12; tick++)
                position = Movement.Step(position, new Vector2F(x, z), speed / GameRules.TicksPerSecond, MovableArea);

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
        [Category("C01-02")]
        public void MovementStopsAtEdgesAndCorners(float x, float z, float moveX, float moveZ,
            float expectedX, float expectedZ)
        {
            var position = new Vec2(x, z);
            var direction = new Vector2F(moveX, moveZ);
            var pot = Movement.Step(position, direction, 0.1f, MovableArea);
            var fire = Movement.Step(position, direction, 0.15f, MovableArea);

            AssertPosition(pot, expectedX, expectedZ);
            AssertPosition(fire, expectedX, expectedZ);
        }

        [Test]
        [Category("C01-02")]
        public void PotAndFireCanMoveToTheSamePosition()
        {
            var pot = Movement.Step(new Vec2(5.5f, 3f), new Vector2F(1f, 0f), 0.5f, MovableArea);
            var fire = Movement.Step(new Vec2(6.5f, 3f), new Vector2F(-1f, 0f), 0.5f, MovableArea);

            AssertPosition(pot, 6f, 3f);
            AssertPosition(fire, 6f, 3f);
        }

        [Test]
        [Category("C01-02")]
        public void MovementCanFollowAnEdge()
        {
            var position = Movement.Step(new Vec2(0.5f, 2f), new Vector2F(0f, 1f), 1f, MovableArea);
            AssertPosition(position, 0.5f, 3f);
        }

        [Test]
        [Category("C01-02")]
        public void MovementStopsAtAnAngledEdge()
        {
            var area = new[] { new Vec2(1f, 1f), new Vec2(5f, 1f), new Vec2(1f, 5f) };
            var position = Movement.Step(new Vec2(3f, 2f), new Vector2F(1f, 0f), 1.5f, area);
            AssertPosition(position, 4f, 2f);
        }

        [TestCase(4f, 2f, 1f, -1f)]
        [TestCase(2f, 4f, -1f, 1f)]
        [Category("C01-02")]
        public void TangentialMovementKeepsSpeedAtSlantedBoundary(float x, float z, float dx, float dz)
        {
            var area = new[] { new Vec2(1f, 1f), new Vec2(5f, 1f), new Vec2(1f, 5f) };
            var end = Movement.Step(new Vec2(x, z), new Vector2F(dx, dz), 0.05f, area);
            Assert.That((double)end.X + end.Z, Is.LessThanOrEqualTo(6d));
            Assert.That(end.X, Is.EqualTo(x + dx * 0.05d / Math.Sqrt(2d)).Within(0.000001d));
            Assert.That(end.Z, Is.EqualTo(z + dz * 0.05d / Math.Sqrt(2d)).Within(0.000001d));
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
        [Category("C01-03")]
        public void ContactIncludesBoundaryForAllShapePairs(HitShapeType potType, HitShapeType portType,
            float centerDistance, bool expected)
        {
            var pot = CreateShape(potType, 0.5f, new Vec2(0.125f, -0.25f));
            var port = CreateShape(portType, 0.25f, new Vec2(-0.125f, 0.125f));
            var potPosition = new Vec2(centerDistance - 0.125f, 3.25f);
            var portPosition = new Vec2(0.125f, 2.875f);

            Assert.That(Geometry.Overlaps(potPosition, pot, portPosition, port), Is.EqualTo(expected));
            Assert.That(Geometry.Overlaps(portPosition, port, potPosition, pot), Is.EqualTo(expected));
        }

        [TestCase(3f, true)]
        [TestCase(3.0001f, false)]
        [Category("C01-03")]
        public void BoxCornersCanTouchAtTheBoundingRadius(float x, bool expected)
        {
            var shape = HitShape.Box(new Vec2(3f, 3f));
            Assert.That(Geometry.Overlaps(default, shape, new Vec2(x, 3f), shape), Is.EqualTo(expected));
        }

        [TestCase(0.99999f, true)]
        [TestCase(1f, true)]
        [TestCase(1.00001f, false)]
        [Category("C01-03")]
        public void EllipseVertexCanTouchBoxCorner(float x, bool expected)
        {
            var ellipse = HitShape.Ellipse(new Vec2(0.5f, 1.25f));
            var box = HitShape.Box(new Vec2(1.5f, 1f));
            var center = new Vec2(x, 0.5f);
            Assert.That(Geometry.Overlaps(default, ellipse, center, box), Is.EqualTo(expected));
            Assert.That(Geometry.Overlaps(center, box, default, ellipse), Is.EqualTo(expected));
        }

        [TestCase(0.8f, true)]
        [TestCase(0.9f, false)]
        [Category("C01-03")]
        public void EllipseAndBoxTestTheNearCorner(float coordinate, bool expected)
        {
            var ellipse = HitShape.Ellipse(new Vec2(2f, 2f));
            var box = HitShape.Box(new Vec2(0.25f, 0.25f));
            var center = new Vec2(coordinate, coordinate);
            Assert.That(Geometry.Overlaps(default, ellipse, center, box), Is.EqualTo(expected));
            Assert.That(Geometry.Overlaps(center, box, default, ellipse), Is.EqualTo(expected));
        }

        [TestCase(0.625f, true)]
        [TestCase(0.6252f, false)]
        [Category("C01-03")]
        public void CircleNeedsTheClosestVertexAxis(float z, bool expected)
        {
            var ellipse = HitShape.Ellipse(new Vec2(2f, 1f));
            var circle = HitShape.Circle(0.125f);
            Assert.That(Geometry.Overlaps(default, ellipse, new Vec2(0f, z), circle), Is.EqualTo(expected));
        }

        [TestCase(0.5f, true)]
        [TestCase(0.501f, false)]
        [Category("C01-03")]
        public void OffsetDepthAndDiameterAreRespected(float z, bool expected)
        {
            var ellipse = HitShape.Ellipse(new Vec2(2f, 0.5f), new Vec2(0f, 0.125f));
            var box = HitShape.Box(new Vec2(2f, 0.25f));
            Assert.That(Geometry.Overlaps(default, ellipse, new Vec2(0f, z), box), Is.EqualTo(expected));
        }

        [TestCase(0.97f, true)]
        [TestCase(0.9875f, false)]
        [Category("C01-03")]
        public void EllipseUsesTheInscribedPolygon(float x, bool expected)
        {
            var ellipse = HitShape.Ellipse(new Vec2(2f, 2f));
            var circle = HitShape.Circle(0.001f);
            // 後者の小円は真円の内側に収まるが、0度と15度の頂点を結ぶ辺の外にある。
            Assert.That(Geometry.Overlaps(default, ellipse, new Vec2(x, 0.13f), circle), Is.EqualTo(expected));
        }

        [TestCase(1f, -1f, 0.5f, 0, true)]
        [TestCase(0.5f, 1f, 1f, 0, false)]
        [TestCase(0.5f, 1f, 1f, 1, true)]
        [Category("C01-04")]
        public void OnlyTheSpecifiedPortIsCheckedAfterMovement(float startX, float moveX,
            float expectedX, int portIndex, bool expectedContact)
        {
            var pot = new Vec2(startX, 3f);
            var fire = new Vec2(6f, 3f);
            var spawns = new Dictionary<string, Vec2> { [SpawnIds.Pot] = pot, [SpawnIds.Fire] = fire };
            var layout = new LayoutRule(MovableArea, spawns, new[] { new Vec2(0f, 3f), new Vec2(1f, 3f) });
            var other = HitShape.Circle(0.25f);
            var shapes = new HitShapeSet(HitShape.Circle(0.5f), other, other, other, other, other);
            var input = new BoardInput(pot, fire, new Vector2F(moveX, 0f), new Vector2F(0f, 1f), portIndex);

            var result = BoardDispatcher.Step(input, layout, shapes, 0.5f, 0.25f);

            Assert.That(result.TouchesSpecifiedPort, Is.EqualTo(expectedContact));
            AssertPosition(result.PotPosition, expectedX, 3f);
            AssertPosition(result.FirePosition, 6f, 3.25f);
        }

        [TestCase(0f, 1f, 20f)]
        [TestCase(1f, 0f, 220f)]
        [TestCase(null, 0.25f, 70f)]
        [Category("C01-04")]
        public void MovedPositionsAndNewPowerApplyTogether(float? target, float delta, float expected)
        {
            var frame = new InputFrame(new PotInput(new Vector2F(1f, 0f), false),
                new FireInput(new Vector2F(-1f, 0f), target, delta));
            var pot = new Vec2(5.5f, 3f);
            var fire = new Vec2(6.25f, 3f);
            var spawns = new Dictionary<string, Vec2> { [SpawnIds.Pot] = pot, [SpawnIds.Fire] = fire };
            var layout = new LayoutRule(MovableArea, spawns, new[] { new Vec2(0f, 3f) });
            var shape = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape, shape);
            var input = new BoardInput(pot, fire, frame.Pot.Move, frame.Fire.Move, null);

            var moved = BoardDispatcher.Step(input, layout, shapes, 0.5f, 0.25f);
            var power = Heating.UpdateSetPower(0f, frame.Fire);
            var temperature = Heating.CalculateBaseTemperature(moved.PotPosition, moved.FirePosition,
                power, 20f, 220f, 8f);

            Assert.That(moved.TouchesSpecifiedPort, Is.False);
            Assert.That(temperature, Is.EqualTo(expected));
        }

        [TestCase(0f, 0f)]
        [TestCase(null, 0.8f)]
        [TestCase(1f, 1f)]
        [Category("C01-05")]
        public void AbsolutePowerIncludesZero(float? target, float expected)
        {
            var input = new FireInput(default, target, 0f);
            Assert.That(Heating.UpdateSetPower(0.8f, input), Is.EqualTo(expected));
        }

        [TestCase(0.75f, 0.5f, -0.25f, 1f, 0.75f)]
        [TestCase(0.25f, -0.5f, 0.25f, 0f, 0.25f)]
        [Category("C01-06")]
        public void ExcessPowerDeltaIsDiscarded(float start, float firstDelta, float secondDelta,
            float expectedFirst, float expectedSecond)
        {
            var first = Heating.UpdateSetPower(start, new FireInput(default, null, firstDelta));
            var second = Heating.UpdateSetPower(first, new FireInput(default, null, secondDelta));

            Assert.That(first, Is.EqualTo(expectedFirst));
            Assert.That(second, Is.EqualTo(expectedSecond));
        }

        [TestCase(0f, 2f, 0.5f, 95f, TestName = "C01-07 Temperature rises when distance decreases")]
        [TestCase(3f, 4f, 0.75f, 76.25f, TestName = "C01-07 Temperature rises when effective power increases")]
        [Category("C01-07")]
        public void BaseTemperatureIncreasesWithHeating(float x, float z, float power, float expected)
        {
            var baseline = Heating.CalculateBaseTemperature(default, new Vec2(3f, 4f), 0.5f, 20f, 220f, 8f);
            var temperature = Heating.CalculateBaseTemperature(default, new Vec2(x, z), power, 20f, 220f, 8f);

            Assert.That(baseline, Is.EqualTo(57.5f).Within(0.0001f));
            Assert.That(temperature, Is.EqualTo(expected).Within(0.0001f));
            Assert.That(temperature, Is.GreaterThan(baseline));
        }

        [TestCase(0f, 0f)]
        [TestCase(8f, 1f)]
        [TestCase(9f, 1f)]
        [Category("C01-07")]
        public void NoHeatAtZeroPowerOrOutsideReach(float distance, float power)
        {
            Assert.That(Heating.CalculateBaseTemperature(default, new Vec2(distance, 0f), power,
                20f, 220f, 8f), Is.EqualTo(20f));
        }

        [TestCase(220f)]
        [TestCase(247.5f)]
        [Category("C01-08")]
        public void OverlappingCentersAtFullPowerGiveConfiguredMaximum(float maximum)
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
