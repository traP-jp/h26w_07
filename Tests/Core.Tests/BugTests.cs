using System;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class BugTests
    {
        private static readonly GameRules Rules = new GameRules(600, "test", 12, 6);
        private static readonly Vec2 Start = new Vec2(2, 2);
        private static readonly Vec2 Pot = new Vec2(2, 4);
        private static readonly HitShape Circle = HitShape.Circle(0.5f);
        private static readonly HitShapeSet Shapes = new HitShapeSet(Circle, Circle, Circle, Circle, Circle);

        [TestCase(0.8f, true)]
        [TestCase(1f, true)]
        [TestCase(0.8f, false)]
        [Category("C04-01")]
        public void MaximumStageBurnsOnlyTheTouchingBugEvenAtTheThreshold(float effectivePower, bool pot)
        {
            var result = HazardResolution.ResolveBug(17, pot, true, effectivePower, 0.8f);
            Assert.That(result.Burned, Is.True);
            Assert.That(result.MixedCount, Is.Zero);
            Assert.That(result.RemovedId, Is.EqualTo(17));
            var other = HazardResolution.ResolveBug(19, false, false, effectivePower, 0.8f);
            Assert.That(other.RemovedId, Is.Null);
        }

        [TestCase(true, true, 0.7999f, 1)]
        [TestCase(true, false, 1f, 1)]
        [TestCase(false, false, 1f, 0)]
        [TestCase(false, true, 0.4f, 0)]
        [Category("C04-02")]
        public void OnlyAnUnburnedPotContactAddsOneBug(bool pot, bool fire, float effectivePower, int count)
        {
            var result = HazardResolution.ResolveBug(9, pot, fire, effectivePower, 0.8f);
            Assert.That(result.Burned, Is.False);
            Assert.That(result.MixedCount, Is.EqualTo(count));
            Assert.That(result.RemovedId, Is.EqualTo(count == 1 ? 9 : (int?)null));
        }

        [TestCase(0.4f, 0.75)]
        [TestCase(0.8f, 1.0)]
        [Category("C04-02")]
        public void DeliveryUsesTheCountAfterResolvingTheEffectivePower(float power, double quality)
        {
            var result = HazardResolution.ResolveBug(9, true, true, power, 0.8f);
            var held = OrderManagement.AwaitPickup(0, true, true, 1);
            var update = new DishUpdate(10, 0, held.Dish.Value.Bugs + result.MixedCount, DishFailure.None);
            var input = new OrderInput(held, default, true, true, update);
            var end = OrderDispatcher.Step(input, 1, 10, 100, 0.25m, 2);
            Assert.That(end.Completed.Value.Quality, Is.EqualTo((decimal)quality));
        }

        [Test, Category("C04-03")]
        public void NonContactBugExitsAtItsDeadlineWithoutContamination()
        {
            var bug = HazardMotion.TrySpawnBug(12, Start, 10, 0, 10, 3).Value;
            Assert.That(bug.ExitTick, Is.EqualTo(13));
            for (long tick = 11; tick < 13; tick++)
            {
                bug = HazardMotion.MoveBug(bug, tick, Pot, 0, 0.5f, 0, Rules).Value;
                Assert.That(bug.Id, Is.EqualTo(12));
                Assert.That(bug.Position, Is.EqualTo(new Vec2(2 + (tick - 10) * 0.5f, 2)));
                var result = HazardResolution.ResolveBug(bug.Id, false, false, 1, 0.8f);
                Assert.That(result.MixedCount, Is.Zero);
                Assert.That(result.RemovedId, Is.Null);
            }
            Assert.That(HazardMotion.MoveBug(bug, 13, Pot, 0, 0.5f, 0, Rules), Is.Null);
        }

        [TestCase(9, true, false)]
        [TestCase(10, true, true)]
        [TestCase(12, true, true)]
        [TestCase(12, false, false)]
        public void SpawnRequiresBothTheConfiguredIntervalAndADraw(int elapsed, bool drawn, bool appears)
        {
            var bug = HazardMotion.TrySpawnBug(3, drawn ? Start : (Vec2?)null, 20 + elapsed, 20, 10, 5);
            Assert.That(bug.HasValue, Is.EqualTo(appears));
        }

        [TestCase(0f, 0f, 3f, 2f)]
        [TestCase(0f, 0.25f, 2.75f, 2.25f)]
        [TestCase(MathF.PI, 0.25f, 1.25f, 2.25f)]
        [TestCase(0f, 1f, 2f, 3f)]
        public void MovementBlendsTheDrawnDirectionWithTracking(float angle, float tracking, float x, float z)
        {
            var bug = new BugState(1, Start, 12);
            var next = HazardMotion.MoveBug(bug, 2, Pot, angle, 1, tracking, Rules).Value;
            Assert.That(next.Position.X, Is.EqualTo(x).Within(0.00001f));
            Assert.That(next.Position.Z, Is.EqualTo(z).Within(0.00001f));
            Assert.That(next.ExitTick, Is.EqualTo(12));
            Assert.That(bug.Position, Is.EqualTo(Start));
        }

        [Test]
        public void FirstSpawnHasNoPreviousTickAndStillRequiresADraw()
        {
            Assert.That(HazardMotion.TrySpawnBug(1, null, 1, null, 60, 5), Is.Null);
            var bug = HazardMotion.TrySpawnBug(1, Start, 1, null, 60, 5).Value;
            Assert.That(bug.ExitTick, Is.EqualTo(6));
            Assert.That(bug.Position, Is.EqualTo(Start));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                HazardMotion.TrySpawnBug(1, Start, 1, long.MinValue, 60, 5));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void NonFiniteDrawsCannotIntroduceInvalidCoordinatesEvenWithFullTracking(float invalid)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                HazardMotion.TrySpawnBug(1, new Vec2(0, invalid), 1, null, 60, 5));
            var bug = new BugState(1, Start, 12);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                HazardMotion.MoveBug(bug, 2, Pot, invalid, 1, 1, Rules));
        }

        [TestCase(0f, 0f, 12f, 2f)]
        [TestCase(MathF.PI / 2, 0f, 2f, 6f)]
        [TestCase(0f, 1f, 2f, 4f)]
        public void MovementStaysOnTheBoardAndTrackingStopsAtThePot(float angle, float tracking, float x, float z)
        {
            var bug = new BugState(1, Start, 12);
            var next = HazardMotion.MoveBug(bug, 2, Pot, angle, 15, tracking, Rules).Value;
            Assert.That(next.Position.X, Is.EqualTo(x).Within(0.00001f));
            Assert.That(next.Position.Z, Is.EqualTo(z).Within(0.00001f));
        }

        [Test]
        public void ContactUsesTheMovedPositionAndSkipsAnExpiredBug()
        {
            var bug = new BugState(8, Start, 4);
            var board = new BoardResult(Pot, new Vec2(2, 1), false);
            var spawn = BoardDispatcher.CheckBug(bug, board, Shapes);
            Assert.That(spawn.TouchesFire, Is.True);
            Assert.That(spawn.TouchesPot, Is.False);
            var moved = BoardDispatcher.AdvanceBug(bug, 3, board, Shapes, 0, 1, 1, Rules).Value;
            Assert.That(moved.TouchesFire, Is.False);
            Assert.That(moved.TouchesPot, Is.True);
            Assert.That(BoardDispatcher.AdvanceBug(moved.Bug, 4, board, Shapes, 0, 1, 1, Rules), Is.Null);
        }
    }
}
