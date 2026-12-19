using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Hackathon26Win07.Game.Core.Random;
using NUnit.Framework;

namespace Hackathon26Win07.Game.Core.Tests
{
    // W52：虫は営業の最初から最後まで抽選し、出る前に地点を予告し、受け渡し口のまわりを避ける（仕様書 10章・10.1）。
    [Category("W52")]
    public sealed class BugFlowTests
    {
        const float Board = 10;
        static readonly Vec2[] Ports = { new Vec2(0, 5), new Vec2(Board, 5) };

        // 虫の抽選は必ず当たり、落下物は既定では出ない。口の判定が広いので、鍋は初期位置のまま受取も納品もできる。
        // 既定の虫は小さく、鍋にも火にも触れない。
        static GameSimulation Create(int duration = 200, int interval = 1, int life = 1000, float speed = 0,
            int warning = 0, float clearance = 0, float bugRadius = 0.001f, float fireRadius = 0.001f,
            float fall = 0, int fallInterval = 1, int fallWarning = 5, int arrival = 1, int reaction = 3,
            int limit = 100, int required = 2, int seed = 0, float oil = 0)
        {
            var difficulty = new DifficultyRule(new[] { new DishWeight("rice", 1, 1) }, 0.75f, 0.25f, 2, 0.3f,
                1, 1, fall, fall, oil, 0, fallInterval, fallWarning, arrival, new IceRule(0.5f, 50, 30, 50));
            var rules = new GameRules(duration, "normal", Board, Board, 1, 1, 20, 220, 5,
                new[] { new DishRule("rice", 100, limit, new[] { new StepRule("fry", required, 20, 220) }) },
                new[] { new FlameStageRule(0, false), new FlameStageRule(0.75f, true) },
                100000, 1, 1000, 0.25m, reaction,
                new BugRule(interval, life, speed, warningTicks: warning, portClearance: clearance), difficulty);
            var shapes = new HitShapeSet(HitShape.Circle(0.001f), HitShape.Circle(fireRadius),
                HitShape.Circle(bugRadius), HitShape.Circle(0.001f), HitShape.Circle(0.001f), HitShape.Circle(6));
            var layout = new LayoutRule(
                new[] { new Vec2(0, 0), new Vec2(Board, 0), new Vec2(Board, Board), new Vec2(0, Board) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5, 5), [SpawnIds.Fire] = new Vec2(5, 5) },
                Ports);
            return new GameSimulation(rules, shapes, layout, seed);
        }

        static TransitionResult Tick(GameSimulation game, bool press = false, float power = 0) =>
            game.Step(new InputFrame(new PotInput(default, press), new FireInput(default, power, 0)));

        static HazardState[] Bugs(WorldState state) => state.Hazards.Where(h => h.Kind == HazardKinds.Bug).ToArray();

        static GameEvent[] BugEvents(TransitionResult result) =>
            result.Events.Where(e => e is BugBurned or BugMixedIn).ToArray();

        // 受取は届きしだい、納品は受取の2 Tick 後（ちょうど完成したとき）に行う。
        static bool Press(WorldState state, int limit = 100) =>
            !state.Pot.HasOrder || state.Order.RemainingTicks == limit - 1;

        static string Phase(WorldState before, WorldState after)
        {
            if (after.Customer.ReactionId != null) return "反応中";
            if (!before.Pot.HasOrder && after.Pot.HasOrder) return "受取";
            if (after.Pot.HasOrder) return "保持中";
            return after.Statistics.SuccessCount + after.Statistics.FailureCount == 0 ? "受取前" : "次の注文の待ち";
        }

        [Test, Category("C07-03")]
        public void BugsAreDrawnEveryIntervalFromTheFirstTick()
        {
            var game = Create(arrival: 4);
            var phases = new HashSet<string>();
            for (int tick = 1; tick <= 30; tick++)
            {
                var before = game.Current;
                var after = Tick(game, Press(before)).State;
                string phase = Phase(before, after);
                phases.Add(phase);
                Assert.That(Bugs(after).Length, Is.EqualTo(tick), $"Tick {tick}、{phase}");
            }
            Assert.That(phases, Is.EquivalentTo(new[] { "受取前", "受取", "保持中", "反応中", "次の注文の待ち" }));
        }

