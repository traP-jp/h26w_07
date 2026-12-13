using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    public sealed class BusinessTests
    {
        // 指定口は左右に1つずつ。両口に同時に届く鍋で、操作の再利用も検出する。
        private static GameSimulation Create(int duration = 12, int limit = 8, int required = 2,
            float min = 20, float max = 180, long burnLimit = 200, float overcook = 2,
            float bug = 0, float fall = 0, float oil = 0, int warning = 1,
            int bugInterval = 200, int fallInterval = 200, int reaction = 2, int arrival = 1,
            float potRadius = 0.25f, float fireRadius = 0.25f, float bugRadius = 0.25f,
            float fireX = 5, int seed = 0, bool twoSteps = false, int baseScore = 100,
            bool separatePorts = false)
        {
            var difficulty = new DifficultyRule(new[] { new DishWeight("rice", 1, 1) },
                0.75f, 0.25f, 2, 0.3f, bug, bug, fall, fall, oil, 1,
                fallInterval, warning, arrival, new IceRule(0.5f, 5, 30, 5));
            var steps = twoSteps
                ? new[] { new StepRule("fry", 1, min, max), new StepRule("finish", 1, 50, 80) }
                : new[] { new StepRule("fry", required, min, max) };
            var dish = new DishRule("rice", baseScore, limit, steps);
            var stages = new[] { new FlameStageRule(0, false), new FlameStageRule(0.25f, false),
                new FlameStageRule(0.5f, false), new FlameStageRule(0.75f, true) };
            var rules = new GameRules(duration, "normal", 10, 10, 1, 1, 20, 220, 5, new[] { dish },
                stages, burnLimit, 1, overcook, 0.25m, reaction, new BugRule(bugInterval, 25, 1), difficulty);
            var shapes = new HitShapeSet(HitShape.Circle(potRadius), HitShape.Circle(fireRadius),
                HitShape.Circle(bugRadius), HitShape.Circle(0.1f), HitShape.Circle(separatePorts ? 0.25f : 6));
            var layout = new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5, 5), [SpawnIds.Fire] = new Vec2(fireX, 5) },
                new[] { new Vec2(separatePorts ? 5 : 0, 5), new Vec2(10, 5) });
            return new GameSimulation(rules, shapes, layout, seed);
        }

        private static TransitionResult Tick(GameSimulation game, bool press = false, float? power = null,
            float potX = 0, float fireX = 0) =>
            game.Step(new InputFrame(new PotInput(new Vector2F(potX, 0), press),
                new FireInput(new Vector2F(fireX, 0), power, 0)));

        [Test, Category("SIM-01")]
        public void PickupCookingCompletionHoldingDeliveryAndSingleReaction()
        {
            var game = Create(min: 110, max: 130, arrival: 2);
            Assert.That(Tick(game, true).State.Pot.HasOrder, Is.False);
            var pickup = Tick(game, true, 0.5f).State;
            Assert.That(pickup.Pot.HasOrder, Is.True);
            Assert.That(pickup.Order.RemainingTicks, Is.EqualTo(8));
            Assert.That(pickup.Order.Progress, Is.Zero);
            Assert.That(Tick(game).State.Order.Progress, Is.EqualTo(0.5f));
            var cooked = Tick(game).State;
            Assert.That(cooked.Order.Progress, Is.EqualTo(1f));
            Assert.That(cooked.Pot.HasOrder, Is.True);
            var served = Tick(game, true, 0);
            Assert.That(served.State.Pot.HasOrder, Is.False);
            Assert.That(served.State.Customer.Quality, Is.EqualTo(1f));
            Assert.That(served.Events.Single(), Is.TypeOf<DeliverySucceeded>());
            var reacting = Tick(game, true).State;
            Assert.That(reacting.Statistics.SuccessCount, Is.EqualTo(1));
            Assert.That(reacting.Statistics.Score, Is.EqualTo(100));
            Assert.That(reacting.Customer.ReactionRemainingTicks, Is.EqualTo(1));
        }

        [TestCase(0.5f, 0.5f, 0)]
        [TestCase(1f, 0f, 1)]
        [Category("SIM-01"), Category("C07-05")]
        public void PickupAndControlsCannotHeatOrAdvanceDeadlines(float power, float progress, int burn)
        {
            var game = Create(min: 110, max: 130);
            var initial = Tick(game, true, power).State;
            Assert.That(initial.Order.Progress, Is.Zero);
            Assert.That(initial.Order.BurnPoints, Is.Zero);
            Assert.That(initial.Order.RemainingTicks, Is.EqualTo(8));
            var paused = game.Apply(ControlRequest.Pause);
            Assert.That(paused.State.Status, Is.EqualTo(GameStatus.Paused));
            Assert.That(paused.Result, Is.Null);
            Assert.That(Tick(game, true, 0, 1, 1).State, Is.SameAs(paused.State));
            var resumed = game.Apply(ControlRequest.Resume);
            Assert.That(resumed.Result, Is.Null);
            Assert.That(resumed.State.Status, Is.EqualTo(GameStatus.Running));
            Assert.That(resumed.State.Order, Is.EqualTo(initial.Order));
            Assert.That(resumed.State.Fire, Is.EqualTo(initial.Fire));
            Assert.That(resumed.State.Pot, Is.EqualTo(initial.Pot));
            Assert.That(resumed.State.Statistics.PlayedTicks, Is.EqualTo(1));
            var first = Tick(game).State;
            Assert.That(first.Statistics.PlayedTicks, Is.EqualTo(2));
            Assert.That(first.Order.RemainingTicks, Is.EqualTo(7));
            Assert.That(first.Order.Progress, Is.EqualTo(progress));
            Assert.That(first.Order.BurnPoints, Is.EqualTo(burn));
        }

        [Test, Category("SIM-02")]
        public void TemperatureUsesBothNewPositionsAndNewAbsolutePower()
        {
            var game = Create(min: 179, max: 181, fireX: 7);
            Tick(game, true, 0.5f);
            var state = Tick(game, power: 0.8f, potX: 1, fireX: -1).State;
            Assert.That(state.Pot.Position.X, Is.EqualTo(6));
            Assert.That(state.Fire.Position.X, Is.EqualTo(6));
            Assert.That(state.Pot.Temperature, Is.EqualTo(180).Within(0.0001f));
            Assert.That(state.Order.Progress, Is.EqualTo(0.5f));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("SIM-03")]
        public void ExcludeUnfinishedOrdersWithoutDroppingPriorResults(bool pickUpAgain)
        {
            var game = Create(duration: 5, reaction: 1, required: 1);
            Tick(game, true, 0.5f);
            Tick(game, true);
            Tick(game);
            Tick(game, pickUpAgain);
            var end = Tick(game);
            Assert.That(end.State.Pot.HasOrder, Is.EqualTo(pickUpAgain));
            Assert.That(end.Result.Statistics, Is.SameAs(end.State.Statistics));
            Assert.That(end.Result.Statistics.SuccessCount, Is.EqualTo(1));
            Assert.That(end.Result.Statistics.FailureCount, Is.Zero);
            Assert.That(end.Result.Statistics.AverageQuality, Is.EqualTo(1f));
            Assert.That(end.Result.Statistics.Score, Is.EqualTo(100));
        }

        [Test, Category("SIM-04")]
        public void NextOrderKeepsMovementAndPowerButDropsThePlateAndReaction()
        {
            var game = Create(twoSteps: true, reaction: 1);
            string old = game.Current.Customer.CustomerId;
            Tick(game, true, 0.5f);
            Assert.That(Tick(game).State.Order.StepId, Is.EqualTo("finish"));
            var served = Tick(game, true, 0.25f);
            Assert.That(served.State.Customer.Quality, Is.EqualTo(1f));
            var next = Tick(game, true, 0.9f, 1, -1).State;
            Assert.That(next.Pot.Position.X, Is.EqualTo(6));
            Assert.That(next.Fire.Position.X, Is.EqualTo(4));
            Assert.That(next.Fire.Power, Is.EqualTo(0.9f));
            Assert.That(next.Customer.CustomerId, Is.Not.EqualTo(old));
            Assert.That(next.Customer.ReactionId, Is.Null);
            Assert.That(next.Customer.Quality, Is.Null);
            Assert.That(next.Order.StepId, Is.EqualTo("fry"));
            Assert.That(next.Order.Progress, Is.Zero);
            Assert.That(next.Pot.HasOrder, Is.False);
        }

        [TestCase(101, 100, false, 100, Category = "END-01")]
        [TestCase(101, 101, false, 100, Category = "END-01")]
        [TestCase(102, 100, false, 100, Category = "END-01")]
        [TestCase(101, 100, true, 0, Category = "END-03")]
        [TestCase(101, 101, true, 0, Category = "END-03")]
        [TestCase(102, 100, true, 0, Category = "END-03")]
        public void DeliveryOnEitherOrBothDeadlinesUsesCurrentHeatUnlessOilHits(
            int duration, int limit, bool oil, int points)
        {
            var game = Create(duration, limit, required: 100, fall: oil ? 1 : 0, oil: 1,
                warning: 99, fireRadius: 20);
            Tick(game, true, 0.5f);
            for (int i = 0; i < 99; i++) Tick(game);
            Assert.That(game.Current.Order.Progress, Is.EqualTo(0.99f));
            var done = Tick(game, true);
            Assert.That(done.Events.OfType<DeliverySucceeded>().Count(), Is.EqualTo(oil ? 0 : 1));
            Assert.That(done.State.Statistics.Score, Is.EqualTo(points));
            Assert.That(done.State.Statistics.SuccessCount, Is.EqualTo(oil ? 0 : 1));
            Assert.That(done.State.Statistics.FailureCount, Is.EqualTo(oil ? 1 : 0));
            Assert.That(done.Result == null, Is.EqualTo(duration == 102));
            var end = duration == 102 ? Tick(game) : done;
            Assert.That(end.State.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(end.Result.Statistics, Is.SameAs(end.State.Statistics));
            Assert.That(end.Result.Statistics.Score, Is.EqualTo(points));
        }

        [Test, Category("END-02")]
        public void TimeoutOnFinalTickIsCountedOnce()
        {
            var game = Create(101, 100, 100);
            Tick(game, true, 0.5f);
            for (int i = 0; i < 99; i++) Tick(game);
            var end = Tick(game);
            Assert.That(end.Result.Statistics, Is.SameAs(end.State.Statistics));
            Assert.That(end.Result.Statistics.Score, Is.Zero);
            Assert.That(end.Result.Statistics.FailureCount, Is.EqualTo(1));
            Assert.That(end.Result.Statistics.AverageQuality, Is.EqualTo(0f));
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("END-04")]
        public void BurnOrOvercookingAtTheLimitBeatsValidDelivery(bool burn)
        {
            var game = Create(101, 100, burn ? 100 : 80, burnLimit: 1, overcook: 1.25f);
            Tick(game, true, 0.5f);
            for (int i = 0; i < 99; i++) Tick(game);
            Assert.That(game.Current.Order.Progress, Is.EqualTo(burn ? 0.99f : 1.2375f));
            var end = Tick(game, true, burn ? 1f : 0.5f);
            Assert.That(end.Events.OfType<DeliverySucceeded>(), Is.Empty);
            Assert.That(end.Result.Statistics, Is.SameAs(end.State.Statistics));
            Assert.That(end.Result.Statistics.FailureCount, Is.EqualTo(1));
            Assert.That(end.Result.Statistics.SuccessCount, Is.Zero);
            Assert.That(end.Result.Statistics.Score, Is.Zero);
        }

        [Test, Category("END-05")]
        public void FinalTickMixingReducesOnlyThisDelivery()
        {
            // Seed 0: 最初の虫抽選は0.9708、二度目は0.3273。2→101Tickで間隔99。
            var game = Create(101, 100, 100, bug: 0.5f, bugInterval: 99, potRadius: 20);
            Tick(game, true, 0.5f);
            for (int i = 0; i < 99; i++) Tick(game);
            Assert.That(game.Current.Order.Bugs, Is.Zero);
            var done = Tick(game, true);
            Assert.That(done.Result.Statistics, Is.SameAs(done.State.Statistics));
            Assert.That(done.Result.Statistics.SuccessCount, Is.EqualTo(1));
            Assert.That(done.Result.Statistics.AverageQuality, Is.EqualTo(0.75f));
            Assert.That(((DeliverySucceeded)done.Events.Single()).Score, Is.EqualTo(75));
        }

        [Test, Category("C07-01")]
        public void BothIceEffectsAffectTheImpactTick()
        {
            var game = Create(min: 68, max: 72, fall: 1, fireRadius: 20, potRadius: 20);
            Tick(game, true, 0.8f);
            var warned = Tick(game).State;
            Assert.That(warned.Order.Progress, Is.Zero);
            Assert.That(warned.Hazards.Single().RemainingTicks, Is.EqualTo(1));
            var hit = Tick(game).State;
            Assert.That(hit.Fire.Power, Is.EqualTo(0.8f));
            Assert.That(hit.Fire.EffectivePower, Is.EqualTo(0.4f));
            Assert.That(hit.Pot.Temperature, Is.EqualTo(70).Within(0.0001f));
            Assert.That(hit.Order.Progress, Is.EqualTo(0.5f));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("C07-02")]
        public void ClearEffectsAndOldScheduledDropsWhenThePlateEnds(bool timeout)
        {
            var game = Create(limit: 3, reaction: 4, fall: 1, fallInterval: 1, fireRadius: 20, potRadius: 20);
            Tick(game, true, 0.8f);
            Tick(game);
            var impact = Tick(game).State;
            Assert.That(impact.Fire.EffectivePower, Is.EqualTo(0.4f));
            Assert.That(impact.Pot.Temperature, Is.EqualTo(70).Within(0.0001f));
            Assert.That(impact.Hazards, Has.Count.EqualTo(1));
            var done = Tick(game, !timeout).State;
            Assert.That(done.Statistics.FailureCount, Is.EqualTo(timeout ? 1 : 0));
            Assert.That(done.Statistics.SuccessCount, Is.EqualTo(timeout ? 0 : 1));
            for (int i = 0; i < 5; i++)
            {
                Assert.That(game.Current.Hazards, Is.Empty);
                Assert.That(game.Current.Fire.Power, Is.EqualTo(0.8f));
                Assert.That(game.Current.Fire.EffectivePower, Is.EqualTo(0.8f));
                Assert.That(game.Current.Pot.Temperature, Is.EqualTo(180).Within(0.0001f));
                Tick(game);
            }
            var pickup = Tick(game, true).State;
            Assert.That(pickup.Pot.HasOrder, Is.True);
            Assert.That(pickup.Hazards, Is.Empty);
            Assert.That(pickup.Fire.EffectivePower, Is.EqualTo(0.8f));
            Assert.That(pickup.Pot.Temperature, Is.EqualTo(180).Within(0.0001f));
        }

        [Test, Category("C07-03")]
        public void WarningsStartAfterPickupAndContinueWhileCompletedDishIsHeld()
        {
            var game = Create(required: 1, min: 110, max: 130, fall: 1, fallInterval: 1, warning: 5);
            Assert.That(Tick(game).State.Hazards, Is.Empty);
            Assert.That(Tick(game, true, 0.5f).State.Hazards, Is.Empty);
            Assert.That(game.Apply(ControlRequest.Pause).State.Hazards, Is.Empty);
            Assert.That(game.Apply(ControlRequest.Resume).State.Hazards, Is.Empty);
            var cooked = Tick(game).State;
            Assert.That(cooked.Order.Progress, Is.EqualTo(1));
            Assert.That(cooked.Hazards, Has.Count.EqualTo(1));
            Assert.That(Tick(game, power: 0).State.Hazards, Has.Count.EqualTo(2));
            Assert.That(Tick(game, true).State.Hazards, Is.Empty);
            Assert.That(Tick(game).State.Hazards, Is.Empty);
        }

        [TestCase(0.75f, true)]
        [TestCase(0.74999994f, false)]
        [Category("C07-04")]
        public void BurnAtTheExactStageBoundaryOrMixOnce(float power, bool burned)
        {
            var game = Create(bug: 1, bugRadius: 20);
            Tick(game, true, power);
            var first = Tick(game);
            Assert.That(first.State.Order.Bugs, Is.EqualTo(burned ? 0 : 1));
            Assert.That(first.State.Hazards, Is.Empty);
            Assert.That(first.Events, Has.Count.EqualTo(burned ? 1 : 0));
            if (burned)
            {
                var e = (BugBurned)first.Events.Single();
                Assert.That(e.BugId, Is.EqualTo(1));
                Assert.That(e.Tick, Is.EqualTo(2));
                Assert.That(e.Position.X, Is.EqualTo(3.27326f).Within(0.00001f));
                Assert.That(e.Position.Y, Is.EqualTo(1.738676f).Within(0.00001f));
            }
            var second = Tick(game);
            Assert.That(second.Events, Is.Empty);
            Assert.That(second.State.Order.Bugs, Is.EqualTo(first.State.Order.Bugs));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("C07-04")]
        public void IceChangesBurnDecisionBeforeResolvingSimultaneousBugContact(bool hitsFire)
        {
            // 抽選4は不成立、落下予告後の抽選9で虫が出現。大きい虫は必ず両方に触れる。
            var game = Create(bug: 0.5f, bugInterval: 1, fall: 1, potRadius: 20,
                fireRadius: hitsFire ? 20 : 0.1f, bugRadius: 20);
            Tick(game, true, 0.8f);
            Assert.That(Tick(game).State.Hazards.Single().Kind, Is.EqualTo("ice"));
            var hit = Tick(game);
            Assert.That(hit.State.Fire.EffectivePower, Is.EqualTo(hitsFire ? 0.4f : 0.8f));
            Assert.That(hit.State.Order.Bugs, Is.EqualTo(hitsFire ? 1 : 0));
            Assert.That(hit.Events.OfType<BugBurned>().Count(), Is.EqualTo(hitsFire ? 0 : 1));
            Assert.That(hit.State.Hazards, Is.Empty);
            var next = Tick(game);
            Assert.That(next.Events, Is.Empty);
            Assert.That(next.State.Order.Bugs, Is.EqualTo(hit.State.Order.Bugs));
        }

        [Test, Category("C07-06")]
        public void RejectScoreOverflowBeforeTheFirstTick()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                Create(duration: 216000, required: 1, reaction: 0, baseScore: 100000));
            Assert.DoesNotThrow(() => Create(duration: 10800, required: 1, reaction: 0, baseScore: 100000));
        }

        [Test, Category("C07-06")]
        public void AShortDeadlineCanLimitTheMaximumAttainableScore()
        {
            // 期限が1Tickなら9Tick必要な皿の得点は高々11,111点。全て即納でもintの範囲内。
            var game = Create(duration: 216000, limit: 1, required: 9, reaction: 0, baseScore: 100000);
            Tick(game, true, 0.5f);
            Assert.That(Tick(game, true).State.Statistics.Score, Is.EqualTo(11111));
        }

        [Test, Category("C07-06")]
        public void FullLengthServiceFinishesExactlyOnce()
        {
            var game = Create(180 * GameRules.TicksPerSecond);
            for (int i = 0; i < 10799; i++)
                if (Tick(game).Result != null) Assert.Fail($"early finish at {i + 1}");
            Assert.That(game.Current.Status, Is.EqualTo(GameStatus.Running));
            Assert.That(game.Current.RemainingTicks, Is.EqualTo(1));
            var final = Tick(game);
            Assert.That(final.Result.Statistics, Is.SameAs(game.Current.Statistics));
            Assert.That(final.State.RemainingTicks, Is.Zero);
            Assert.That(final.State.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(game.Apply(ControlRequest.Resume).Result, Is.Null);
            Assert.That(Tick(game, true).Result, Is.Null);
            Assert.That(game.Current, Is.SameAs(final.State));
        }

        [Test, Category("C07-07")]
        public void PastEventsAndWarningsAreIndependentOfTheLivePlate()
        {
            var game = Create(fall: 1, warning: 4, bug: 1, bugRadius: 20, reaction: 1);
            Tick(game, true, 0.75f);
            var snapshot = Tick(game);
            var warning = snapshot.State.Hazards.Single();
            var burned = (BugBurned)snapshot.Events.Single();
            var point = burned.Position;
            Tick(game, true);
            Tick(game, potX: 1);
            Assert.That(game.Current.Hazards, Is.Empty);
            Assert.That(snapshot.State.Hazards.Single(), Is.EqualTo(warning));
            Assert.That(snapshot.State.Hazards.Single().RemainingTicks, Is.EqualTo(4));
            Assert.That(snapshot.State.Pot.Position.X, Is.EqualTo(5));
            Assert.That(((BugBurned)snapshot.Events.Single()).Position, Is.EqualTo(point));
            Assert.That(snapshot.Events.Single().Tick, Is.EqualTo(2));
            Assert.That(Tick(game).State, Is.SameAs(game.Current));
        }

        [Test, Category("C07-07")]
        public void APreviousTickKeepsBothEventsInTheirOriginalOrder()
        {
            var game = Create(required: 1, bug: 1, bugRadius: 20, reaction: 1);
            Tick(game, true, 0.75f);
            var served = Tick(game, true);
            Tick(game);
            Tick(game, true);
            Tick(game, true);
            Assert.That(served.Events, Has.Count.EqualTo(2));
            Assert.That(served.Events[0], Is.TypeOf<BugBurned>());
            Assert.That(((BugBurned)served.Events[0]).BugId, Is.EqualTo(1));
            Assert.That(served.Events[1], Is.TypeOf<DeliverySucceeded>());
            Assert.That(((DeliverySucceeded)served.Events[1]).Score, Is.EqualTo(100));
            Assert.That(served.Events.Select(e => e.Tick), Is.EqualTo(new long[] { 2, 2 }));
        }

        [Test, Category("C07-08")]
        public void HazardDrawsUseTheSequenceAfterAllThreeOrderDraws()
        {
            // Seed 0の先頭値は0.8833。4番目=0.97088なので虫なし、5番目=0.10634で落下。
            // 6番目=0.32732で氷、7・8番目を10×10の盤面に写す。
            var game = Create(bug: 0.9f, fall: 0.15f, oil: 0.25f, warning: 4);
            Tick(game, true);
            var warning = Tick(game).State.Hazards.Single();
            Assert.That(warning.Kind, Is.EqualTo("ice"));
            Assert.That(warning.Position.X, Is.EqualTo(1.738676f).Within(0.00001f));
            Assert.That(warning.Position.Z, Is.EqualTo(7.71547f).Within(0.00001f));
        }

        [Test, Category("C07-09")]
        public void ReachingTheOtherPortWithoutAnotherPressDoesNotDeliver()
        {
            var game = Create(separatePorts: true, required: 5);
            Tick(game, true, 0.5f);
            for (int i = 0; i < 5; ++i) Tick(game, potX: 1);
            Assert.That(game.Current.Pot.Position.X, Is.EqualTo(10));
            Assert.That(game.Current.Pot.HasOrder, Is.True);
            Assert.That(game.Current.Statistics.SuccessCount, Is.Zero);
            Assert.That(Tick(game, true).State.Statistics.SuccessCount, Is.EqualTo(1));
        }

        [Test, Category("C07-09")]
        public void CannotReuseThePickupPress()
        {
            var game = Create(limit: 5);
            Tick(game, true, 0.5f);
            var state = Tick(game).State;
            Assert.That(state.Pot.HasOrder, Is.True);
            Assert.That(state.Order.RemainingTicks, Is.EqualTo(4));
            Assert.That(state.Statistics.SuccessCount + state.Statistics.FailureCount, Is.Zero);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        [Category("SIM-03"), Category("C07-10")]
        public void NoCompletedDishesDifferFromZeroProgressDelivery(bool pickup, bool serve)
        {
            var game = Create(duration: 2, min: 100);
            Tick(game, pickup, 0);
            var final = Tick(game, serve);
            Assert.That(final.State.Statistics.Score, Is.Zero);
            Assert.That(final.Result.Statistics, Is.SameAs(final.State.Statistics));
            Assert.That(final.Result.Statistics.FailureCount, Is.EqualTo(serve ? 1 : 0));
            Assert.That(final.Result.Statistics.AverageQuality, Is.EqualTo(serve ? 0f : (float?)null));
        }

        [Test, Category("END-05")]
        public void MixedButScoringDishRetainsAngryReactionUntilTheNextCustomer()
        {
            var game = Create(required: 1, bug: 1, bugRadius: 20);
            Tick(game, true, 0.5f);
            var done = Tick(game, true).State;
            Assert.That(done.Statistics.Score, Is.EqualTo(75));
            Assert.That(done.Order.Bugs, Is.EqualTo(1));
            Assert.That(done.Customer.ReactionId, Is.EqualTo("angry"));
            Assert.That(Tick(game).State.Order.Bugs, Is.EqualTo(1));
            var next = Tick(game).State;
            Assert.That(next.Order.Bugs, Is.Zero);
            Assert.That(next.Customer.ReactionId, Is.Null);
        }

        [TestCase(0)]
        [TestCase(1)]
        [Category("SIM-04")]
        public void DoNotPublishTheOldDishAsANewArrivalWhenServiceEnds(int reaction)
        {
            var game = Create(2 + reaction, required: 1, reaction: reaction);
            Tick(game, true, 0.5f);
            var last = Tick(game, true);
            if (reaction != 0) last = Tick(game);
            Assert.That(last.State.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(last.State.Order.Arrived, Is.False);
            Assert.That(last.State.Order.DishId, Is.Null);
        }
    }
}
