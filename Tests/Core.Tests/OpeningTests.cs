using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // W56：開店前（仕様書 12.3、D03、D10 4章）。開店までは営業を進めず、終わった Tick に ShopOpened を1件出す。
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

        [Test, Description("W56-01")]
        public void OpeningTicksDoNotCountAsBusinessTicks()
        {
            var game = Create(3);
            var initial = game.Current;
            Assert.That((initial.Status, initial.OpeningTicks), Is.EqualTo((GameStatus.Running, 3L)));
            Assert.That(initial.RemainingTicks, Is.EqualTo(60));
            foreach (long left in new[] { 2L, 1L })
            {
                var result = game.Step(Busy());
                Assert.That(result.State, Is.SameAs(game.Current));
                Assert.That(result.State.OpeningTicks, Is.EqualTo(left));
                Assert.That(result.State.Statistics.PlayedTicks, Is.Zero);
                Assert.That(Business(result.State), Is.EqualTo(Business(initial)));
                Assert.That(result.Events, Is.Empty);
                Assert.That(result.Result, Is.Null);
            }
            Assert.That(initial.OpeningTicks, Is.EqualTo(3), "公開済みの状態は変わらない");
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
            Assert.That(Business(game.Current), Is.EqualTo(initial));

            // 開店後の最初の Tick は、その Tick の入力だけで決まる。開店前がない営業と同じ結果になる。
            var first = new InputFrame(new PotInput(new Vector2F(-1, 0), false), new FireInput(new Vector2F(1, 0), 0.4f, 0));
            var plain = Create();
            var expected = plain.Step(first);
            var actual = game.Step(first);
            Assert.That(Business(actual.State), Is.EqualTo(Business(expected.State)));
            Assert.That(Events(actual), Is.EqualTo(Events(expected)));
            Assert.That(actual.State.Pot.Position, Is.EqualTo(new Vec2(4, 5)));
            Assert.That(actual.State.Fire.Position, Is.EqualTo(new Vec2(7, 5)));
            Assert.That(actual.State.Fire.Power, Is.EqualTo(0.4f));
            Assert.That(actual.State.Pot.HasOrder, Is.False, "開店前に押した受け取りは効かない");
        }

        [Test, Description("W56-03")]
        public void ShopOpenedIsEmittedOnceOnTheLastOpeningTick()
        {
            var game = Create(3);
            Assert.That(game.Step(default).Events, Is.Empty);
            Assert.That(game.Step(default).Events, Is.Empty);

            var opened = game.Step(default);
            Assert.That(opened.Events, Has.Count.EqualTo(1));
            Assert.That(opened.Events[0], Is.TypeOf<ShopOpened>());
            Assert.That(opened.Events[0].Tick, Is.Zero);
            Assert.That(opened.State.OpeningTicks, Is.Zero);
            Assert.That(opened.State.Statistics.PlayedTicks, Is.Zero);
            Assert.That(opened.State.Order.Arrived, Is.False);

            var first = game.Step(default);
            Assert.That(first.Events.OfType<ShopOpened>(), Is.Empty);
            Assert.That(first.State.Statistics.PlayedTicks, Is.EqualTo(1));
            Assert.That(first.Events[0], Is.TypeOf<OrderArrived>(), "最初の注文は次の Tick から届く");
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
            Assert.That(Business(resumed.State), Is.EqualTo(initial));

            var opened = new List<int>();
            for (int i = 1; i <= 8; i++)
                if (game.Step(default).Events.OfType<ShopOpened>().Any()) opened.Add(i);
            Assert.That(opened, Is.EqualTo(new[] { 5 }));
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

        [Test, Description("W56-07")]
        public void SameSeedGivesTheSameBusinessAfterAnyOpening([Values(1, 7, 42)] int seed)
        {
            const int duration = 240;
            var plain = Create(0, duration, seed);
            var opened = Create(150, duration, seed);
            Assert.That(Business(opened.Current), Is.EqualTo(Business(plain.Current)));
            for (int i = 0; i < 150; i++) opened.Step(Busy());

            int hazards = 0, served = 0;
            for (int tick = 1; tick <= duration; tick++)
            {
                // 火力も変え、虫の焼却と混入、納品の両方が起きるようにする。
                var input = new InputFrame(new PotInput(default, tick % 5 == 0),
                    new FireInput(default, tick % 40 < 20 ? 1f : 0.5f, 0));
                var expected = plain.Step(input);
                var actual = opened.Step(input);
                Assert.That(Business(actual.State), Is.EqualTo(Business(expected.State)), $"Tick {tick}");
                Assert.That(Events(actual), Is.EqualTo(Events(expected)), $"Tick {tick}");
                hazards += actual.State.Hazards.Count;
                served = actual.State.Statistics.SuccessCount + actual.State.Statistics.FailureCount;
            }
            Assert.That(opened.Current.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That((hazards > 0, served > 1), Is.EqualTo((true, true)), "妨害と注文の両方を比べる");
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
    }
}