        [Test, Category("C07-03")]
        public void DrawTimesDoNotRestartAtPickup()
        {
            var game = Create(interval: 7, arrival: 2);
            var first = new List<long>();
            int pickups = 0;
            for (int tick = 1; tick <= 30; tick++)
            {
                var before = game.Current;
                var after = Tick(game, Press(before)).State;
                if (!before.Pot.HasOrder && after.Pot.HasOrder) pickups++;
                if (Bugs(after).Length > Bugs(before).Length) first.Add(tick);
            }
            Assert.That(pickups, Is.GreaterThanOrEqualTo(2));
            Assert.That(first, Is.EqualTo(new[] { 1L, 8, 15, 22, 29 }));
        }

        [TestCase(true, TestName = "納品で皿が終わっても虫と虫の予告は残る")]
        [TestCase(false, TestName = "時間切れで皿が終わっても虫と虫の予告は残る")]
        [Category("C07-02")]
        public void FinishingADishKeepsBugsButClearsFallsAndIce(bool deliver)
        {
            // 虫は Tick 1・4 に抽選し、Tick 5・8 に出現する。皿は Tick 1 に受け取り、Tick 6 に終わる。
            // 氷は Tick 2 に予告して Tick 4 に当たり、Tick 5 に次を予告する。
            var game = Create(interval: 3, warning: 4, fall: 1, fallWarning: 2, fireRadius: 20,
                limit: 5, required: 5);
            Tick(game, true, 0.5f);
            for (int i = 2; i <= 5; i++) Tick(game, power: 0.5f);
            var before = game.Current;
            Assert.That(Bugs(before).Select(b => b.State),
                Is.EqualTo(new[] { HazardStates.Moving, HazardStates.Warning }));
            Assert.That(before.Hazards.Any(h => h.Kind == HazardKinds.Ice), Is.True);
            Assert.That(before.Fire.Chilled, Is.True);

            var after = Tick(game, deliver, 0.5f).State;
            Assert.That(after.Pot.HasOrder, Is.False);
            Assert.That((after.Statistics.SuccessCount, after.Statistics.FailureCount),
                Is.EqualTo(deliver ? (1, 0) : (0, 1)));
            Assert.That(after.Hazards, Is.EqualTo(Bugs(before).Select(b =>
                new HazardState(b.Id, b.Kind, b.Position, b.State, b.RemainingTicks - 1))));
            Assert.That(after.Fire.Chilled, Is.False);
            Assert.That((after.Fire.Power, after.Fire.EffectivePower), Is.EqualTo((0.5f, 0.5f)));
            // 次の抽選（Tick 7）は予定どおりに来る。
            var next = Tick(game, power: 0.5f).State;
            Assert.That(Bugs(next).Length, Is.EqualTo(3));
            Assert.That(next.Fire.Chilled, Is.False);
        }

        [TestCase(true, TestName = "納品で氷と油の予告がどちらも消える")]
        [TestCase(false, TestName = "時間切れで氷と油の予告がどちらも消える")]
        [Category("C07-02"), Category("D10-8")]
        public void FinishingADishClearsBothFallsAndKeepsBugsAndBugWarnings(bool deliver)
        {
            // 虫は Tick 1・4 に抽選し、Tick 5・8 に出現する。落下物は Tick 2 から毎 Tick 抽選し、皿は Tick 6 に終わる。
            var game = Create(interval: 3, warning: 4, fall: 1, fallWarning: 10, limit: 5, required: 5, oil: 0.5f);
            Tick(game, true, 0.5f);
            for (int i = 2; i <= 5; i++) Tick(game, power: 0.5f);
            var before = game.Current;
            Assert.That(before.Hazards.Select(h => (h.Kind, h.State)), Is.EquivalentTo(new[]
            {
                (HazardKinds.Bug, HazardStates.Moving), (HazardKinds.Bug, HazardStates.Warning),
                (HazardKinds.Ice, HazardStates.Warning), (HazardKinds.Oil, HazardStates.Warning)
            }), "4種類の予告と虫がそろう Seed を選ぶ");

            var after = Tick(game, deliver, 0.5f).State;
            Assert.That((after.Statistics.SuccessCount, after.Statistics.FailureCount),
                Is.EqualTo(deliver ? (1, 0) : (0, 1)));
            Assert.That(after.Hazards, Is.EqualTo(Bugs(before).Select(b =>
                new HazardState(b.Id, b.Kind, b.Position, b.State, b.RemainingTicks - 1))));
        }

