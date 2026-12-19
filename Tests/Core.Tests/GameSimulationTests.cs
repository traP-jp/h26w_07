using System.Collections.Generic;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // B10 の最小営業で Type II の配線に必要なふるまいを確認する。
    public sealed class GameSimulationTests
    {
        private static GameSimulation Create(long durationTicks)
        {
            var rules = new GameRules(durationTicks, "none", 12, 6);
            var circle = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(circle, circle, circle, circle, circle, HitShape.Circle(0.25f));
            var layout = new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(12, 0), new Vec2(12, 6), new Vec2(0, 6) },
                new Dictionary<string, Vec2>
                {
                    [SpawnIds.Pot] = new Vec2(5, 3),
                    [SpawnIds.Fire] = new Vec2(7, 3)
                },
                new[] { new Vec2(0, 3), new Vec2(12, 3) });
            return new GameSimulation(rules, shapes, layout, 1);
        }

        [Test]
        public void FirstInteractionEmitsOneEventAndFinishedProducesOneResult()
        {
            var game = Create(2);
            var initial = game.Current;
            var input = new InputFrame(new PotInput(default, true), new FireInput(default, 0.8f, 0));
            var first = game.Step(input);
            var final = game.Step(input);

            Assert.That(initial.Status, Is.EqualTo(GameStatus.Running));
            Assert.That(initial.Statistics.PlayedTicks, Is.Zero);
            Assert.That(initial.Statistics.Score, Is.Zero);
            Assert.That(first.State.RemainingTicks, Is.EqualTo(1));
            Assert.That(first.State.Fire.Power, Is.EqualTo(0.8f));
            Assert.That(first.Events, Has.Count.EqualTo(1));
            Assert.That(first.Events[0], Is.TypeOf<DeliverySucceeded>());
            Assert.That(first.Events[0].Tick, Is.EqualTo(1));
            Assert.That(first.Result, Is.Null);
            Assert.That(final.Events, Is.Empty);
            Assert.That(final.State, Is.SameAs(game.Current));
            Assert.That(final.State.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(final.Result.Statistics, Is.SameAs(final.State.Statistics));
            Assert.That(final.Result.Statistics.Score, Is.EqualTo(100));
            Assert.That(final.Result.Statistics.SuccessCount, Is.EqualTo(1));
            Assert.That(game.Apply(ControlRequest.Resume).Result, Is.Null);
            Assert.That(game.Step(input).Result, Is.Null);
            Assert.That(game.Current, Is.SameAs(final.State));
        }

        [Test]
        public void PauseAndResumeDoNotAdvanceTimeOrProduceResults()
        {
            var game = Create(1);
            var pause = game.Apply(ControlRequest.Pause);
            var skipped = game.Step(new InputFrame(new PotInput(default, true), default));
            var resume = game.Apply(ControlRequest.Resume);

            Assert.That(pause.State.Status, Is.EqualTo(GameStatus.Paused));
            Assert.That(pause.Result, Is.Null);
            Assert.That(skipped.State, Is.SameAs(pause.State));
            Assert.That(skipped.Events, Is.Empty);
            Assert.That(skipped.Result, Is.Null);
            Assert.That(resume.State.Status, Is.EqualTo(GameStatus.Running));
            Assert.That(resume.State.RemainingTicks, Is.EqualTo(1));
            Assert.That(resume.Result, Is.Null);
            var final = game.Step(default);
            Assert.That(final.Result.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(final.Result.Statistics.AverageQuality, Is.Null);
            Assert.That(final.Result.Statistics.Score, Is.Zero);
        }

        [Test]
        public void LastTickIncludesItsDeliveryInFinalStatistics()
        {
            var game = Create(1);
            var final = game.Step(new InputFrame(new PotInput(default, true), default));

            Assert.That(final.State.RemainingTicks, Is.Zero);
            Assert.That(final.Events, Has.Count.EqualTo(1));
            Assert.That(final.Result.Statistics.Score, Is.EqualTo(((DeliverySucceeded)final.Events[0]).Score));
            Assert.That(final.Result.Statistics.AverageQuality, Is.EqualTo(1f));
        }
    }
}
