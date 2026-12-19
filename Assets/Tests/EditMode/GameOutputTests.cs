using System;
using System.Collections.Generic;
using System.Reflection;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeII;
using NUnit.Framework;
using R3;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class GameOutputTests
    {
        [Test]
        public void W12_01_SharedOutputPublishesWorldThenStatusThenEachEvent()
        {
            var simulation = CreateSimulation(1);
            var builder = new ContainerBuilder();
            builder.RegisterInstance(simulation);
            builder.RegisterInstance<IGameResultSink>(new RecordingSink());
            builder.RegisterGameOutput(Guid.NewGuid());
            using var scope = builder.Build();
            var publisher = scope.Resolve<GameOutput>();
            var output = scope.Resolve<IGameOutput>();
            var reader = scope.Resolve<IGameStatusReader>();
            Assert.That(output, Is.SameAs(publisher));
            Assert.That(reader, Is.SameAs(publisher));

            var history = new List<object>();
            var duringEvents = new List<(WorldState, GameStatus)>();
            using var world = output.World.Subscribe(value => history.Add(value));
            using var status = reader.Status.Subscribe(value => history.Add(value));
            using var events = output.Events.Subscribe(value =>
            {
                history.Add(value);
                duringEvents.Add((output.World.CurrentValue, reader.Status.CurrentValue));
            });
            Assert.That(history, Is.EqualTo(new object[] { simulation.Current, GameStatus.Running }));
            history.Clear();

            var change = WithTwoEvents(simulation.Step(default));
            publisher.Publish(change);

            Assert.That(history, Is.EqualTo(new object[] {
                change.State, GameStatus.Finished, change.Events[0], change.Events[1]
            }));
            var expected = (change.State, GameStatus.Finished);
            Assert.That(duringEvents, Is.EqualTo(new[] { expected, expected }));
        }

        [Test]
        public void W12_02_LateSubscribersReceiveOnlyCurrentValuesAndCanUnsubscribe()
        {
            var simulation = CreateSimulation(2);
            using var output = new GameOutput(simulation.Current, Guid.NewGuid(), new RecordingSink());
            output.Publish(WithTwoEvents(simulation.Step(default)));
            output.Publish(simulation.Apply(ControlRequest.Pause));

            var history = new List<object>();
            using (output.World.Subscribe(value => history.Add(value)))
            using (output.Status.Subscribe(value => history.Add(value)))
            using (output.Events.Subscribe(value => history.Add(value)))
            {
                Assert.That(history, Is.EqualTo(new object[] { simulation.Current, GameStatus.Paused }));
            }
            history.Clear();
            output.Publish(simulation.Apply(ControlRequest.Resume));
            output.Publish(WithTwoEvents(simulation.Step(default)));
            Assert.That(history, Is.Empty);
        }

        [Test]
        public void W12_03_OnlyTheFinalTransitionSubmitsTheExactResultOnce()
        {
            var simulation = CreateSimulation(2);
            var sessionId = Guid.NewGuid();
            var sink = new RecordingSink();
            using var output = new GameOutput(simulation.Current, sessionId, sink);
            output.Publish(simulation.Step(default));
            output.Publish(simulation.Apply(ControlRequest.Pause));
            output.Publish(simulation.Apply(ControlRequest.Resume));
            Assert.That(sink.Outcomes, Is.Empty);

            var final = simulation.Step(default);
            output.Publish(final);
            Assert.That(sink.Outcomes, Has.Count.EqualTo(1));
            Assert.That(sink.Outcomes[0].SessionId, Is.EqualTo(sessionId));
            Assert.That(sink.Outcomes[0].Result, Is.SameAs(final.Result));
            output.Publish(final);
            Assert.That(sink.Outcomes, Has.Count.EqualTo(1));
        }

        [Test]
        public void W12_03_ExitingWhilePausedDoesNotSubmitEvenIfAnUpdateArrivesLate()
        {
            var simulation = CreateSimulation(1);
            var sink = new RecordingSink();
            var builder = new ContainerBuilder();
            builder.RegisterInstance(simulation);
            builder.RegisterInstance<IGameResultSink>(sink);
            builder.RegisterGameOutput(Guid.NewGuid());
            GameOutput output;
            using (var scope = builder.Build())
            {
                output = scope.Resolve<GameOutput>();
                output.Publish(simulation.Apply(ControlRequest.Pause));
            }

            simulation.Apply(ControlRequest.Resume);
            output.Publish(simulation.Step(default));
            Assert.That(sink.Outcomes, Is.Empty);
        }

        // B10の仮Coreは1遷移で最大1件しか返さない。Coreの生成権限を広げず、事象列だけをテスト用に組む。
        static TransitionResult WithTwoEvents(TransitionResult change)
        {
            var tick = change.State.Statistics.PlayedTicks;
            var events = new GameEvent[] { new DeliverySucceeded(tick, 100, 1f), new BugBurned(tick, 7, default) };
            return (TransitionResult)Activator.CreateInstance(typeof(TransitionResult),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { change.State, events, change.Result }, null);
        }

        internal static GameSimulation CreateSimulation(long ticks)
        {
            var shape = HitShape.Circle(0.5f);
            return new GameSimulation(new GameRules(ticks, "none", 16, 6),
                new HitShapeSet(shape, shape, shape, shape, shape, shape),
                new LayoutRule(new[] { new Vec2(0, 0), new Vec2(16, 0), new Vec2(16, 6), new Vec2(0, 6) },
                    new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(6, 3), [SpawnIds.Fire] = new Vec2(10, 3) },
                    new[] { new Vec2(0, 3), new Vec2(16, 3) }), seed: 1);
        }

        sealed class RecordingSink : IGameResultSink
        {
            public readonly List<GameOutcome> Outcomes = new List<GameOutcome>();
            public void Submit(GameOutcome outcome) => Outcomes.Add(outcome);
        }
    }
}