        [Test, Category("C04-02")]
        public void BugTouchingThePotWithoutADishIsNotMixed()
        {
            // 虫は Tick 1・11 に出て、3 Tick で消える。どこにいても鍋に触れる大きさにする。
            var game = Create(interval: 10, life: 3, speed: 0.5f, bugRadius: 20, reaction: 8);
            void Moves(int from)
            {
                var spawned = Tick(game);
                Assert.That(spawned.State.Statistics.PlayedTicks, Is.EqualTo(from));
                var bug = Bugs(spawned.State).Single();
                Assert.That(BugEvents(spawned), Is.Empty);
                for (int i = 0; i < 2; i++)
                {
                    var result = Tick(game);
                    var next = Bugs(result.State).Single();
                    Assert.That(BugEvents(result), Is.Empty);
                    Assert.That(next.Id, Is.EqualTo(bug.Id));
                    Assert.That(next.Position, Is.Not.EqualTo(bug.Position));
                    bug = next;
                }
            }

            Moves(1);
            while (game.Current.Statistics.PlayedTicks < 7) Tick(game);
            Assert.That(game.Current.Hazards, Is.Empty);
            Assert.That(Tick(game, true).State.Order.Bugs, Is.Zero, "受取前に触れた虫は次の皿に入らない");
            Assert.That(Tick(game).State.Order.Bugs, Is.Zero);
            var served = Tick(game, true);
            Assert.That(served.Events.OfType<DeliverySucceeded>().Single().Quality, Is.EqualTo(1f));
            Assert.That(served.State.Order.Bugs, Is.Zero);
            Assert.That(game.Current.Customer.ReactionId, Is.Not.Null);
            Moves(11);
            Assert.That(game.Current.Customer.ReactionId, Is.Not.Null);
            Assert.That(game.Current.Order.Bugs, Is.Zero, "反応中に触れた虫は終わった皿に入らない");
        }

        [Test, Category("C04-02")]
        public void BugTouchingThePotOnThePickupTickIsMixedFromTheNextTick()
        {
            var game = Create(interval: 100, bugRadius: 20);
            Tick(game);
            var pickup = Tick(game, true);
            Assert.That(pickup.State.Pot.HasOrder, Is.True);
            Assert.That(BugEvents(pickup), Is.Empty);
            Assert.That(Bugs(pickup.State).Length, Is.EqualTo(1));
            Assert.That(pickup.State.Order.Bugs, Is.Zero);

            var next = Tick(game);
            Assert.That(BugEvents(next).Select(e => e.GetType()), Is.EqualTo(new[] { typeof(BugMixedIn) }));
            Assert.That(next.State.Order.Bugs, Is.EqualTo(1));
            Assert.That(next.State.Hazards, Is.Empty);
            var after = Tick(game);
            Assert.That(BugEvents(after), Is.Empty);
            Assert.That(after.State.Order.Bugs, Is.EqualTo(1));
        }

        [TestCase("受取前")]
        [TestCase("受取")]
        [TestCase("反応中")]
        [Category("C04-01"), Category("C07-04")]
        public void MaximumFlameBurnsBugsWithoutADish(string phase)
        {
            // 鍋と火の両方に触れる虫が Tick 1・11 に出る。
            var game = Create(interval: 10, bugRadius: 20, reaction: 12);
            if (phase == "反応中")
            {
                Tick(game, power: 1);
                Tick(game, true, 1);
                Tick(game, power: 1);
                Tick(game, true, 1);
                while (game.Current.Statistics.PlayedTicks < 10) Tick(game, power: 1);
            }
            var before = game.Current;
            var result = Tick(game, phase == "受取", 1);
            Assert.That(Phase(before, result.State), Is.EqualTo(phase));
            Assert.That(BugEvents(result).Select(e => e.GetType()), Is.EqualTo(new[] { typeof(BugBurned) }));
            Assert.That(Bugs(result.State), Is.Empty);
            Assert.That(BugEvents(Tick(game, power: 1)), Is.Empty);
        }

        [Test, Category("C07-07")]
        public void ArrivalAndPickupComeBeforeTheBurnOnTheSameTick()
        {
            var result = Tick(Create(bugRadius: 20), true, 1);
            Assert.That(result.Events.Select(e => e.GetType()),
                Is.EqualTo(new[] { typeof(OrderArrived), typeof(DishPickedUp), typeof(BugBurned) }));
        }

