using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Hackathon26Win07.Game.Core.Random;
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
            bool separatePorts = false, bool twoDishes = false, StepRule[] recipe = null,
            decimal overcookGrace = 1m, CookingToleranceRule tolerance = default, bool iceFullDepth = false,
            bool oilFullDepth = false, int bugWarning = 0, HitShape ice = null)
        {
            var weights = new List<DishWeight> { new DishWeight("rice", 1, 1) };
            if (twoDishes) weights.Add(new DishWeight("curry", 1, 1));
            var difficulty = new DifficultyRule(weights,
                0.75f, 0.25f, 2, 0.3f, bug, bug, fall, fall, oil, 1,
                fallInterval, warning, arrival, new IceRule(0.5f, 5, 30, 5));
            var steps = recipe ?? (twoSteps
                ? new[] { new StepRule("fry", 1, min, max), new StepRule("finish", 1, 50, 80) }
                : new[] { new StepRule("fry", required, min, max) });
            var dishes = weights.Select(w => new DishRule(w.Id, baseScore, limit, steps)).ToArray();
            var stages = new[] { new FlameStageRule(0, false), new FlameStageRule(0.25f, false),
                new FlameStageRule(0.5f, false), new FlameStageRule(0.75f, true) };
            var rules = new GameRules(duration, "normal", 10, 10, 1, 1, 20, 220, 5, dishes,
                stages, burnLimit, 1, overcook, 0.25m, reaction, new BugRule(bugInterval, 25, 1, warningTicks: bugWarning), difficulty, overcookGrace,
                tolerance, iceFullDepth: iceFullDepth, oilFullDepth: oilFullDepth);
            var shapes = new HitShapeSet(HitShape.Circle(potRadius), HitShape.Circle(fireRadius),
                HitShape.Circle(bugRadius), ice ?? HitShape.Circle(0.1f), HitShape.Circle(0.1f), HitShape.Circle(separatePorts ? 0.25f : 6));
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

        [TestCase(0f, 0)]
        [TestCase(0.25f, 1)]
        [TestCase(0.5f, 2)]
        [TestCase(0.75f, 3)]
        [Category("W42-B-01")]
        public void FireStageAndBurnedBugsUseTheSameInclusiveBoundary(float threshold, int stage)
        {
            float before = System.MathF.BitDecrement(threshold);
            if (stage == 0)
                Assert.Throws<System.ArgumentOutOfRangeException>(() => new FireInput(default, before, 0));
            else
                Check(before, stage - 1);
            Check(threshold, stage);

            static void Check(float power, int expected)
            {
                // 虫は Tick 1 に抽選し、受取の次の Tick 2 に出現する。
                var game = Create(bug: 1, bugRadius: 20, bugWarning: 1);
                Tick(game, true, power);
                var result = Tick(game);
                Assert.That(result.State.Fire.FlameStage, Is.EqualTo(expected));
                Assert.That(result.Events.OfType<BugBurned>().Any(), Is.EqualTo(expected == 3));
                Assert.That(result.Events.OfType<BugMixedIn>().Any(), Is.EqualTo(expected != 3));
            }
        }

        [TestCase(true, 0f, 0)]
        [TestCase(true, 1f, 2)]
        [TestCase(false, 1f, 3)]
        [Category("W42-B-01")]
        public void OnlyFireIceChangesTheFlameAndChilledFlag(bool fire, float power, int stage)
        {
            var game = Create(required: 20, limit: 20, fall: 1, fireRadius: fire ? 20 : 0.25f,
                potRadius: fire ? 0.25f : 20);
            Tick(game, true, power);
            Tick(game);
            var impact = Tick(game);
            var ice = impact.Events.OfType<IceHit>().Single();
            Assert.That((ice.HitFire, ice.HitPot), Is.EqualTo((fire, !fire)));
            Assert.That(impact.State.Fire.Chilled, Is.EqualTo(fire));
            Assert.That(impact.State.Fire.FlameStage, Is.EqualTo(stage));
            for (int i = 1; i < 5; i++)
                Assert.That(Tick(game).State.Fire.Chilled, Is.EqualTo(fire));
            Assert.That(Tick(game).State.Fire.Chilled, Is.False);
        }

        [Test, Category("W42-B-02")]
        public void PublishesElapsedTimePerStepWithoutClippingTheLastStepOrMutatingOldOrders()
        {
            var game = Create(duration: 720, limit: 700, reaction: 0, recipe: new[]
            {
                new StepRule("fry", 3 * GameRules.TicksPerSecond, 110, 130, HeatLevel.Mid),
                new StepRule("finish", 7 * GameRules.TicksPerSecond, 160, 180, HeatLevel.High)
            });
            Assert.That(game.Current.Order.Heating, Is.False);
            var pickup = Tick(game, true, 0.5f).State.Order;
            Assert.That(pickup.Heating, Is.False);
            for (int i = 0; i < 180; i++) Tick(game);
            var boundary = game.Current.Order;
            Assert.That(boundary.Heating, Is.True);
            Assert.That(boundary.Progress, Is.EqualTo(0.3f));
            Assert.That((boundary.StepIndex, boundary.StepId, boundary.MinTemperature), Is.EqualTo((1, "finish", 160f)));
            Assert.That((boundary.Steps[0].StepId, boundary.Steps[1].StepId), Is.EqualTo(("fry", "finish")));
            Assert.That(boundary.Steps.Select(s => s.Heat), Is.EqualTo(new[] { HeatLevel.Mid, HeatLevel.High }));
            Assert.That((boundary.Steps[0].Progress, boundary.Steps[1].Progress), Is.EqualTo((1f, 0f)));
            Assert.That(Tick(game).State.Order.Heating, Is.False, "次の工程の適温を下回る");
            for (int i = 0; i < 421; i++) Tick(game, power: 0.75f);
            var extra = game.Current.Order;
            Assert.That(extra.Heating, Is.True);
            Assert.That(extra.Progress, Is.EqualTo(601f / 600));
            Assert.That(extra.Steps.Select(s => s.Progress), Is.EqualTo(new[] { 1f, 421f / 420 }));
            var next = Tick(game, true).State;
            Assert.That(next.Pot.HasOrder, Is.False);
            Assert.That(next.Order.Heating, Is.False);
            Assert.That(next.Order.StepIndex, Is.Zero);
            Assert.That(next.Order.Progress, Is.Zero);
            Assert.That(next.Order.Steps.Select(s => s.Progress), Is.All.Zero);
            Assert.That((boundary.Steps[0].Progress, boundary.Steps[1].Progress), Is.EqualTo((1f, 0f)));
            Assert.That(pickup.Steps.Select(s => s.Progress), Is.All.Zero);
        }

        [Test, Category("W42-B-02")]
        public void BurnsRecoverAndResetOnFailureEvenWhenTheNextRecipeIsTheSame()
        {
            var game = Create(burnLimit: 2, reaction: 0);
            Tick(game, true, 1);
            var hot = Tick(game).State.Order;
            Assert.That(hot.Heating, Is.False);
            Assert.That(hot.BurnRatio, Is.EqualTo(0.5f));
            Assert.That(Tick(game, power: 0.5f).State.Order.BurnRatio, Is.Zero);
            Tick(game, power: 1);
            var next = Tick(game).State;
            Assert.That(next.Statistics.FailureCount, Is.EqualTo(1));
            Assert.That(next.Order.BurnRatio, Is.Zero);
            Assert.That(next.Order.BurnPoints, Is.Zero);
            Assert.That(next.Order.Heating, Is.False);
            Assert.That(next.Order.Steps.Single().Progress, Is.Zero);
            Assert.That(hot.BurnPoints, Is.EqualTo(1m));
        }

        private static void AssertEvents(TransitionResult result, params System.Type[] types)
        {
            Assert.That(result.Events.Select(e => e.GetType()), Is.EqualTo(types));
            Assert.That(result.Events.Select(e => e.Tick), Is.All.EqualTo(result.State.Statistics.PlayedTicks));
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("SIM-01")]
        public void ArrivalAndPickupAreReportedOnceEvenWhenSimultaneous(bool immediate)
        {
            var game = Create(arrival: 2, required: 1, overcook: 3);
            Assert.That(Tick(game, true).Events, Is.Empty);
            var arrival = Tick(game, immediate);
            var arrived = arrival.Events.OfType<OrderArrived>().Single();
            Assert.That((arrived.DishId, arrived.PickupPortIndex), Is.EqualTo(("rice", 0)));
            if (immediate)
                AssertEvents(arrival, typeof(OrderArrived), typeof(DishPickedUp));
            else
            {
                AssertEvents(arrival, typeof(OrderArrived));
                Assert.That(Tick(game).Events, Is.Empty);
            }
            var pickup = immediate ? arrival : Tick(game, true);
            if (!immediate) AssertEvents(pickup, typeof(DishPickedUp));
            var taken = pickup.Events.OfType<DishPickedUp>().Single();
            Assert.That((taken.DishId, taken.PickupPortIndex), Is.EqualTo(("rice", 0)));
            AssertEvents(Tick(game), typeof(DishCompleted));
            Assert.That(Tick(game).Events, Is.Empty);
        }

        [TestCase(3, null)]
        [TestCase(4, "rice")]
        [Category("END-03")]
        public void OilHitPrecedesFailureAndKeepsTheDishAfterImmediateRemoval(int duration, string nextDish)
        {
            var game = Create(duration: duration, required: 5, fall: 1, oil: 1, fireRadius: 20,
                reaction: 0, twoDishes: true);
            Assert.That(game.Current.Order.DishId, Is.EqualTo("curry"));
            Tick(game, true);
            var warning = Tick(game);
            AssertEvents(warning, typeof(FallingWarned));
            var warned = warning.Events.OfType<FallingWarned>().Single();
            Assert.That((warned.HazardId, warned.Kind), Is.EqualTo((1, "oil")));
            Assert.That(warned.Position, Is.EqualTo(warning.State.Hazards.Single().Position));
            var end = Tick(game, true, potX: 1);
            AssertEvents(end, typeof(OilHitFire), typeof(DishFailed));
            var hit = end.Events.OfType<OilHitFire>().Single();
            Assert.That(hit.HazardId, Is.EqualTo(warned.HazardId));
            Assert.That(hit.Position, Is.EqualTo(warned.Position));
            Assert.That(end.State.Order.DishId, Is.EqualTo(nextDish));
            var failed = end.Events.OfType<DishFailed>().Single();
            Assert.That(failed.Reason, Is.EqualTo(DishFailureReason.Oil));
            Assert.That(failed.DishId, Is.EqualTo("curry"));
            Assert.That(failed.PotPosition, Is.EqualTo(new Vec2(6, 5)));
        }

        [TestCase(0)]
        [TestCase(1)]
        [Category("C07-01")]
        public void MissedDropsDoNotReportHits(int oil)
        {
            var game = Create(required: 5, fall: 1, oil: oil);
            Tick(game, true);
            AssertEvents(Tick(game), typeof(FallingWarned));
            Assert.That(Tick(game).Events, Is.Empty);
        }

        [Test, Category("C07-01")]
        public void IceStrikingBothTargetsKeepsItsOwnWarningIdAndPosition()
        {
            var game = Create(required: 5, fall: 1, fallInterval: 1, fireRadius: 20, potRadius: 20);
            Tick(game, true);
            var warning = Tick(game).Events.OfType<FallingWarned>().Single();
            Assert.That(warning.Kind, Is.EqualTo("ice"));
            var impact = Tick(game);
            // 着地する Tick の抽選は着地より先なので、同じ種類は落とさない。次の Tick から落とせる。
            AssertEvents(impact, typeof(IceHit));
            var ice = impact.Events.OfType<IceHit>().Single();
            Assert.That(ice.HazardId, Is.EqualTo(1));
            Assert.That(ice.Position, Is.EqualTo(warning.Position));
            Assert.That(ice.HitFire && ice.HitPot, Is.True);
            Assert.That(Tick(game).Events.OfType<FallingWarned>().Single().HazardId, Is.EqualTo(2), "落とさない回は ID を進めない");
        }

        [Test, Category("C07-04")]
        public void TwoBugsMixInProcessingOrderAtTheirOwnPositions()
        {
            // Tick 2 に出現した1匹目は鍋に触れず、Tick 3 に鍋へ進んで触れる。2匹目は Tick 3 に鍋に触れる位置へ出る。
            // その並びになる Seed を選ぶ。3匹目は Tick 3 ではまだ予告中。
            const int seed = 77;
            var random = new RandomState(seed);
            double Draw()
            {
                var (sample, next) = random.Draw();
                random = next;
                return sample;
            }
            (double X, double Z) Point() => (Draw() * 10, Draw() * 10);
            for (int i = 0; i < 3; i++) Draw(); // 最初の注文
            Draw(); // Tick 1：虫の当たり
            var first = Point();
            Draw(); // Tick 2：虫の当たりと落下のはずれ
            Draw();
            var second = Point();
            // 追尾の割合が1なので、1匹目は Tick 3 に鍋（5, 5）へ1ユニット進む。
            double dx = 5 - first.X, dz = 5 - first.Z, distance = System.Math.Sqrt(dx * dx + dz * dz);

            var game = Create(required: 9, bug: 1, bugInterval: 1, potRadius: 2, seed: seed, bugWarning: 1);
            Tick(game, true, 0.5f);
            Assert.That(Tick(game).Events, Is.Empty);
            var result = Tick(game);
            AssertEvents(result, typeof(BugMixedIn), typeof(BugMixedIn));
            var bugs = result.Events.OfType<BugMixedIn>().ToArray();
            Assert.That((bugs[0].BugId, bugs[1].BugId), Is.EqualTo((1, 2)));
            Assert.That(bugs[0].Position.X, Is.EqualTo(first.X + dx / distance).Within(0.00001));
            Assert.That(bugs[0].Position.Z, Is.EqualTo(first.Z + dz / distance).Within(0.00001));
            Assert.That(bugs[1].Position.X, Is.EqualTo(second.X).Within(0.00001));
            Assert.That(bugs[1].Position.Z, Is.EqualTo(second.Z).Within(0.00001));
        }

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
            Assert.That(served.Events.OfType<DeliverySucceeded>(), Has.Exactly(1).Items);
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
            var advanced = Tick(game);
            Assert.That(advanced.State.Order.StepId, Is.EqualTo("finish"));
            var step = advanced.Events.OfType<StepAdvanced>().Single();
            Assert.That((step.Tick, step.DishId, step.StepIndex), Is.EqualTo((2L, "rice", 1)));
            var served = Tick(game, true, 0.25f);
            Assert.That(served.State.Customer.Quality, Is.EqualTo(1f));
            AssertEvents(served, typeof(DishCompleted), typeof(DeliverySucceeded));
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
            if (oil)
                AssertEvents(done, typeof(OilHitFire), typeof(DishCompleted), typeof(DishFailed));
            else
                AssertEvents(done, typeof(DishCompleted), typeof(DeliverySucceeded));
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
            AssertEvents(end, typeof(DishCompleted), typeof(DishFailed));
            Assert.That(end.Events.OfType<DishFailed>().Single().Reason, Is.EqualTo(DishFailureReason.TimeUp));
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
            Assert.That(end.Events.OfType<DishFailed>().Single().Reason,
                Is.EqualTo(burn ? DishFailureReason.Burn : DishFailureReason.Overcook));
            Assert.That(end.Result.Statistics, Is.SameAs(end.State.Statistics));
            Assert.That(end.Result.Statistics.FailureCount, Is.EqualTo(1));
            Assert.That(end.Result.Statistics.SuccessCount, Is.Zero);
            Assert.That(end.Result.Statistics.Score, Is.Zero);
        }

        // 必要80Tick・猶予1.1（88Tick）。納品Tickの加熱量が88なら満点、89なら1Tick分だけ下がる。
        [TestCase(1.1, 87, 100, 1f)]
        [TestCase(1.1, 88, 99, 0.9875f)]
        [TestCase(1, 87, 90, 0.9f)]
        [Category("C03-08")]
        public void DeliveryQualityUsesTheRulesGrace(decimal grace, int waitTicks, int score, float quality)
        {
            var game = Create(101, 100, 80, overcook: 2f, overcookGrace: grace);
            Tick(game, true, 0.5f);
            for (int i = 0; i < waitTicks; i++) Tick(game);
            var end = Tick(game, true, 0.5f);
            var delivery = end.Events.OfType<DeliverySucceeded>().Single();
            Assert.That(delivery.Score, Is.EqualTo(score));
            Assert.That(delivery.Quality, Is.EqualTo(quality));
        }

        // 品質が下がり始める Tick と、公開する進捗（OrderState.Progress）が猶予の境目を超える Tick は同じ。
        // 同じ操作で、納品する版と納品しない版（そのTickの公開状態を見る版）を進めて、そろっていることを確かめる。
        // 180Tick は炒飯（×1.15 = 207）、90Tick は ×1.15 が整数にならない（103.5）場合。
        [TestCase(180)]
        [TestCase(90)]
        [Category("C03-08")]
        public void QualityDropsOnTheSameTickWhereTheDisplayedProgressExceedsTheGrace(int required)
        {
            const decimal grace = 1.15m;
            int boundary = (int)(required * grace);
            bool sawWithin = false, sawOver = false;
            for (int wait = boundary - 3; wait <= boundary + 3; wait++)
            {
                var delivering = Create(2000, 2000, required, overcook: 2f, overcookGrace: grace);
                var watching = Create(2000, 2000, required, overcook: 2f, overcookGrace: grace);
                Tick(delivering, true, 0.5f);
                Tick(watching, true, 0.5f);
                for (int i = 0; i < wait; i++)
                {
                    Tick(delivering);
                    Tick(watching);
                }
                var end = Tick(delivering, true, 0.5f);
                var progress = Tick(watching).State.Order.Progress;
                var delivery = end.Events.OfType<DeliverySucceeded>().Single();

                bool displayedAsOverheated = progress > (float)grace;
                Assert.That(delivery.Quality < 1f, Is.EqualTo(displayedAsOverheated), $"{wait} Tick 待った納品");
                sawWithin |= !displayedAsOverheated;
                sawOver |= displayedAsOverheated;
            }
            Assert.That((sawWithin, sawOver), Is.EqualTo((true, true)));
        }

        // 小数の猶予（114.99998%）。キムチ炒飯（必要240Tick・基礎点180）を、表示が加熱しすぎになる最初の Tick（276）と
        // その2Tick後（278）に納品する。表示が出ている間の納品は品質が1未満で、得点は元の値で計算した点になる。
        [TestCase(275, false, 180)]
        [TestCase(276, true, 180)]
        [TestCase(278, true, 178)]
        [Category("C03-08")]
        public void AFractionalGraceKeepsTheDisplayAndTheScoreTogether(int heated, bool overheated, int score)
        {
            const decimal grace = 1.1499998m;
            var delivering = Create(2000, 2000, 240, overcook: 1.5f, baseScore: 180, overcookGrace: grace);
            var watching = Create(2000, 2000, 240, overcook: 1.5f, baseScore: 180, overcookGrace: grace);
            Tick(delivering, true, 0.5f);
            Tick(watching, true, 0.5f);
            for (int i = 1; i < heated; i++)
            {
                Tick(delivering);
                Tick(watching);
            }

            var delivery = Tick(delivering, true, 0.5f).Events.OfType<DeliverySucceeded>().Single();
            var progress = Tick(watching).State.Order.Progress;

            Assert.That(progress, Is.EqualTo(heated / 240f));
            Assert.That(progress > (float)grace, Is.EqualTo(overheated));
            Assert.That(delivery.Quality < 1f, Is.EqualTo(overheated));
            Assert.That(delivery.Score, Is.EqualTo(score));
        }

        // 火力0.5で120℃。適温125〜180℃の下で、低温の許容幅（115〜125℃）の中にある。
        // 50% の速さなので加熱済み Tick は2 Tick に1つ増えるが、調理中の印（Heating）は毎 Tick 出る。
        [Test, Category("C02-05")]
        public void LowToleranceKeepsHeatingAndCompletesAtTheLowSpeed()
        {
            var game = Create(duration: 100, limit: 100, required: 4, min: 125, max: 180,
                tolerance: new CookingToleranceRule(10f, 0.5m, 0f));
            var pickup = Tick(game, true, 0.5f);
            Assert.That(pickup.State.Order.Heating, Is.False);
            for (int k = 1; k <= 8; k++)
            {
                var tick = Tick(game);
                Assert.That(tick.State.Order.Heating, Is.True, $"{k} Tick 目");
                Assert.That(tick.State.Order.Progress, Is.EqualTo((k / 2) / 4f), $"{k} Tick 目");
                Assert.That(tick.Events.OfType<DishCompleted>().Count(), Is.EqualTo(k == 8 ? 1 : 0), $"{k} Tick 目");
            }
            var end = Tick(game, true, 0.5f);
            var delivery = end.Events.OfType<DeliverySucceeded>().Single();
            Assert.That(delivery.Score, Is.EqualTo(100));
            Assert.That(delivery.Quality, Is.EqualTo(1f));
        }

        // 120℃が適温（上限115℃）の上で、高温の許容幅（115〜125℃）の中。通常の速さで進むので、
        // 納品の品質は適温の中と同じ猶予の境目で決まる（C03-08 と同じ期待値）。焦げポイントはたまる。
        [TestCase(1.1, 87, 100, 1f)]
        [TestCase(1.1, 88, 99, 0.9875f)]
        [TestCase(1, 87, 90, 0.9f)]
        [Category("C02-06")]
        public void HighToleranceDeliveryUsesTheSameGraceAsTheNormalRange(decimal grace, int waitTicks, int score,
            float quality)
        {
            var game = Create(101, 100, 80, max: 115, burnLimit: 1000, overcook: 2f, overcookGrace: grace,
                tolerance: new CookingToleranceRule(0f, 0m, 10f));
            Tick(game, true, 0.5f);
            TransitionResult last = null;
            for (int i = 0; i < waitTicks; i++) last = Tick(game);
            Assert.That(last.State.Order.BurnRatio, Is.GreaterThan(0f));
            var end = Tick(game, true, 0.5f);
            var delivery = end.Events.OfType<DeliverySucceeded>().Single();
            Assert.That(delivery.Score, Is.EqualTo(score));
            Assert.That(delivery.Quality, Is.EqualTo(quality));
        }

        // 高温の許容幅の中でも焦げポイントはたまり、上限で焦げの失敗になる。
        [Test, Category("C02-06")]
        public void HighToleranceStillBurnsTheDish()
        {
            var game = Create(duration: 100, limit: 100, required: 80, max: 115, burnLimit: 5,
                tolerance: new CookingToleranceRule(0f, 0m, 10f));
            Tick(game, true, 0.5f);
            for (int k = 1; k <= 4; k++)
            {
                var tick = Tick(game);
                Assert.That(tick.Events.OfType<DishFailed>(), Is.Empty, $"{k} Tick 目");
                if (k == 4)
                {
                    Assert.That(tick.State.Order.Progress, Is.EqualTo(4 / 80f));
                    Assert.That(tick.State.Order.Heating, Is.True);
                }
            }
            var burned = Tick(game);
            Assert.That(burned.Events.OfType<DishFailed>().Single().Reason, Is.EqualTo(DishFailureReason.Burn));
        }

        [Test, Category("END-05")]
        public void FinalTickMixingReducesOnlyThisDelivery()
        {
            // Seed 0: 最初の虫抽選は0.9708、二度目は0.3273。1→101Tickで間隔100。
            var game = Create(101, 100, 100, bug: 0.5f, bugInterval: 100, potRadius: 20);
            Tick(game, true, 0.5f);
            for (int i = 0; i < 99; i++) Tick(game);
            Assert.That(game.Current.Order.Bugs, Is.Zero);
            var done = Tick(game, true);
            Assert.That(done.Result.Statistics, Is.SameAs(done.State.Statistics));
            Assert.That(done.Result.Statistics.SuccessCount, Is.EqualTo(1));
            Assert.That(done.Result.Statistics.AverageQuality, Is.EqualTo(0.75f));
            AssertEvents(done, typeof(BugMixedIn), typeof(DishCompleted), typeof(DeliverySucceeded));
            Assert.That(done.Events.OfType<DeliverySucceeded>().Single().Score, Is.EqualTo(75));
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
            Assert.That(impact.Hazards, Is.Empty);
            // 皿が終わる Tick にも次の氷を予告する。着地する前に皿が終わるので、この予告も消える。
            var end = Tick(game, !timeout);
            Assert.That(end.Events.OfType<FallingWarned>().Count(), Is.EqualTo(1));
            var done = end.State;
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
            var game = Create(required: 1, min: 110, max: 130, fall: 1, fallInterval: 1, warning: 1);
            Assert.That(Tick(game).State.Hazards, Is.Empty);
            Assert.That(Tick(game, true, 0.5f).State.Hazards, Is.Empty);
            Assert.That(game.Apply(ControlRequest.Pause).State.Hazards, Is.Empty);
            Assert.That(game.Apply(ControlRequest.Resume).State.Hazards, Is.Empty);
            var cooked = Tick(game).State;
            Assert.That(cooked.Order.Progress, Is.EqualTo(1));
            Assert.That(cooked.Hazards, Has.Count.EqualTo(1));
            Assert.That(Tick(game, power: 0).State.Hazards, Is.Empty, "着地する Tick には落とさない");
            Assert.That(Tick(game, power: 0).State.Hazards.Single().Id, Is.EqualTo(2));
            Assert.That(Tick(game, true).State.Hazards, Is.Empty);
            Assert.That(Tick(game).State.Hazards, Is.Empty);
        }

        [TestCase(0.75f, true)]
        [TestCase(0.74999994f, false)]
        [Category("C07-04")]
        public void BurnAtTheExactStageBoundaryOrMixOnce(float power, bool burned)
        {
            // 虫は Tick 1 に抽選し、受取の次の Tick 2 に出現する。
            var game = Create(bug: 1, bugRadius: 20, bugWarning: 1);
            Tick(game, true, power);
            var first = Tick(game);
            Assert.That(first.State.Order.Bugs, Is.EqualTo(burned ? 0 : 1));
            Assert.That(first.State.Hazards, Is.Empty);
            AssertEvents(first, burned ? typeof(BugBurned) : typeof(BugMixedIn));
            if (burned)
            {
                var e = first.Events.OfType<BugBurned>().Single();
                Assert.That(e.BugId, Is.EqualTo(1));
                Assert.That(e.Tick, Is.EqualTo(2));
                // Seed 0 の5・6番目（0.1063467、0.3273258）を10×10の盤面に写す。4番目は虫の当たり。
                Assert.That(e.Position.X, Is.EqualTo(1.063467f).Within(0.00001f));
                Assert.That(e.Position.Y, Is.EqualTo(3.273258f).Within(0.00001f));
            }
            var second = Tick(game);
            AssertEvents(second, typeof(DishCompleted));
            Assert.That(second.State.Order.Bugs, Is.EqualTo(first.State.Order.Bugs));
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("C07-04")]
        public void IceChangesBurnDecisionBeforeResolvingSimultaneousBugContact(bool hitsFire)
        {
            // 抽選4（Tick 1）は不成立、落下予告後の抽選9（Tick 3）で虫が出現。大きい虫は必ず両方に触れる。
            var game = Create(bug: 0.5f, bugInterval: 2, fall: 1, potRadius: 20,
                fireRadius: hitsFire ? 20 : 0.1f, bugRadius: 20);
            Tick(game, true, 0.8f);
            Assert.That(Tick(game).State.Hazards.Single().Kind, Is.EqualTo("ice"));
            var hit = Tick(game);
            Assert.That(hit.State.Fire.EffectivePower, Is.EqualTo(hitsFire ? 0.4f : 0.8f));
            Assert.That(hit.State.Order.Bugs, Is.EqualTo(hitsFire ? 1 : 0));
            AssertEvents(hit, typeof(IceHit), hitsFire ? typeof(BugMixedIn) : typeof(BugBurned),
                typeof(DishCompleted));
            var ice = hit.Events.OfType<IceHit>().Single();
            Assert.That(ice.HitFire, Is.EqualTo(hitsFire));
            Assert.That(ice.HitPot, Is.True);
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
            var game = Create(fall: 1, warning: 4, bug: 1, bugRadius: 20, reaction: 1, bugWarning: 1);
            Tick(game, true, 0.75f);
            var snapshot = Tick(game);
            var warning = snapshot.State.Hazards.Single();
            var burned = snapshot.Events.OfType<BugBurned>().Single();
            var point = burned.Position;
            Tick(game, true);
            Tick(game, potX: 1);
            Assert.That(game.Current.Hazards, Is.Empty);
            Assert.That(snapshot.State.Hazards.Single(), Is.EqualTo(warning));
            Assert.That(snapshot.State.Hazards.Single().RemainingTicks, Is.EqualTo(4));
            Assert.That(snapshot.State.Pot.Position.X, Is.EqualTo(5));
            Assert.That(snapshot.Events.OfType<BugBurned>().Single().Position, Is.EqualTo(point));
            AssertEvents(snapshot, typeof(FallingWarned), typeof(BugBurned));
            Assert.That(Tick(game).State, Is.SameAs(game.Current));
        }

        [Test, Category("C07-07")]
        public void APreviousTickKeepsAllEventsInTheirOriginalOrder()
        {
            var game = Create(required: 1, bug: 1, bugRadius: 20, reaction: 1, bugWarning: 1);
            Tick(game, true, 0.75f);
            var served = Tick(game, true);
            Tick(game);
            Tick(game, true);
            Tick(game, true);
            AssertEvents(served, typeof(BugBurned), typeof(DishCompleted), typeof(DeliverySucceeded));
            Assert.That(served.Events.OfType<BugBurned>().Single().BugId, Is.EqualTo(1));
            var completed = served.Events.OfType<DishCompleted>().Single();
            Assert.That(completed.DishId, Is.EqualTo("rice"));
            Assert.That(completed.PotPosition, Is.EqualTo(new Vec2(5, 5)));
            var success = served.Events.OfType<DeliverySucceeded>().Single();
            Assert.That((success.Score, success.Quality), Is.EqualTo((100, 1f)));
        }

        [Test, Category("C07-08")]
        public void HazardDrawsUseTheSequenceAfterAllThreeOrderDraws()
        {
            // Seed 0の先頭値は0.8833。4番目=0.97088なので虫なし、5番目=0.10634で落下。
            // 6番目=0.32732で氷、7・8番目を、半径0.1の円が10×10の移動可能範囲に収まる0.1〜9.9に写す。
            var game = Create(bug: 0.9f, fall: 0.15f, oil: 0.25f, warning: 4);
            Tick(game, true);
            var warning = Tick(game).State.Hazards.Single();
            Assert.That(warning.Kind, Is.EqualTo("ice"));
            Assert.That(warning.Position.X, Is.EqualTo(1.803902f).Within(0.00001f));
            Assert.That(warning.Position.Z, Is.EqualTo(7.661161f).Within(0.00001f));
        }

        [Test, Category("C07-08")]
        public void FullDepthKeepsTheHazardDrawSequenceAndCentersTheDepth()
        {
            // 抽選の列は上と同じ。奥行きいっぱいの帯では、引いた奥行き（7.66116）を捨てて中央の5にそろえる。
            var game = Create(bug: 0.9f, fall: 0.15f, oil: 0.25f, warning: 4, iceFullDepth: true);
            Tick(game, true);
            var warning = Tick(game).State.Hazards.Single();
            Assert.That(warning.Kind, Is.EqualTo("ice"));
            Assert.That(warning.Position.X, Is.EqualTo(1.803902f).Within(0.00001f));
            Assert.That(warning.Position.Z, Is.EqualTo(5f));
        }

        [Test, Category("C07-08")]
        public void FullDepthChangesOnlyTheDepthOfFallsOverManyTicks()
        {
            // 火力0なので虫は焼けず、氷の命中の差が虫の数に響かない。乱数の消費が同じなら、虫と落下の列は奥行きを除いて一致する。
            var off = Create(duration: 40, required: 50, limit: 50, bug: 1, fall: 1, oil: 0, fallInterval: 1,
                bugInterval: 3, warning: 4, potRadius: 0.01f, fireRadius: 0.01f, bugRadius: 0.01f);
            var on = Create(duration: 40, required: 50, limit: 50, bug: 1, fall: 1, oil: 0, fallInterval: 1,
                bugInterval: 3, warning: 4, potRadius: 0.01f, fireRadius: 0.01f, bugRadius: 0.01f,
                iceFullDepth: true);
            Tick(off, true, 0f);
            Tick(on, true, 0f);
            int falls = 0, bugs = 0;
            for (int i = 0; i < 30; ++i)
            {
                var offStep = Tick(off, power: 0f);
                var onStep = Tick(on, power: 0f);
                var offHazards = offStep.State.Hazards.OrderBy(h => h.Id).ToArray();
                var onHazards = onStep.State.Hazards.OrderBy(h => h.Id).ToArray();
                Assert.That(onHazards.Length, Is.EqualTo(offHazards.Length), $"{i}回目");
                for (int j = 0; j < offHazards.Length; ++j)
                {
                    var expected = offHazards[j];
                    var actual = onHazards[j];
                    Assert.That(actual.Id, Is.EqualTo(expected.Id), $"{i}回目");
                    Assert.That(actual.Kind, Is.EqualTo(expected.Kind), $"{i}回目");
                    Assert.That(actual.Position.X, Is.EqualTo(expected.Position.X), $"{i}回目");
                    if (expected.Kind == "bug")
                    {
                        Assert.That(actual.Position.Z, Is.EqualTo(expected.Position.Z), $"{i}回目");
                        ++bugs;
                    }
                    else
                    {
                        Assert.That(actual.Kind, Is.EqualTo("ice"), $"{i}回目");
                        Assert.That(actual.Position.Z, Is.EqualTo(5f), $"{i}回目");
                        ++falls;
                    }
                }
                Assert.That(onStep.Events.OfType<FallingWarned>().Count(),
                    Is.EqualTo(offStep.Events.OfType<FallingWarned>().Count()), $"{i}回目");
            }
            Assert.That(falls, Is.GreaterThan(0));
            Assert.That(bugs, Is.GreaterThan(0));
        }

        static void AssertFall(HazardState actual, string kind, int id, float x, float z)
        {
            Assert.That((actual.Kind, actual.Id), Is.EqualTo((kind, id)));
            Assert.That(actual.Position.X, Is.EqualTo(x).Within(0.0001f));
            Assert.That(actual.Position.Z, Is.EqualTo(z).Within(0.0001f));
        }

        [Test, Category("D10-8")]
        public void SameKindIsSkippedUntilAndOnTheLandingTickButKeepsDrawing()
        {
            // 毎 Tick 必ず氷を引く。Tick 2 の氷は Tick 6 に着地する。
            var game = Create(duration: 60, limit: 50, required: 50, fall: 1, oil: 0, fallInterval: 1, warning: 4);
            Tick(game, true);
            var first = Tick(game);
            AssertEvents(first, typeof(FallingWarned));
            AssertFall(first.State.Hazards.Single(), HazardKinds.Ice, 1, 1.8039f, 7.6612f);
            for (int tick = 3; tick <= 6; tick++)
            {
                var skipped = Tick(game);
                Assert.That(skipped.Events.OfType<FallingWarned>(), Is.Empty, $"Tick {tick}");
                if (tick < 6) Assert.That(skipped.State.Hazards.Single().Id, Is.EqualTo(1), $"Tick {tick}");
                else Assert.That(skipped.State.Hazards, Is.Empty, "着地する Tick");
            }
            // 落とさない4回も座標まで引いた後の乱数で、ID は続きになる。
            AssertFall(Tick(game).State.Hazards.Single(), HazardKinds.Ice, 2, 4.1471f, 2.5815f);
        }

        [Test, Category("D10-8")]
        public void DifferentKindsAreWarnedAtTheSameTimeAndSkippedSeparately()
        {
            // Seed 0 の種類の列は、Tick 2 から油・氷・氷・氷・氷・氷・氷。
            var game = Create(duration: 60, limit: 50, required: 50, fall: 1, oil: 0.5f, fallInterval: 1, warning: 4);
            Tick(game, true);
            var expected = new[]
            {
                new[] { (HazardKinds.Oil, 1) },
                new[] { (HazardKinds.Oil, 1), (HazardKinds.Ice, 2) },
                new[] { (HazardKinds.Oil, 1), (HazardKinds.Ice, 2) },
                new[] { (HazardKinds.Oil, 1), (HazardKinds.Ice, 2) },
                new[] { (HazardKinds.Ice, 2) },
                System.Array.Empty<(string, int)>()
            };
            for (int i = 0; i < expected.Length; i++)
                Assert.That(Tick(game).State.Hazards.Select(h => (h.Kind, h.Id)), Is.EqualTo(expected[i]), $"Tick {i + 2}");
            AssertFall(Tick(game).State.Hazards.Single(), HazardKinds.Ice, 3, 9.3415f, 2.2242f);
        }

        [Test, Category("D10-8")]
        public void AShapeThatDoesNotFitIsNeverDroppedButKeepsDrawing()
        {
            // 帯の奥行きが移動可能範囲（10）より深い氷は落とせない。油と虫の列は、氷が収まるときと変わらない。
            static GameSimulation Start(float depth) => Create(duration: 60, limit: 50, required: 50, bug: 1, fall: 1,
                oil: 0.5f, fallInterval: 1, bugInterval: 3, warning: 1, potRadius: 0.01f, fireRadius: 0.01f,
                bugRadius: 0.01f, iceFullDepth: true, ice: HitShape.Box(new Vec2(0.2f, depth)));
            var fits = Start(10);
            var tooDeep = Start(10.01f);
            int ices = 0, others = 0;
            for (int i = 0; i < 40; ++i)
            {
                var expected = Tick(fits, i == 0, 0f).State.Hazards;
                var actual = Tick(tooDeep, i == 0, 0f).State.Hazards;
                ices += expected.Count(h => h.Kind == HazardKinds.Ice);
                others += actual.Count;
                Assert.That(actual.Select(h => (h.Kind, h.Position)),
                    Is.EqualTo(expected.Where(h => h.Kind != HazardKinds.Ice).Select(h => (h.Kind, h.Position))), $"{i}回目");
                Assert.That(actual.Select(h => h.Id), Is.All.LessThanOrEqualTo(expected.Select(h => h.Id).DefaultIfEmpty().Max()));
            }
            Assert.That((ices > 0, others > 0), Is.EqualTo((true, true)));
        }

        [Test, Category("D10-13"), Category("PBT-04")]
        public void BothKindsReplayTheSameStatesAndEvents()
        {
            static GameSimulation Start() => Create(duration: 120, limit: 30, required: 50, bug: 0.5f, fall: 1, oil: 0.5f,
                bugInterval: 3, fallInterval: 1, warning: 4, bugWarning: 2, iceFullDepth: true,
                ice: HitShape.Box(new Vec2(4, 10)));
            static string Snapshot(TransitionResult step) => JsonSerializer.Serialize(new
            {
                step.State,
                Events = step.Events.Select(e => new { Type = e.GetType().FullName, Data = (object)e })
            });
            var first = Start();
            var second = Start();
            int overlaps = 0;
            while (first.Current.Status == GameStatus.Running)
            {
                bool press = !first.Current.Pot.HasOrder;
                var step = Tick(first, press, 0.5f);
                Assert.That(Snapshot(Tick(second, press, 0.5f)), Is.EqualTo(Snapshot(step)),
                    $"Tick {step.State.Statistics.PlayedTicks}");
                var kinds = step.State.Hazards.Select(h => h.Kind).ToArray();
                if (kinds.Contains(HazardKinds.Ice) && kinds.Contains(HazardKinds.Oil)) overlaps++;
            }
            Assert.That(second.Current.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(overlaps, Is.Positive, "氷と油が同時に予告される場面を含む");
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
            if (serve)
                Assert.That(final.Events.OfType<DishFailed>().Single().Reason, Is.EqualTo(DishFailureReason.ZeroScore));
            else
                Assert.That(final.Events.OfType<DishFailed>(), Is.Empty);
            Assert.That(final.Result.Statistics.AverageQuality, Is.EqualTo(serve ? 0f : (float?)null));
        }

        [Test, Category("END-05")]
        public void MixedButScoringDishRetainsAngryReactionUntilTheNextCustomer()
        {
            var game = Create(required: 1, bug: 1, bugRadius: 20, bugWarning: 1);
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
