using System;
using Hackathon26Win07.Game.Core.Board;
using Hackathon26Win07.Game.Core.Cooking;
using Hackathon26Win07.Game.Core.Order;
using Hackathon26Win07.Game.Core.Random;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class BugTests
    {
        private static readonly GameRules Rules = new GameRules(600, "test", 12, 6);
        private static readonly Vec2 Start = new Vec2(2, 2);
        private static readonly Vec2 Pot = new Vec2(2, 4);
        private static readonly HitShape Circle = HitShape.Circle(0.5f);
        private static readonly HitShapeSet Shapes = new HitShapeSet(Circle, Circle, Circle, Circle, Circle, Circle);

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

        private static GameRules WithBug(long warning = 0, float clearance = 0) => new GameRules(600, "test", 12, 6,
            0, 0, 0, 0, 0, Array.Empty<DishRule>(), Array.Empty<FlameStageRule>(), 0, 0, 0, 0, 0,
            new BugRule(60, 5, 1, warningTicks: warning, portClearance: clearance));

        private static double Distance(Vec2 a, Vec2 b) =>
            Math.Sqrt(Math.Pow((double)a.X - b.X, 2) + Math.Pow((double)a.Z - b.Z, 2));

        // 本番と同じ6口・12×6。今の指定口だけ、右の納品口だけを避ける実装を落とす。
        [Test, Category("W52")]
        public void ChosenPositionsAvoidEveryPort()
        {
            const float clearance = 1.5f;
            var ports = new[] { new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1),
                new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1) };
            var rules = WithBug(clearance: clearance);
            var near = new int[ports.Length];
            for (ulong seed = 0; seed < 10000; seed++)
            {
                var random = new RandomState(seed);
                var chosen = BoardDispatcher.ChooseBugPosition(rules, ports, random).Position;
                var plain = BoardDispatcher.ChoosePosition(rules, random).Position;
                Assert.That(chosen.HasValue, Is.True, $"Seed {seed}");
                for (int i = 0; i < ports.Length; i++)
                {
                    if (Distance(chosen.Value, ports[i]) <= clearance) Assert.Fail($"Seed {seed}、口 {i}");
                    if (Distance(plain, ports[i]) <= clearance) near[i]++;
                }
            }
            Assert.That(near, Is.All.Positive, "避けなければ、どの口のまわりにも出る");
        }

        [Test, Category("W52")]
        public void ClearanceIncludesTheBoundaryAndZeroKeepsTheOldDraw()
        {
            var random = new RandomState(1);
            var (candidate, next) = BoardDispatcher.ChoosePosition(Rules, random);
            var port = new Vec2(candidate.X * 0.75f, candidate.Z);
            float distance = candidate.X - port.X;

            var onEdge = BoardDispatcher.ChooseBugPosition(WithBug(clearance: distance), new[] { port }, random);
            Assert.That(onEdge.Position, Is.Not.EqualTo(candidate), "ちょうどの距離は避ける");
            Assert.That(onEdge.Next.State, Is.Not.EqualTo(next.State));

            var outside = BoardDispatcher.ChooseBugPosition(WithBug(clearance: MathF.BitDecrement(distance)),
                new[] { port }, random);
            Assert.That(outside.Position, Is.EqualTo(candidate));
            Assert.That(outside.Next.State, Is.EqualTo(next.State));

            var off = BoardDispatcher.ChooseBugPosition(WithBug(), new[] { candidate }, random);
            Assert.That(off.Position, Is.EqualTo(candidate), "0 なら口の上でも避けない");
            Assert.That(off.Next.State, Is.EqualTo(next.State));
        }

        [Test, Category("W52")]
        public void NoRoomStopsAfterSixteenTriesWithoutABug()
        {
            var random = new RandomState(7);
            var result = BoardDispatcher.ChooseBugPosition(WithBug(clearance: 100), new[] { Start }, random);
            Assert.That(result.Position, Is.Null);
            for (int i = 0; i < 32; i++) random = random.Draw().Next;
            Assert.That(result.Next.State, Is.EqualTo(random.State));
        }

        // 予告 4・寿命 5。Tick 10 に抽選した虫は Tick 14 に出現し、Tick 19 に退場する。
        [TestCase(10, true)]
        [TestCase(13, true)]
        [TestCase(14, false)]
        [Category("W52")]
        public void WarnedBugNeitherMovesNorTouchesNorDraws(int tick, bool warned)
        {
            var rules = WithBug(warning: 4);
            var bug = BoardDispatcher.SpawnBug(3, Start, 10, null, rules.Bug).Value;
            Assert.That(bug.ExitTick, Is.EqualTo(19));
            Assert.That(BoardDispatcher.IsBugWarned(bug, tick, rules.Bug), Is.EqualTo(warned));

            var random = new RandomState(5);
            var board = new BoardResult(Start, Start, false);
            var (contact, next) = BoardDispatcher.UpdateBug(bug, tick, board, Shapes, rules, random);
            Assert.That(contact.Value.Bug, Is.EqualTo(bug));
            Assert.That((contact.Value.TouchesPot, contact.Value.TouchesFire), Is.EqualTo((!warned, !warned)));
            Assert.That(next.State, Is.EqualTo(random.State));
        }
    }
}