        [Test]
        public void WarningLastsExactlyTheConfiguredTicksThenTheBugAppearsThere()
        {
            var game = Create(interval: 100, warning: 4, life: 6, speed: 0.5f);
            var warned = Bugs(Tick(game).State).Single();
            for (int tick = 1; tick <= 4; tick++)
            {
                if (tick > 1) Tick(game);
                Assert.That(game.Current.Hazards.Single(), Is.EqualTo(
                    new HazardState(warned.Id, HazardKinds.Bug, warned.Position, HazardStates.Warning, 5 - tick)), $"Tick {tick}");
            }
            Assert.That(Tick(game).State.Hazards.Single(), Is.EqualTo(
                new HazardState(warned.Id, HazardKinds.Bug, warned.Position, HazardStates.Moving, 6)), "Tick 5 に出現");
            var moved = Tick(game).State.Hazards.Single();
            Assert.That((moved.Id, moved.State, moved.RemainingTicks), Is.EqualTo((warned.Id, HazardStates.Moving, 5L)));
            Assert.That(moved.Position, Is.Not.EqualTo(warned.Position));
            for (int tick = 7; tick <= 10; tick++)
                Assert.That(Tick(game).State.Hazards.Single().RemainingTicks, Is.EqualTo(11 - tick));
            Assert.That(Tick(game).State.Hazards, Is.Empty, "Tick 11 に退場");
        }

        [TestCase(0f, typeof(BugMixedIn))]
        [TestCase(1f, typeof(BugBurned))]
        public void WarnedBugIsNeitherBurnedNorMixed(float power, Type expected)
        {
            // Tick 1 に受け取り、以後は皿を持ち続ける。虫は大きく、予告の位置で鍋と火に重なったまま。
            var game = Create(interval: 100, warning: 4, bugRadius: 20);
            Assert.That(BugEvents(Tick(game, true, power)), Is.Empty);
            for (int tick = 2; tick <= 4; tick++)
            {
                var result = Tick(game, power: power);
                Assert.That(BugEvents(result), Is.Empty, $"Tick {tick}");
                Assert.That(result.State.Hazards.Single().State, Is.EqualTo(HazardStates.Warning), $"Tick {tick}");
                Assert.That(result.State.Order.Bugs, Is.Zero);
            }
            var appeared = Tick(game, power: power);
            Assert.That(BugEvents(appeared).Select(e => e.GetType()), Is.EqualTo(new[] { expected }));
            Assert.That(appeared.State.Hazards, Is.Empty);
        }

        [Test]
        public void WarningsOverlapWhenTheyOutlastTheInterval()
        {
            var game = Create(interval: 2, warning: 5);
            var appeared = new List<(int Id, int Tick)>();
            var seen = new HashSet<int>();
            for (int tick = 1; tick <= 10; tick++)
            {
                var bugs = Bugs(Tick(game).State);
                foreach (var bug in bugs.Where(b => b.State == HazardStates.Moving && seen.Add(b.Id)))
                    appeared.Add((bug.Id, tick));
                if (tick != 5) continue;
                Assert.That(bugs.Select(b => (b.Id, b.State, b.RemainingTicks)), Is.EqualTo(new[]
                {
                    (1, HazardStates.Warning, 1L), (2, HazardStates.Warning, 3L), (3, HazardStates.Warning, 5L)
                }));
            }
            Assert.That(appeared, Is.EqualTo(new[] { (1, 6), (2, 8), (3, 10) }));
        }

        [Test]
        public void ZeroWarningAppearsOnTheDrawTick()
        {
            var game = Create(interval: 3, life: 20);
            for (int tick = 1; tick <= 30; tick++)
            {
                var bugs = Bugs(Tick(game).State);
                Assert.That(bugs.Select(b => b.State), Is.All.EqualTo(HazardStates.Moving));
                if (tick % 3 == 1) Assert.That(bugs.Last().RemainingTicks, Is.EqualTo(20), $"Tick {tick}");
            }
        }

        static double Draw(ref RandomState random)
        {
            var (sample, next) = random.Draw();
            random = next;
            return sample;
        }

