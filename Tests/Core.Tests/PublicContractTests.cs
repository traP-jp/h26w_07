using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class PublicContractTests
    {
        [Test]
        public void InputSeparatesNoTargetFromZeroAndSuppressesRelativeInput()
        {
            var pot = new PotInput(new Vector2F(1, 0), true);
            var absolute = new InputFrame(pot, new FireInput(new Vector2F(0, 1), 0, 0.5f));
            var relative = new FireInput(default, null, -0.2f);

            Assert.That(absolute.Pot.Interact, Is.True);
            Assert.That(absolute.Pot.Move.X, Is.EqualTo(1));
            Assert.That(absolute.Fire.Move.Y, Is.EqualTo(1));
            Assert.That(absolute.Fire.PowerTarget, Is.EqualTo(0));
            Assert.That(absolute.Fire.PowerDelta, Is.Zero);
            Assert.That(relative.PowerTarget, Is.Null);
            Assert.That(relative.PowerDelta, Is.EqualTo(-0.2f));
        }

        [Test]
        public void PowerRejectsInvalidTargetsAndNonFiniteDeltasWithoutClampingFiniteDeltas()
        {
            foreach (float target in new[] { -0.1f, 1.1f, float.NaN, float.PositiveInfinity })
                Assert.Throws<ArgumentOutOfRangeException>(() => new FireInput(default, target, 0));
            foreach (float delta in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                Assert.Throws<ArgumentOutOfRangeException>(() => new FireInput(default, null, delta));
            Assert.That(new FireInput(default, null, -2f).PowerDelta, Is.EqualTo(-2f));
        }

        [Test]
        public void LayoutOwnsCopiesOfStageData()
        {
            var area = new[] { new Vec2(1, 1), new Vec2(2, 1), new Vec2(2, 2) };
            var spawns = new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(1, 1) };
            var ports = new List<Vec2> { new Vec2(0, 1) };
            var layout = new LayoutRule(area, spawns, ports);

            area[0] = default;
            spawns.Clear();
            ports.Clear();

            Assert.That(layout.MovableArea[0].X, Is.EqualTo(1));
            Assert.That(layout.Spawns[SpawnIds.Pot].Z, Is.EqualTo(1));
            Assert.That(layout.Ports, Has.Count.EqualTo(1));
            Assert.That(layout.MovableArea, Is.Not.InstanceOf<IList<Vec2>>());
            Assert.That(layout.Spawns, Is.Not.InstanceOf<IDictionary<string, Vec2>>());
            Assert.That(layout.Ports, Is.Not.InstanceOf<IList<Vec2>>());
            Assert.That(layout.Spawns, Is.Not.InstanceOf<System.Collections.ICollection>());
            Assert.That(layout.Spawns.Keys, Is.Not.InstanceOf<System.Collections.ICollection>());
            Assert.That(layout.Spawns.Values, Is.Not.InstanceOf<System.Collections.ICollection>());
        }

        [Test]
        public void StateAndEventCollectionsRemainUnchangedAfterSourceUpdates()
        {
            var hazards = new List<HazardState> { new HazardState(1, "bug", default, "moving") };
            var state = new WorldState(GameStatus.Running, new GameStatistics(0, 0, 0, null, 5), 10,
                default, default, default, default, hazards);
            var events = new GameEvent[] { new BugBurned(5, 1, default), new DeliverySucceeded(5, 100, 1f) };
            var transition = new TransitionResult(state, events);

            hazards.Clear();
            events[0] = events[1];

            Assert.That(state.Hazards[0].Id, Is.EqualTo(1));
            Assert.That(transition.Events[0], Is.TypeOf<BugBurned>());
            Assert.That(transition.Events[1], Is.TypeOf<DeliverySucceeded>());
            Assert.That(transition.Result, Is.Null);
            Assert.That(state.Hazards, Is.Not.InstanceOf<System.Collections.ICollection>());
            Assert.That(transition.Events, Is.Not.InstanceOf<System.Collections.ICollection>());
        }

        [Test]
        public void OnlyCoreCanCreateFinalResults()
        {
            Assert.That(typeof(GameResult).IsSealed, Is.True);
            Assert.That(typeof(GameResult).GetConstructors(), Is.Empty);
            Assert.That(typeof(GameResult).GetProperty(nameof(GameResult.Statistics)).CanWrite, Is.False);
        }

        [Test]
        public void QualityDistinguishesNoOrdersFromAllFailures()
        {
            Assert.That(new GameStatistics(0, 0, 0, null, 0).AverageQuality, Is.Null);
            Assert.That(new GameStatistics(0, 0, 1, 0f, 10).AverageQuality, Is.EqualTo(0f));
            Assert.That(new GameStatistics(100, 1, 1, 0.5f, 20).AverageQuality, Is.EqualTo(0.5f));
        }

        [TestCase(0, 0, 0f)]
        [TestCase(0, 1, null)]
        [TestCase(0, 1, 0.1f)]
        [TestCase(1, 0, float.NaN)]
        [TestCase(1, 0, 1.1f)]
        [TestCase(1, 0, -0.1f)]
        public void QualityRejectsInconsistentSnapshots(int successes, int failures, float? average)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameStatistics(0, successes, failures, average, 10));
        }
    }
}
