using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // W56：開店前（仕様書 12.3、D03、D10 4章）。開店までは営業を進めず、終わった Tick に ShopOpened を1件出す。
    // 営業の最初の注文だけは、開店前の最初の Tick から届いている。受け取れるのは開店した後の通常 Tick から。
    [Category("W56")]
    public sealed class OpeningTests
    {
        // 虫も落下物も毎回の抽選で必ず出て、注文は1 Tick で届く。口の判定が広く、鍋はどこでも受取と納品ができる。
        static GameSimulation Create(long? opening = 0, int duration = 60, int seed = 0, int arrival = 1)
        {
            var dishes = new[] { "rice", "curry" }.Select(id =>
                new DishRule(id, 100, 30, new[] { new StepRule("fry", 2, 20, 220) })).ToArray();
            var difficulty = new DifficultyRule(dishes.Select(d => new DishWeight(d.Id, 1, 1)).ToArray(),
                0.75f, 0.25f, 2, 0.3f, 1, 1, 1, 1, 0.3f, 0.5f, 3, 2, arrival, new IceRule(0.5f, 5, 30, 5));
            var flames = new[] { new FlameStageRule(0, false), new FlameStageRule(0.75f, true) };
            var bug = new BugRule(4, 10, 0.2f);
            var rules = opening.HasValue
                ? new GameRules(duration, "normal", 10, 10, 1, 1, 20, 220, 5, dishes, flames, 200, 1, 2, 0.25m, 2,
                    bug, difficulty, openingTicks: opening.Value)
                : new GameRules(duration, "normal", 10, 10, 1, 1, 20, 220, 5, dishes, flames, 200, 1, 2, 0.25m, 2,
                    bug, difficulty);
            return new GameSimulation(rules, Shapes(), Layout(3), seed);
        }

        // 料理定義のないルールも、同じ開店前を通る。
        static GameSimulation CreateWithoutRecipes(long opening, int duration)
        {
            var rules = new GameRules(duration, "none", 10, 10, 0, 0, 0, 0, 0, new DishRule[0],
                new FlameStageRule[0], 0, 0, 0, 0, 0, default, openingTicks: opening);
            return new GameSimulation(rules, Shapes(), Layout(1), 1);
        }

        static HitShapeSet Shapes() => new HitShapeSet(HitShape.Circle(0.25f), HitShape.Circle(0.25f),
            HitShape.Circle(0.25f), HitShape.Circle(0.25f), HitShape.Circle(0.25f), HitShape.Circle(12));

        static LayoutRule Layout(int rows) => new LayoutRule(
            new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) },
            new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5, 5), [SpawnIds.Fire] = new Vec2(6, 5) },
            new[] { 0f, 10f }.SelectMany(x => Enumerable.Range(0, rows).Select(i => new Vec2(x, 8 - 3 * i))).ToArray());

        static InputFrame Busy(float power = 1) => new InputFrame(new PotInput(new Vector2F(1, 0), true),
            new FireInput(new Vector2F(0, 1), power, 0));

        static string Business(WorldState state) => JsonSerializer.Serialize(new
        {
            state.Status, state.Statistics, state.RemainingTicks, state.Pot, state.Fire, state.Order, state.Customer,
            state.Hazards
        });

        static string Events(TransitionResult result) =>
            string.Join("\n", result.Events.Select(e => e.GetType().Name + JsonSerializer.Serialize(e, e.GetType())));

        // 最初の注文が届いていることだけが違う、同じ営業の状態。
        static string Arrived(string business)
        {
            const string waiting = "\"Arrived\":false";
            Assert.That(business, Does.Contain(waiting));
            return business.Replace(waiting, "\"Arrived\":true");
        }

        static string EventsExceptArrival(TransitionResult result) =>
            Events(new TransitionResult(result.State, result.Events.Where(e => !(e is OrderArrived)).ToArray()));

        static System.Type[] Types(TransitionResult result) => result.Events.Select(e => e.GetType()).ToArray();

        [Test, Description("W56-01")]
        public void OpeningTicksDoNotCountAsBusinessTicks()
        {
            var game = Create(3);
            var initial = game.Current;
            Assert.That((initial.Status, initial.OpeningTicks), Is.EqualTo((GameStatus.Running, 3L)));
            Assert.That(initial.RemainingTicks, Is.EqualTo(60));
            Assert.That(initial.Order.Arrived, Is.False);
            foreach (long left in new[] { 2L, 1L })
            {
                var result = game.Step(Busy());
                Assert.That(result.State, Is.SameAs(game.Current));
                Assert.That(result.State.OpeningTicks, Is.EqualTo(left));
                Assert.That(result.State.Statistics.PlayedTicks, Is.Zero);
                Assert.That(Business(result.State), Is.EqualTo(Arrived(Business(initial))), "変わるのは最初の注文の到着だけ");
                Assert.That(Types(result), Is.EqualTo(left == 2 ? new[] { typeof(OrderArrived) } : new System.Type[0]));
                Assert.That(result.Result, Is.Null);
            }
            Assert.That((initial.OpeningTicks, initial.Order.Arrived), Is.EqualTo((3L, false)), "公開済みの状態は変わらない");
        }

        [Test, Description("W56-02")]
        public void InputDuringOpeningIsDiscardedAndTheFirstBusinessTickUsesTheLatestInput()
        {
            var game = Create(3);
            var initial = Business(game.Current);
            game.Step(Busy());
            game.Step(new InputFrame(new PotInput(new Vector2F(0, -1), true), new FireInput(new Vector2F(-1, 0), null, 0.6f)));
            game.Step(Busy(0.9f));
            Assert.That(game.Current.OpeningTicks, Is.Zero);
            Assert.That(Business(game.Current), Is.EqualTo(Arrived(initial)));

            // 開店後の最初の Tick は、その Tick の入力だけで決まる。開店前がなく、その Tick に届く営業と同じ状態になる。
            var first = new InputFrame(new PotInput(new Vector2F(-1, 0), false), new FireInput(new Vector2F(1, 0), 0.4f, 0));
            var plain = Create();
            var expected = plain.Step(first);
            var actual = game.Step(first);
            Assert.That(Business(actual.State), Is.EqualTo(Business(expected.State)));
            Assert.That(Events(actual), Is.EqualTo(EventsExceptArrival(expected)));
            Assert.That(actual.Events.OfType<OrderArrived>(), Is.Empty, "開店前に届いている");
            Assert.That(actual.State.Pot.Position, Is.EqualTo(new Vec2(4, 5)));
            Assert.That(actual.State.Fire.Position, Is.EqualTo(new Vec2(7, 5)));
            Assert.That(actual.State.Fire.Power, Is.EqualTo(0.4f));
            Assert.That(actual.State.Pot.HasOrder, Is.False, "開店前に押した受け取りは効かない");
        }

        [Test, Description("W56-03")]
        public void ShopOpenedIsEmittedOnceOnTheLastOpeningTick()
        {
            var game = Create(3);
            Assert.That(Types(game.Step(default)), Is.EqualTo(new[] { typeof(OrderArrived) }));
            Assert.That(game.Step(default).Events, Is.Empty);

            var opened = game.Step(default);
            Assert.That(opened.Events, Has.Count.EqualTo(1));
            Assert.That(opened.Events[0], Is.TypeOf<ShopOpened>());
            Assert.That(opened.Events[0].Tick, Is.Zero);
            Assert.That(opened.State.OpeningTicks, Is.Zero);
            Assert.That(opened.State.Statistics.PlayedTicks, Is.Zero);
            Assert.That(opened.State.Order.Arrived, Is.True);

            var first = game.Step(default);
            Assert.That(first.Events.OfType<ShopOpened>(), Is.Empty);
            Assert.That(first.State.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(first.Events.OfType<OrderArrived>(), Is.Empty, "最初の注文は開店前に届いている");
        }

        [Test, Description("W56-04")]
        public void ResumeDuringOpeningRestartsTheOpening()
        {
            var game = Create(5);
            var initial = Business(game.Current);
            game.Step(default);
            game.Step(default);

            Assert.That(game.Apply(ControlRequest.Pause).State.OpeningTicks, Is.EqualTo(3));
            Assert.That(game.Step(Busy()).State.OpeningTicks, Is.EqualTo(3), "停止中は減らない");
            var resumed = game.Apply(ControlRequest.Resume);
            Assert.That(resumed.State.OpeningTicks, Is.EqualTo(5));
            Assert.That(resumed.Events, Is.Empty);
            Assert.That(Business(resumed.State), Is.EqualTo(Arrived(initial)), "最初の注文は届いたまま");

            var opened = new List<int>();
            int arrived = 0;
            for (int i = 1; i <= 8; i++)
            {
                var result = game.Step(default);
                if (result.Events.OfType<ShopOpened>().Any()) opened.Add(i);
                arrived += result.Events.OfType<OrderArrived>().Count();
            }
            Assert.That(opened, Is.EqualTo(new[] { 5 }));
            Assert.That(arrived, Is.Zero, "届いた事象は、やり直しても重ねない");
            Assert.That(game.Current.Statistics.PlayedTicks, Is.EqualTo(3));
        }

        [TestCase(0, TestName = "開店した直後の再開では開店前へ戻らない")]
        [TestCase(4, TestName = "開店後に進めた後の再開では開店前へ戻らない")]
        [Description("W56-05")]
        public void ResumeAfterOpeningDoesNotRestartIt(int played)
        {
            var game = Create(2);
            for (int i = 0; i < 2 + played; i++) game.Step(default);
            game.Apply(ControlRequest.Pause);
            Assert.That(game.Apply(ControlRequest.Resume).State.OpeningTicks, Is.Zero);

            var next = game.Step(default);
            Assert.That(next.State.Statistics.PlayedTicks, Is.EqualTo(played + 1));
            Assert.That(next.Events.OfType<ShopOpened>(), Is.Empty);
        }

        [Test, Description("W56-05")]
        public void ResumeWhileRunningKeepsTheRemainingOpening()
        {
            var game = Create(5);
            game.Step(default);
            Assert.That(game.Apply(ControlRequest.Resume).State.OpeningTicks, Is.EqualTo(4));
        }

        [Test, Description("W56-06")]
        public void ZeroOpeningMatchesTheDefault()
        {
            var omitted = Create(null);
            var zero = Create(0);
            Assert.That((omitted.Current.OpeningTicks, zero.Current.OpeningTicks), Is.EqualTo((0L, 0L)));
            for (int tick = 1; tick <= 60; tick++)
            {
                var input = new InputFrame(new PotInput(default, tick % 3 == 0), new FireInput(default, 0.5f, 0));
                var expected = omitted.Step(input);
                var actual = zero.Step(input);
                Assert.That(actual.State.Statistics.PlayedTicks, Is.EqualTo(tick));
                Assert.That(Business(actual.State), Is.EqualTo(Business(expected.State)), $"Tick {tick}");
                Assert.That(Events(actual), Is.EqualTo(Events(expected)), $"Tick {tick}");
                Assert.That(actual.Events.OfType<ShopOpened>(), Is.Empty, $"Tick {tick}");
            }
            Assert.That(zero.Current.Status, Is.EqualTo(GameStatus.Finished));
        }

        // 火力も変え、虫の焼却と混入、納品の両方が起きるようにする。
        static InputFrame Play(int tick) => new InputFrame(new PotInput(default, tick % 5 == 0),
            new FireInput(default, tick % 40 < 20 ? 1f : 0.5f, 0));

        static int Served(GameSimulation game) =>
            game.Current.Statistics.SuccessCount + game.Current.Statistics.FailureCount;

        [Test, Description("W56-07")]
        public void SameSeedAndOpeningGiveTheSameBusiness([Values(1, 7, 42)] int seed)
        {
            const int duration = 240, opening = 150;
            var one = Create(opening, duration, seed, arrival: 5);
            var other = Create(opening, duration, seed, arrival: 5);
            Assert.That(Business(other.Current), Is.EqualTo(Business(one.Current)));

            int hazards = 0;
            for (int i = 1; i <= opening + duration; i++)
            {
                // 開店前の入力は違っていても捨てられ、結果に残らない。
                bool before = i <= opening;
                var expected = one.Step(before ? Busy() : Play(i - opening));
                var actual = other.Step(before ? default : Play(i - opening));
                Assert.That(Business(actual.State), Is.EqualTo(Business(expected.State)), $"{i} 回目");
                Assert.That(Events(actual), Is.EqualTo(Events(expected)), $"{i} 回目");
                hazards += actual.State.Hazards.Count;
            }
            Assert.That(other.Current.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That((hazards > 0, Served(other) > 1), Is.EqualTo((true, true)), "妨害と注文の両方を比べる");
        }

        // 受け取りの Tick をそろえれば、開店前があっても、その後の抽選と営業は変わらない。
        [Test, Description("W56-07")]
        public void OpeningDoesNotChangeTheDrawsWhenThePickupTickIsTheSame([Values(1, 7, 42)] int seed)
        {
            const int duration = 240, opening = 150, arrival = 3;
            var plain = Create(0, duration, seed, arrival);
            var opened = Create(opening, duration, seed, arrival);
            Assert.That(Business(opened.Current), Is.EqualTo(Business(plain.Current)));
            for (int i = 0; i < opening; i++) opened.Step(Busy());

            int hazards = 0;
            for (int tick = 1; tick <= duration; tick++)
            {
                var expected = plain.Step(Play(tick));
                var actual = opened.Step(Play(tick));
                string business = Business(expected.State);
                Assert.That(Business(actual.State), Is.EqualTo(tick < arrival ? Arrived(business) : business), $"Tick {tick}");
                Assert.That(Events(actual), Is.EqualTo(tick <= arrival ? EventsExceptArrival(expected) : Events(expected)),
                    $"Tick {tick}");
                hazards += actual.State.Hazards.Count;
            }
            Assert.That(opened.Current.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That((hazards > 0, Served(opened) > 1), Is.EqualTo((true, true)), "妨害と注文の両方を比べる");
        }

        [TestCase(true, TestName = "料理ありの営業は開店後ちょうど営業時間だけ続く")]
        [TestCase(false, TestName = "料理なしの営業は開店後ちょうど営業時間だけ続く")]
        [Description("W56-08")]
        public void BusinessStillLastsExactlyItsDurationAfterOpening(bool recipes)
        {
            const int duration = 10, opening = 4;
            var game = recipes ? Create(opening, duration) : CreateWithoutRecipes(opening, duration);
            Assert.That((game.Current.OpeningTicks, game.Current.RemainingTicks), Is.EqualTo(((long)opening, (long)duration)));
            for (int i = 0; i < opening; i++) Assert.That(game.Step(Busy()).Result, Is.Null);
            Assert.That((game.Current.OpeningTicks, game.Current.RemainingTicks), Is.EqualTo((0L, (long)duration)));

            for (int tick = 1; tick < duration; tick++)
            {
                var result = game.Step(default);
                Assert.That((result.State.Status, result.State.RemainingTicks),
                    Is.EqualTo((GameStatus.Running, (long)(duration - tick))));
                Assert.That(result.Result, Is.Null);
            }
            var final = game.Step(default);
            Assert.That(final.State.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(final.Result.Statistics.PlayedTicks, Is.EqualTo(duration));
        }

        [TestCase(2)]
        [TestCase(150)]
        [Description("W56-16")]
        public void FirstOrderArrivesOnceOnTheFirstOpeningTick(int opening)
        {
            var game = Create(opening, arrival: 30);
            Assert.That(game.Current.Order.Arrived, Is.False);

            var first = game.Step(default);
            Assert.That(first.State.Order.Arrived, Is.True);
            var arrived = first.Events.OfType<OrderArrived>().Single();
            Assert.That((arrived.DishId, arrived.PickupPortIndex),
                Is.EqualTo((first.State.Order.DishId, first.State.Order.PickupPortIndex)));
            Assert.That(arrived.Tick, Is.Zero);

            for (int i = 1; i < opening + 40; i++)
            {
                var result = game.Step(default);
                Assert.That(result.State.Order.Arrived, Is.True, $"{i + 1} 回目");
                Assert.That(result.Events.OfType<OrderArrived>(), Is.Empty, $"{i + 1} 回目");
            }
            Assert.That(game.Current.Statistics.PlayedTicks, Is.EqualTo(40));
        }

        [Test, Description("W56-17")]
        public void ShopOpenedPrecedesOrderArrivedOnTheSameTick()
        {
            var game = Create(1, arrival: 30);
            var result = game.Step(default);
            Assert.That(Types(result), Is.EqualTo(new[] { typeof(ShopOpened), typeof(OrderArrived) }));
            Assert.That(result.Events.Select(e => e.Tick), Is.All.Zero);
            Assert.That((result.State.OpeningTicks, result.State.Order.Arrived), Is.EqualTo((0L, true)));

            var next = Types(game.Step(default));
            Assert.That(next, Has.No.Member(typeof(ShopOpened)).And.No.Member(typeof(OrderArrived)));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [Description("W56-18")]
        public void PauseDuringOpeningDoesNotRepeatTheArrival(int before)
        {
            const int opening = 3;
            var game = Create(opening, arrival: 30);
            var types = new List<System.Type>();
            for (int i = 0; i < before; i++) types.AddRange(Types(game.Step(default)));

            types.AddRange(Types(game.Apply(ControlRequest.Pause)));
            types.AddRange(Types(game.Step(Busy())));
            Assert.That(game.Current.Order.Arrived, Is.EqualTo(before > 0), "停止中は届かない");
            types.AddRange(Types(game.Apply(ControlRequest.Resume)));
            Assert.That(game.Current.Order.Arrived, Is.EqualTo(before > 0));

            for (int i = 0; i < opening + 5; i++) types.AddRange(Types(game.Step(default)));
            Assert.That(game.Current.Statistics.PlayedTicks, Is.EqualTo(5));
            Assert.That(game.Current.Order.Arrived, Is.True);
            Assert.That(types.Count(t => t == typeof(OrderArrived)), Is.EqualTo(1));
            Assert.That(types.Count(t => t == typeof(ShopOpened)), Is.EqualTo(1));
        }

        [Test, Description("W56-19")]
        public void TheArrivedFirstOrderCanBePickedUpOnlyAfterOpening()
        {
            // 鍋は最初から口に触れている。
            var game = Create(3, arrival: 30);
            for (int i = 0; i < 3; i++)
            {
                var result = game.Step(Busy());
                Assert.That(result.State.Order.Arrived, Is.True);
                Assert.That(result.State.Pot.HasOrder, Is.False);
                Assert.That(result.Events.OfType<DishPickedUp>(), Is.Empty);
            }

            var picked = game.Step(new InputFrame(new PotInput(default, true), default));
            Assert.That(picked.State.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(picked.Events.OfType<DishPickedUp>().Count(), Is.EqualTo(1));
            Assert.That(picked.State.Pot.HasOrder, Is.True);
        }

        [TestCase(1)]
        [TestCase(150)]
        [Description("W56-20")]
        public void TimeLimitStartsAtPickupRegardlessOfTheOpeningLength(int opening)
        {
            var game = Create(opening, arrival: 30);
            for (int i = 0; i < opening; i++) game.Step(default);
            Assert.That(game.Current.Order.RemainingTicks, Is.Zero, "受け取るまで数え始めない");
            game.Step(default);
            game.Step(default);

            var picked = game.Step(new InputFrame(new PotInput(default, true), default));
            Assert.That(picked.State.Pot.HasOrder, Is.True);
            Assert.That(picked.State.Order.RemainingTicks, Is.EqualTo(30));
            Assert.That(game.Step(default).State.Order.RemainingTicks, Is.EqualTo(29));
        }

        [Test, Description("W56-21")]
        public void SecondOrderStillWaitsForTheArrivalDelay()
        {
            const int opening = 3, arrival = 4;
            var game = Create(opening, arrival: arrival);
            for (int i = 0; i < opening; i++) game.Step(default);

            var press = new InputFrame(new PotInput(default, true), default);
            while (game.Current.Customer.CustomerId != "2" && game.Current.Status == GameStatus.Running) game.Step(press);
            Assert.That(game.Current.Status, Is.EqualTo(GameStatus.Running), "営業が終わる前に次の客が来る");
            Assert.That((game.Current.Order.Arrived, game.Current.Pot.HasOrder), Is.EqualTo((false, false)));

            for (int i = 1; i < arrival; i++)
            {
                var waiting = game.Step(press);
                Assert.That((waiting.State.Order.Arrived, waiting.State.Pot.HasOrder), Is.EqualTo((false, false)), $"{i} Tick 後");
                Assert.That(waiting.Events.OfType<OrderArrived>(), Is.Empty, $"{i} Tick 後");
            }
            var result = game.Step(press);
            Assert.That(Types(result).Take(2), Is.EqualTo(new[] { typeof(OrderArrived), typeof(DishPickedUp) }));
            Assert.That(result.Events.OfType<OrderArrived>().Single().PickupPortIndex,
                Is.EqualTo(result.State.Order.PickupPortIndex));
            Assert.That(result.Events.OfType<DishPickedUp>().Single().PickupPortIndex,
                Is.EqualTo(result.State.Order.PickupPortIndex));
        }

        [Test, Description("W56-22")]
        public void ZeroOpeningKeepsTheArrivalDelayOfTheFirstOrder()
        {
            const int arrival = 4;
            var game = Create(0, arrival: arrival);
            for (int tick = 1; tick < arrival; tick++)
            {
                var waiting = game.Step(default);
                Assert.That(waiting.State.Order.Arrived, Is.False, $"Tick {tick}");
                Assert.That(waiting.Events.OfType<OrderArrived>(), Is.Empty, $"Tick {tick}");
            }
            var result = game.Step(default);
            Assert.That(result.State.Order.Arrived, Is.True);
            Assert.That(result.Events.OfType<OrderArrived>().Single().Tick, Is.EqualTo(arrival));
        }

        [Test, Description("W56-23")]
        public void OpeningWithoutRecipesEmitsOnlyShopOpened()
        {
            var game = CreateWithoutRecipes(3, 10);
            var types = new List<System.Type>();
            for (int i = 0; i < 3; i++)
            {
                types.AddRange(Types(game.Step(Busy())));
                Assert.That(game.Current.Order.DishId, Is.Null);
                Assert.That(game.Current.Order.Arrived, Is.False);
                Assert.That(game.Current.RemainingTicks, Is.EqualTo(10));
            }
            Assert.That(types, Is.EqualTo(new[] { typeof(ShopOpened) }));
        }

        // 得点の上限の境目だけを見る営業。妨害はなく、鍋は最初から両方の口に触れていて、1 Tick で焼き上がる。
        static GameSimulation CreateForScore(long opening, int duration, int arrival, int reaction, int baseScore)
        {
            var dishes = new[] { new DishRule("rice", baseScore, 8, new[] { new StepRule("fry", 1, 20, 220) }) };
            var difficulty = new DifficultyRule(new[] { new DishWeight("rice", 1, 1) },
                0.75f, 0.25f, 2, 0.3f, 0, 0, 0, 0, 0, 0.5f, 3, 2, arrival, new IceRule(0.5f, 5, 30, 5));
            var flames = new[] { new FlameStageRule(0, false), new FlameStageRule(0.75f, true) };
            var rules = new GameRules(duration, "none", 10, 10, 1, 1, 20, 220, 5, dishes, flames, 200, 1, 2, 0.25m,
                reaction, new BugRule(4, 10, 0.2f), difficulty, openingTicks: opening);
            return new GameSimulation(rules, Shapes(), Layout(1), 0);
        }

        // 受け取りと納品を毎 Tick 押し続け、営業の最後まで進める。
        static GameStatistics PlayAtFullSpeed(GameSimulation game)
        {
            var press = new InputFrame(new PotInput(default, true), new FireInput(default, 0.5f, 0));
            while (game.Current.Status == GameStatus.Running) game.Step(press);
            return game.Current.Statistics;
        }

        // 営業の長さは、開店前があるときだけ3皿目が最後の Tick に間に合うように選んだ。
        // 反応 0 の納品は、開店前なしで Tick 9・18、ありで 2・11・20。反応 2 では、なしで 9・20、ありで 2・13・24。
        // 3皿の合計が int.MaxValue を超えるのは、基礎点 715827883 から。見積もりは丸めの分を含むので、通る最大は 715827881。
        [TestCase(20, 0)]
        [TestCase(24, 2)]
        [Description("W56-27")]
        public void AScoreOverflowCausedByTheOpeningIsRejectedBeforeTheFirstTick(int duration, int reaction)
        {
            const int baseScore = 715827883;
            var result = PlayAtFullSpeed(CreateForScore(0, duration, 8, reaction, baseScore));
            Assert.That((result.Score, result.SuccessCount, result.PlayedTicks),
                Is.EqualTo((1431655766, 2, (long)duration)), "開店前がなければ2皿で終わる");

            foreach (long opening in new[] { 1L, 150L })
                Assert.Throws<System.ArgumentOutOfRangeException>(
                    () => CreateForScore(opening, duration, 8, reaction, baseScore), $"開店前 {opening} Tick");
        }

        [TestCase(20, 0)]
        [TestCase(24, 2)]
        [Description("W56-28")]
        public void AnOpeningWithinTheScoreRangeIsAcceptedAndFinishes(int duration, int reaction)
        {
            foreach (long opening in new[] { 1L, 150L })
            {
                var result = PlayAtFullSpeed(CreateForScore(opening, duration, 8, reaction, 715827881));
                Assert.That((result.Score, result.SuccessCount, result.PlayedTicks),
                    Is.EqualTo((2147483643, 3, (long)duration)), $"開店前 {opening} Tick");
            }
        }

        // 到着が1 Tick なら、開店前があっても最初の受け取りは早くならない。見積もりはちょうど int.MaxValue になる。
        [Test, Description("W56-29")]
        public void AnOpeningDoesNotNarrowTheScoreRangeWhenTheArrivalTakesOneTick([Values(0, 1)] int opening)
        {
            var result = PlayAtFullSpeed(CreateForScore(opening, 4, 1, 0, 1073741823));
            Assert.That((result.Score, result.SuccessCount), Is.EqualTo((2147483646, 2)));
        }

        // PR #348 で指摘されたルール。長いので作成の可否だけを見る。最後まで進めるのは W56-27・28 が受け持つ。
        [Test, Description("W56-30")]
        public void TheReportedLongServiceIsRejectedOnlyWithAnOpening()
        {
            Assert.DoesNotThrow(() => CreateForScore(0, 215940, 8, 0, 89501));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => CreateForScore(1, 215940, 8, 0, 89501));
        }
    }
}