        // 落下物は、引いた値を形（半径 0.001 の円）が移動可能範囲に収まる所へ写す。
        static Vec2 FallPosition(Vec2 drawn)
        {
            static float Inside(float value) => 0.001f + value * (Board - 0.002f) / Board;
            return new Vec2(Inside(drawn.X), Inside(drawn.Z));
        }

        static Vec2 DrawPoint(ref RandomState random)
        {
            double x = Draw(ref random);
            double z = Draw(ref random);
            return new Vec2((float)(x * Board), (float)(z * Board));
        }

        static bool IsNear(Vec2 point, Vec2 port, float clearance) =>
            Math.Sqrt(Math.Pow((double)point.X - port.X, 2) + Math.Pow((double)point.Z - port.Z, 2)) <= clearance;

        [Test, Category("C07-08")]
        public void DrawOrderIsOrderThenBugThenRetriesThenFall()
        {
            // Seed 97 は、Tick 5 の虫の候補が、採用するまでに左右両方の口に近くなる。片方の口だけを避ける実装では位置が変わる。
            const int seed = 97;
            const float clearance = 3, speed = 0.1f;
            var random = new RandomState(seed);
            var avoided = new HashSet<Vec2>(); // 引き直しの原因になった口
            Vec2 Candidate()
            {
                while (true)
                {
                    var point = DrawPoint(ref random);
                    var near = Ports.Where(port => IsNear(point, port, clearance)).ToArray();
                    if (near.Length == 0) return point;
                    avoided.UnionWith(near);
                }
            }
            void Turn(ref Vec2 at)
            {
                double angle = Draw(ref random) * 2 * Math.PI;
                at = new Vec2((float)Math.Clamp(at.X + Math.Cos(angle) * speed, 0, Board),
                    (float)Math.Clamp(at.Z + Math.Sin(angle) * speed, 0, Board));
            }
            void Near(HazardState actual, Vec2 expected)
            {
                Assert.That(actual.Position.X, Is.EqualTo(expected.X).Within(0.0001f));
                Assert.That(actual.Position.Z, Is.EqualTo(expected.Z).Within(0.0001f));
            }

            // 虫は Tick 1・5 に抽選し、2 Tick 予告する。受取は Tick 4 なので、落下物の最初の抽選も Tick 5。
            var game = Create(interval: 4, warning: 2, speed: speed, clearance: clearance,
                fall: 1, fallInterval: 100, fallWarning: 50, seed: seed);
            for (int i = 0; i < 3; i++) Draw(ref random); // 最初の注文：料理・受取列・納品列

            Draw(ref random); // 虫の当たり
            var first = Candidate();
            Assert.That(Bugs(Tick(game).State).Single().Position, Is.EqualTo(first));
            Tick(game);
            Assert.That(Bugs(Tick(game).State).Single().Position, Is.EqualTo(first), "出現した Tick は動かない");
            Turn(ref first);
            Near(Bugs(Tick(game, true).State).Single(), first);

            Draw(ref random); // 虫の当たり
            Draw(ref random); // 落下の当たり
            Draw(ref random); // 落下の種類
            avoided.Clear();
            var second = Candidate();
            Assert.That(avoided, Is.EquivalentTo(Ports), "左右両方の口で引き直しが起きる Seed を選ぶ");
            var fall = DrawPoint(ref random);
            Turn(ref first);
            var state = Tick(game).State;
            Near(Bugs(state)[0], first);
            Assert.That(Bugs(state)[1].Position, Is.EqualTo(second));
            Near(state.Hazards.Single(h => h.Kind == HazardKinds.Ice), FallPosition(fall));

            for (int tick = 6; tick <= 7; tick++)
            {
                Turn(ref first);
                state = Tick(game).State;
                Near(Bugs(state)[0], first);
                Assert.That(Bugs(state)[1].Position, Is.EqualTo(second), "予告中と出現した Tick は動かず、乱数も引かない");
            }
            Turn(ref first);
            Turn(ref second);
            state = Tick(game).State;
            Near(Bugs(state)[0], first);
            Near(Bugs(state)[1], second);
        }

        [Test]
        public void NoRoomSkipsTheBugAndKeepsIdsAndDrawTimes()
        {
            // 調理台のどこも口に近い。虫の抽選は Tick 1・8、落下物の抽選は Tick 2・9。
            var game = Create(duration: 60, interval: 7, warning: 3, clearance: 100, fall: 1, fallInterval: 7,
                fallWarning: 5, required: 50);
            var random = new RandomState(0);
            var expected = new List<(int, Vec2)>();
            for (int i = 0; i < 3; i++) Draw(ref random);
            for (int id = 1; id <= 2; id++)
            {
                for (int i = 0; i < 1 + 16 * 2; i++) Draw(ref random); // 虫の当たりと、16組の候補
                Draw(ref random);
                Draw(ref random);
                expected.Add((id, FallPosition(DrawPoint(ref random))));
            }

            var warned = new List<FallingWarned>();
            TransitionResult last = null;
            while (game.Current.Status == GameStatus.Running)
            {
                last = Tick(game, !game.Current.Pot.HasOrder);
                Assert.That(Bugs(last.State), Is.Empty);
                warned.AddRange(last.Events.OfType<FallingWarned>());
            }
            Assert.That(last.State.Statistics.PlayedTicks, Is.EqualTo(60));
            Assert.That(warned.Take(2).Select(e => e.HazardId), Is.EqualTo(expected.Select(e => e.Item1)));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(warned[i].Position.X, Is.EqualTo(expected[i].Item2.X).Within(0.0001f));
                Assert.That(warned[i].Position.Z, Is.EqualTo(expected[i].Item2.Z).Within(0.0001f));
            }
            Assert.That(warned.Take(2).Select(e => e.Tick), Is.EqualTo(new[] { 2L, 9 }));
        }

        [Test, Category("PBT-04")]
        public void ReplayWithPausesGivesTheSameHazardsAndEvents()
        {
            static string Snapshot(TransitionResult change) => JsonSerializer.Serialize(new
            {
                change.State.Hazards,
                Events = change.Events.Select(e => new { Type = e.GetType().FullName, Data = (object)e })
            });
            static GameSimulation Start(int seed, float clearance) => Create(duration: 120, interval: 4, life: 20,
                speed: 0.3f, warning: 3, clearance: clearance, bugRadius: 0.5f, fireRadius: 0.5f, fall: 0.7f,
                fallInterval: 3, fallWarning: 4, arrival: 2, limit: 15, required: 5, seed: seed);

            int retried = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var input = new System.Random(seed);
                var frames = Enumerable.Range(0, 120).Select(_ => new InputFrame(
                    new PotInput(new Vector2F(input.Next(-1, 2), input.Next(-1, 2)), input.Next(3) == 0),
                    new FireInput(new Vector2F(input.Next(-1, 2), input.Next(-1, 2)), input.Next(11) / 10f, 0))).ToArray();
                var plain = Start(seed, 2);
                var paused = Start(seed, 2);
                // 口を避けない営業と最初の地点が違えば、引き直しが起きている。
                if (!Bugs(Tick(Start(seed, 2)).State)[0].Position.Equals(Bugs(Tick(Start(seed, 0)).State)[0].Position))
                    retried++;
                for (int i = 0; i < frames.Length; i++)
                {
                    if (i % 17 == 5)
                    {
                        paused.Apply(ControlRequest.Pause);
                        for (int j = 0; j < 3; j++) paused.Step(frames[(i + j) % frames.Length]);
                        paused.Apply(ControlRequest.Resume);
                    }
                    Assert.That(Snapshot(paused.Step(frames[i])), Is.EqualTo(Snapshot(plain.Step(frames[i]))),
                        $"Seed {seed}、Tick {i + 1}");
                }
            }
            Assert.That(retried, Is.Positive);
        }

        [Test]
        public void BugsRemainPublishedWhenTheLastDishEndsOnTheFinalTick()
        {
            var game = Create(duration: 3, interval: 100, life: 50, fall: 1, reaction: 0);
            Tick(game, true);
            Assert.That(Tick(game).State.Hazards.Count, Is.EqualTo(2));
            var bug = Bugs(game.Current).Single();
            var end = Tick(game, true);
            Assert.That(end.State.Status, Is.EqualTo(GameStatus.Finished));
            Assert.That(end.Events.OfType<DeliverySucceeded>().Count(), Is.EqualTo(1));
            Assert.That(end.State.Hazards, Is.EqualTo(new[]
                { new HazardState(bug.Id, HazardKinds.Bug, bug.Position, HazardStates.Moving, bug.RemainingTicks - 1) }));
        }
    }
}
