using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    // W17 Type III・演出 Model（design/package-tests/presentation.md の W17-01〜04、#123 の焦げ警告と調理ループ）
    public sealed class EffectModelTests
    {
        const float NearBurn = 0.8f;

        static PresentationCatalog Catalog()
        {
            var rules = new GameRules(180 * GameRules.TicksPerSecond, "none", 16, 6);
            return new PresentationCatalog(
                new StageVisualRule(rules, new Vector2F(0, 0), new Vector2F(16, 0), new Vector2F(13.6f, 3.6f),
                    new Vector2F(2.4f, 3.6f), new Vec2(8, 3), 0.35f, 3),
                new PresentationRules(0.9f, 0.7f, NearBurn, 0.5f, "#AADDFF", 0.5f, 1, 2, 20f, 260f),
                new Dictionary<string, SlotVisual>(), new Dictionary<string, string>(),
                new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<string>>(), 0.75f);
        }

        static EffectUseCase UseCase() => new EffectUseCase(Catalog());

        static WorldState World(bool hasOrder = false, string dishId = null, float progress = 0f,
            float burnRatio = 0f, bool heating = false, GameStatus status = GameStatus.Running, int deliveryPort = 1)
        {
            var order = dishId == null
                ? default
                : new OrderState(dishId, "fry", progress, 120f, 160f, 1800, 0, deliveryPort,
                    true, 0m, 0, burnRatio, 0, new[] { new StepState("fry", HeatLevel.High, progress) }, heating);
            return new WorldState(status, new GameStatistics(0, 0, 0, null, 0), 6000,
                new PotState(new Vec2(6, 3), hasOrder, 140f), new FireState(new Vec2(10, 3), 0.8f, 0.8f, 3, false),
                order, default, Array.Empty<HazardState>());
        }

        static WorldState Cooking(float progress = 0.5f, float burnRatio = 0f, bool heating = true,
            GameStatus status = GameStatus.Running, string dishId = "fried_rice", int deliveryPort = 1)
        {
            return World(true, dishId, progress, burnRatio, heating, status, deliveryPort);
        }

        [Test]
        public void W17_04_油命中と失敗は受信順に表示し炎上音だけを鳴らす()
        {
            using var output = new FakeGameOutput(World());
            using var handler = new EffectHandler(output, UseCase());
            var requests = new List<EffectRequest>();
            using var subscription = handler.Effects.Subscribe(requests.Add);
            var hit = new Vec2(7, 1);
            var pot = new Vec2(2, 3);
            output.Publish(new OilHitFire(5, 17, hit), new DishFailed(5, "rice", pot, DishFailureReason.Oil));
            output.Republish();
            Assert.That(requests.Select(r => r.Kind), Is.EqualTo(new[] { EffectKind.OilHitFire, EffectKind.DishFailed }));
            Assert.That(requests.Select(r => r.SeId), Is.EqualTo(new[] { AudioIds.OilHitFire, null }));
            Assert.That(requests[0].TargetId, Is.EqualTo(17));
            Assert.That(requests[0].Position, Is.EqualTo(hit));
            Assert.That(requests[1].Position, Is.EqualTo(pot));
            Assert.That(requests[1].DishId, Is.EqualTo("rice"));
            Assert.That(requests[1].FailureReason, Is.EqualTo(DishFailureReason.Oil));
        }

        [TestCase(DishFailureReason.Burn)]
        [TestCase(DishFailureReason.Overcook)]
        [TestCase(DishFailureReason.ZeroScore)]
        [TestCase(DishFailureReason.TimeUp)]
        public void W17_04_油の空振りと通常失敗では炎上を出さない(DishFailureReason reason)
        {
            var useCase = UseCase();
            var warning = useCase.Translate(new FallingWarned(1, 7, HazardKinds.Oil, new Vec2(1, 2))).Single();
            Assert.That(warning.Kind, Is.EqualTo(EffectKind.FallingWarned));
            Assert.That(warning.SeId, Is.EqualTo(AudioIds.FallingWarned));
            Assert.That(warning.HazardKind, Is.EqualTo(HazardKinds.Oil));
            var failed = useCase.Translate(new DishFailed(5, "rice", default, reason)).Single();
            Assert.That(failed.Kind, Is.EqualTo(EffectKind.DishFailed));
            Assert.That(failed.SeId, Is.EqualTo(AudioIds.DishFailed));
            Assert.That(failed.FailureReason, Is.EqualTo(reason));
        }

        [Test]
        public void W17_02_同じTickの完成と納品を取りこぼさず各事象の対象と音を渡す()
        {
            using var output = new FakeGameOutput(World());
            using var handler = new EffectHandler(output, UseCase());
            var requests = new List<EffectRequest>();
            using var subscription = handler.Effects.Subscribe(requests.Add);
            var at = new Vec2(2, 3);
            output.Publish(new OrderArrived(1, "rice", 2), new DishPickedUp(1, "rice", 2),
                new IceHit(2, 7, at, true, true), new BugMixedIn(2, 8, at),
                new StepAdvanced(3, "rice", 1), new DishCompleted(4, "rice", at),
                new DeliverySucceeded(4, 100, 1f));
            Assert.That(requests.Select(r => r.SeId), Is.EqualTo(new[] {
                AudioIds.OrderArrived, AudioIds.DishPickedUp, AudioIds.IceHit, AudioIds.BugMixedIn,
                AudioIds.StepAdvanced, AudioIds.DishCompleted, AudioIds.DeliverySucceeded }));
            Assert.That(requests[0].PortIndex, Is.EqualTo(2));
            Assert.That(requests[1].DishId, Is.EqualTo("rice"));
            Assert.That(requests[2].HitFire && requests[2].HitPot, Is.True);
            Assert.That(requests[3].TargetId, Is.EqualTo(8));
            Assert.That(requests[4].StepIndex, Is.EqualTo(1));
            Assert.That(requests[5].Kind, Is.EqualTo(EffectKind.DishCompleted));
            Assert.That(requests[5].Position, Is.EqualTo(at));
            Assert.That(requests[6].Kind, Is.EqualTo(EffectKind.DeliverySucceeded));
            Assert.That(EffectSeIds.CookingLoop, Is.EqualTo(AudioIds.Cooking));
        }

        // 対応表の確認に使う、今ある事象型ごとの代表の事象（型の一覧の確認とも共有する）
        static readonly Vec2 SamplePoint = new Vec2(2, 3);

        static GameEvent[] OneOfEachEvent() => new GameEvent[]
        {
            new BugBurned(9, 5, new Vector2F(2, 3)),
            new DeliverySucceeded(9, 100, 1f),
            new OrderArrived(9, "rice", 2),
            new DishPickedUp(9, "rice", 2),
            new FallingWarned(9, 6, HazardKinds.Oil, SamplePoint),
            new IceHit(9, 7, SamplePoint, true, false),
            new OilHitFire(9, 8, SamplePoint),
            new BugMixedIn(9, 10, SamplePoint),
            new StepAdvanced(9, "rice", 1),
            new DishCompleted(9, "rice", SamplePoint),
            new DishFailed(9, "rice", SamplePoint, DishFailureReason.Burn),
        };

        [Test]
        public void W17_事象の型ごとに演出の種類とTickを渡す()
        {
            var useCase = UseCase();
            var expected = new[]
            {
                EffectKind.BugBurned, EffectKind.DeliverySucceeded, EffectKind.OrderArrived, EffectKind.DishPickedUp,
                EffectKind.FallingWarned, EffectKind.IceHit, EffectKind.OilHitFire, EffectKind.BugMixedIn,
                EffectKind.StepAdvanced, EffectKind.DishCompleted, EffectKind.DishFailed,
            };
            var events = OneOfEachEvent();
            for (var i = 0; i < events.Length; i++)
            {
                var request = useCase.Translate(events[i]).Single();
                Assert.That(request.Kind, Is.EqualTo(expected[i]), events[i].GetType().Name);
                Assert.That(request.Tick, Is.EqualTo(9L), events[i].GetType().Name);
            }
        }

        [Test]
        public void W17_事象の地点を要求に渡す()
        {
            var useCase = UseCase();
            // 地点を持つ事象：事象の地点がそのまま要求に届く。完成と失敗は鍋の地点
            foreach (var gameEvent in new GameEvent[] {
                new FallingWarned(1, 6, HazardKinds.Oil, SamplePoint), new IceHit(1, 7, SamplePoint, true, false),
                new OilHitFire(1, 8, SamplePoint), new BugMixedIn(1, 10, SamplePoint),
                new DishCompleted(1, "rice", SamplePoint),
                new DishFailed(1, "rice", SamplePoint, DishFailureReason.Burn) })
            {
                Assert.That(useCase.Translate(gameEvent).Single().Position, Is.EqualTo(SamplePoint),
                    gameEvent.GetType().Name);
            }
            // 地点を持たない事象
            foreach (var gameEvent in new GameEvent[] {
                new DeliverySucceeded(1, 100, 1f), new OrderArrived(1, "rice", 2),
                new DishPickedUp(1, "rice", 2), new StepAdvanced(1, "rice", 1) })
            {
                Assert.That(useCase.Translate(gameEvent).Single().Position, Is.Null, gameEvent.GetType().Name);
            }
        }

        [Test]
        public void W17_事象の対象のIDを要求に渡す()
        {
            var useCase = UseCase();
            var falling = useCase.Translate(new FallingWarned(1, 6, HazardKinds.Oil, SamplePoint)).Single();
            var ice = useCase.Translate(new IceHit(1, 7, SamplePoint, true, false)).Single();
            var oil = useCase.Translate(new OilHitFire(1, 8, SamplePoint)).Single();
            var bug = useCase.Translate(new BugMixedIn(1, 10, SamplePoint)).Single();
            Assert.That(new[] { falling.TargetId, ice.TargetId, oil.TargetId, bug.TargetId },
                Is.EqualTo(new int?[] { 6, 7, 8, 10 }));
            // 対象の ID を持たない事象
            foreach (var gameEvent in new GameEvent[] {
                new DeliverySucceeded(1, 100, 1f), new OrderArrived(1, "rice", 2), new DishPickedUp(1, "rice", 2),
                new StepAdvanced(1, "rice", 1), new DishCompleted(1, "rice", SamplePoint),
                new DishFailed(1, "rice", SamplePoint, DishFailureReason.Burn) })
            {
                Assert.That(useCase.Translate(gameEvent).Single().TargetId, Is.Null, gameEvent.GetType().Name);
            }
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        [TestCase(false, false)]
        public void W17_氷の命中が火と鍋のどちらに当たったかを取り違えずに渡す(bool hitFire, bool hitPot)
        {
            var request = UseCase().Translate(new IceHit(1, 7, SamplePoint, hitFire, hitPot)).Single();
            Assert.That(request.HitFire, Is.EqualTo(hitFire));
            Assert.That(request.HitPot, Is.EqualTo(hitPot));
        }

        [Test]
        public void W17_Coreの事象型がすべて対応表にある()
        {
            // Core に事象型を足したのに対応表に足し忘れると、対応表は何も出さない（例外もログも出ない）ので、型の一覧で気づく。
            // このテストが落ちたら、EffectKind と EffectUseCase の対応表に足し、OneOfEachEvent にも足す
            var inCore = typeof(GameEvent).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(GameEvent).IsAssignableFrom(t))
                // 開店は盤面の演出にせず、開始の合図（StartSignalPresenter）が受け取る。音は決まるまで鳴らさない（W56、仕様書 12.3）
                .Where(t => t != typeof(ShopOpened))
                .Select(t => t.Name).OrderBy(n => n).ToArray();
            var mapped = OneOfEachEvent().Select(e => e.GetType().Name).OrderBy(n => n).ToArray();
            Assert.That(mapped, Is.EqualTo(inCore));
            var useCase = UseCase();
            foreach (var gameEvent in OneOfEachEvent())
            {
                Assert.That(useCase.Translate(gameEvent), Is.Not.Empty, gameEvent.GetType().Name + " が対応表にない");
            }
            Assert.That(useCase.Translate(new ShopOpened(0)), Is.Empty);
        }

        [Test]
        public void W17_01_同じTickの虫2匹の焼却が対象と地点の対応した演出として入力順に1件ずつ届く()
        {
            using var output = new FakeGameOutput(World());
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            using (handler.Effects.Subscribe(received.Add))
            {
                output.Publish(new BugBurned(42, 7, new Vector2F(3.5f, 1.25f)),
                    new BugBurned(42, 3, new Vector2F(9f, 4.5f)));
            }

            Assert.That(received.Count, Is.EqualTo(2));
            Assert.That(received.Select(r => r.Kind), Is.EqualTo(new[] { EffectKind.BugBurned, EffectKind.BugBurned }));
            Assert.That(received.Select(r => r.Tick), Is.EqualTo(new long?[] { 42, 42 }));
            Assert.That(received.Select(r => r.TargetId), Is.EqualTo(new int?[] { 7, 3 }));
            // Vector2F の Y を論理 Z として読む（D03 §4）
            Assert.That(received[0].Position.Value.X, Is.EqualTo(3.5f));
            Assert.That(received[0].Position.Value.Z, Is.EqualTo(1.25f));
            Assert.That(received[1].Position.Value.X, Is.EqualTo(9f));
            Assert.That(received[1].Position.Value.Z, Is.EqualTo(4.5f));
            Assert.That(received.Select(r => r.SeId), Is.EqualTo(new[] { EffectSeIds.BugBurned, EffectSeIds.BugBurned }));
        }

        [Test]
        public void W17_01_同じ虫と同じTickの事象が重なっても届いた件数だけ要求する()
        {
            var burned = new BugBurned(42, 7, new Vector2F(1, 1));
            using var output = new FakeGameOutput(World());
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            using (handler.Effects.Subscribe(received.Add))
            {
                // Handler を通しても、種類・Tick・対象が同じ要求をまとめない
                output.Publish(burned, burned);
            }

            Assert.That(received.Count, Is.EqualTo(2));
            Assert.That(received.Select(r => r.TargetId), Is.EqualTo(new int?[] { 7, 7 }));
        }

        [Test]
        public void 反応が0Tickで注文が交代しても直前の料理と納品口を一度だけ使う()
        {
            // 旧注文と新注文で納品口を変え、料理IDだけでなく納品口も直前の注文から取ることを確かめる
            using var output = new FakeGameOutput(Cooking(dishId: "fried_rice", deliveryPort: 3));
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            using var subscription = handler.Effects.Subscribe(received.Add);
            output.WorldProperty.Value = World(dishId: "mapo_tofu", deliveryPort: 5);
            output.Publish(new DeliverySucceeded(100, 850, 0.92f));
            output.Republish();
            Assert.That(received.Single().DishId, Is.EqualTo("fried_rice"));
            Assert.That(received.Single().PortIndex, Is.EqualTo(3));
        }

        // 段の境目（0.9 と 0.7）ちょうどは上の段。星の数はこの段で決まる（仕様書 12.2）
        [TestCase(1f, ReactionKind.Great)]
        [TestCase(0.9f, ReactionKind.Great)]
        [TestCase(0.89f, ReactionKind.Good)]
        [TestCase(0.7f, ReactionKind.Good)]
        [TestCase(0.69f, ReactionKind.Meh)]
        [Category("W65"), Description("W65-07")]
        public void W65_07_納品の要求は品質から決めた反応の段を持つ(float quality, ReactionKind expected)
        {
            var useCase = UseCase();
            Assert.That(useCase.Translate(new DeliverySucceeded(1, 100, quality)).Single().Reaction, Is.EqualTo(expected));
            foreach (var other in OneOfEachEvent().Where(e => !(e is DeliverySucceeded)))
            {
                Assert.That(useCase.Translate(other).Single().Reaction, Is.Null, other.GetType().Name);
            }
        }

        [Test, Category("W65"), Description("W65-07b")]
        public void W65_07b_反応が0Tickでも直前の皿の虫の混入を見て怒りの段にする()
        {
            using var output = new FakeGameOutput(Cooking());
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            using var subscription = handler.Effects
                .Where(request => request.Kind == EffectKind.DeliverySucceeded).Subscribe(received.Add);

            // 混入と納品が同じ Tick。公開状態は先に次の注文へ替わり、混入も客の反応も残っていない
            output.WorldProperty.Value = World(dishId: "mapo_tofu");
            output.Publish(new BugMixedIn(10, 3, SamplePoint), new DeliverySucceeded(10, 100, 1f));
            Assert.That(received[0].Reaction, Is.EqualTo(ReactionKind.Angry), "同じ Tick の混入");

            // 次の皿には持ち越さない
            output.WorldProperty.Value = Cooking(dishId: "mapo_tofu");
            output.WorldProperty.Value = World(dishId: "fried_rice");
            output.Publish(new DeliverySucceeded(20, 100, 1f));
            Assert.That(received[1].Reaction, Is.EqualTo(ReactionKind.Great), "次の皿には混入がない");

            // 前の Tick までの混入は、直前の皿の数で分かる
            output.WorldProperty.Value = WithBugs(1);
            output.WorldProperty.Value = World(dishId: "mapo_tofu");
            output.Publish(new DeliverySucceeded(30, 100, 1f));
            Assert.That(received[2].Reaction, Is.EqualTo(ReactionKind.Angry), "直前の皿の虫の数");

            // 混入した皿が失敗で終わったときも、次の皿に持ち越さない
            output.Publish(new BugMixedIn(40, 4, SamplePoint), new DishFailed(40, "mapo_tofu", SamplePoint, DishFailureReason.TimeUp));
            output.WorldProperty.Value = Cooking();
            output.WorldProperty.Value = World(dishId: "mapo_tofu");
            output.Publish(new DeliverySucceeded(50, 100, 1f));
            Assert.That(received[3].Reaction, Is.EqualTo(ReactionKind.Great), "失敗した皿の混入は残らない");
        }

        static WorldState WithBugs(int bugs)
        {
            var source = Cooking();
            var order = source.Order;
            return new WorldState(source.Status, source.Statistics, source.RemainingTicks, source.Pot, source.Fire,
                new OrderState(order.DishId, order.StepId, order.Progress, order.MinTemperature, order.MaxTemperature,
                    order.RemainingTicks, order.PickupPortIndex, order.DeliveryPortIndex, order.Arrived, order.BurnPoints,
                    bugs, order.BurnRatio, order.StepIndex, order.Steps, order.Heating),
                source.Customer, source.Hazards);
        }

        [Test]
        public void W17_02_納品成功の後に同じWorldを再配信しても納品演出とSEは1回ずつ()
        {
            using var output = new FakeGameOutput(World());
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            using (handler.Effects.Subscribe(received.Add))
            {
                var delivered = World();
                output.WorldProperty.Value = delivered;
                output.Publish(new DeliverySucceeded(100, 850, 0.92f));

                // 同じ内容の公開状態を、別のインスタンスと同じインスタンスで再配信する
                output.WorldProperty.Value = World();
                output.WorldProperty.Value = delivered;
                output.Republish();
            }

            var deliveries = received.Where(r => r.Kind == EffectKind.DeliverySucceeded).ToList();
            Assert.That(deliveries.Count, Is.EqualTo(1));
            Assert.That(deliveries[0].Tick, Is.EqualTo(100));
            Assert.That(deliveries[0].SeId, Is.EqualTo(EffectSeIds.DeliverySucceeded));
            // 納品成功は対象も地点も持たない
            Assert.That(deliveries[0].TargetId, Is.Null);
            Assert.That(deliveries[0].Position, Is.Null);
            Assert.That(received.Count(r => r.SeId == EffectSeIds.DeliverySucceeded), Is.EqualTo(1));
        }

        [Test]
        public void W17_02_成功事象のない事象列では成功演出を出さない()
        {
            var useCase = UseCase();

            var none = Array.Empty<GameEvent>().SelectMany(useCase.Translate).ToList();
            var burnedOnly = new GameEvent[] { new BugBurned(5, 1, new Vector2F(0, 0)) }
                .SelectMany(useCase.Translate).ToList();

            Assert.That(none, Is.Empty);
            Assert.That(burnedOnly.Count(r => r.Kind == EffectKind.DeliverySucceeded), Is.EqualTo(0));
            Assert.That(burnedOnly.Count(r => r.SeId == EffectSeIds.DeliverySucceeded), Is.EqualTo(0));
        }

        [Test]
        public void W17_03_購読を解除した後の事象は旧Presenterに届かず再購読でも過去の演出を出し直さない()
        {
            using var output = new FakeGameOutput(World());
            using var handler = new EffectHandler(output, UseCase());
            var old = new List<EffectRequest>();
            using (handler.Effects.Subscribe(old.Add))
            {
                output.Publish(new DeliverySucceeded(10, 500, 0.8f));
            }

            output.Publish(new BugBurned(11, 2, new Vector2F(1, 1)));

            var renewed = new List<EffectRequest>();
            using (handler.Effects.Subscribe(renewed.Add))
            {
                Assert.That(renewed, Is.Empty, "再購読で過去の演出を出し直した");
                output.Publish(new BugBurned(12, 4, new Vector2F(2, 2)));
            }

            Assert.That(old.Count, Is.EqualTo(1));
            Assert.That(old[0].Kind, Is.EqualTo(EffectKind.DeliverySucceeded));
            Assert.That(renewed.Count, Is.EqualTo(1));
            Assert.That(renewed[0].TargetId, Is.EqualTo(4));
        }

        [Test]
        public void W17_03_Handlerを破棄した後の事象と状態は要求にならない()
        {
            // 加熱中から始め、Dispose で false を流さず OnCompleted だけが届くことも確かめる
            using var output = new FakeGameOutput(Cooking(burnRatio: 0.5f));
            var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            var loop = new List<bool>();
            var completed = false;
            using (handler.Effects.Subscribe(received.Add))
            using (handler.CookingLoop.Subscribe(loop.Add, _ => completed = true))
            {
                handler.Dispose();

                output.Publish(new BugBurned(1, 1, new Vector2F(0, 0)));
                output.WorldProperty.Value = Cooking(burnRatio: 0.9f);
                output.WorldProperty.Value = World();
            }

            Assert.That(received, Is.Empty);
            Assert.That(loop, Is.EqualTo(new[] { true }), "Dispose で調理ループに false を流した");
            Assert.That(completed, Is.True);
        }

        [Test]
        public void 焦げ警告はしきい値を超えた状態に移ったときに1回だけ要求する()
        {
            using var output = new FakeGameOutput(Cooking(burnRatio: 0.5f));
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            using (handler.Effects.Subscribe(received.Add))
            {
                // しきい値ちょうどは超えていない
                output.WorldProperty.Value = Cooking(burnRatio: NearBurn);
                Assert.That(received.Count(r => r.Kind == EffectKind.NearBurnWarning), Is.EqualTo(0));
                output.WorldProperty.Value = Cooking(burnRatio: 0.85f);
                Assert.That(received.Count(r => r.Kind == EffectKind.NearBurnWarning), Is.EqualTo(1));
                // 超えたままの再通知と一時停止の往復では出し直さない
                output.WorldProperty.Value = Cooking(burnRatio: 0.9f);
                output.SetStatus(GameStatus.Paused);
                output.SetStatus(GameStatus.Running);
                output.Republish();
            }

            var warnings = received.Where(r => r.Kind == EffectKind.NearBurnWarning).ToList();
            Assert.That(warnings.Count, Is.EqualTo(1));
            Assert.That(warnings[0].SeId, Is.EqualTo(EffectSeIds.NearBurnWarning));
            // 公開状態から作る要求なので Tick を持たず、対象も持たない。地点は鍋
            Assert.That(warnings[0].Tick, Is.Null);
            Assert.That(warnings[0].TargetId, Is.Null);
            Assert.That(warnings[0].Position.Value.X, Is.EqualTo(6f));
            Assert.That(warnings[0].Position.Value.Z, Is.EqualTo(3f));
        }

        [Test]
        public void 焦げ警告を受けた購読者が同期で公開状態を再配信しても警告は1回()
        {
            using var output = new FakeGameOutput(Cooking(burnRatio: 0.5f));
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            var redelivered = false;
            using (handler.Effects.Subscribe(r =>
            {
                received.Add(r);
                if (r.Kind == EffectKind.NearBurnWarning && !redelivered)
                {
                    // 警告を受けた中で、超えたままの公開状態がもう一度届く
                    redelivered = true;
                    output.WorldProperty.Value = Cooking(burnRatio: 0.95f);
                }
            }))
            {
                output.WorldProperty.Value = Cooking(burnRatio: 0.9f);
            }

            Assert.That(redelivered, Is.True);
            Assert.That(received.Count(r => r.Kind == EffectKind.NearBurnWarning), Is.EqualTo(1));
        }

        [Test]
        public void 焦げ警告は鍋に皿の注文があっても料理がなければ出さない()
        {
            // HUD の焦げ警告の表情（W15）と同じく、DishId のない注文は焦げ警告の対象にしない
            var noDish = new OrderState(null, "fry", 0.5f, 120f, 160f, 1800, 0, 1,
                true, 0m, 0, 0.9f, 0, null, true);
            var world = new WorldState(GameStatus.Running, new GameStatistics(0, 0, 0, null, 0), 6000,
                new PotState(new Vec2(6, 3), true, 140f), new FireState(new Vec2(10, 3), 0.8f, 0.8f, 3, false),
                noDish, default, Array.Empty<HazardState>());

            Assert.That(UseCase().IsNearBurn(world), Is.False);
        }

        [Test]
        public void 焦げ警告は初めての購読と購読し直しでは出さない()
        {
            using var output = new FakeGameOutput(Cooking(burnRatio: 0.9f));
            var received = new List<EffectRequest>();
            using (var first = new EffectHandler(output, UseCase()))
            using (first.Effects.Subscribe(received.Add))
            {
                output.Republish();
            }
            // Game Scope を作り直したときと同じく、新しい Handler が超えた状態から始まる
            using (var second = new EffectHandler(output, UseCase()))
            using (second.Effects.Subscribe(received.Add))
            {
                output.Republish();
            }

            Assert.That(received, Is.Empty);
        }

        [Test]
        public void 焦げ警告は次の皿に残らず次の皿で超えたときに改めて出る()
        {
            using var output = new FakeGameOutput(Cooking(burnRatio: 0.5f));
            using var handler = new EffectHandler(output, UseCase());
            var received = new List<EffectRequest>();
            using (handler.Effects.Subscribe(received.Add))
            {
                output.WorldProperty.Value = Cooking(burnRatio: 0.9f);
                // 失敗で鍋が空になる。焦げ割合が残っていても皿がなければ警告しない
                output.WorldProperty.Value = World(false, "fried_rice", 0.6f, 0.9f);
                Assert.That(received.Count(r => r.Kind == EffectKind.NearBurnWarning), Is.EqualTo(1));

                // 空の鍋で超えていない状態に戻るので、すぐ次の皿が超えた状態で届いても改めて出る
                output.WorldProperty.Value = Cooking(burnRatio: 0.9f, dishId: "mapo_tofu");
                Assert.That(received.Count(r => r.Kind == EffectKind.NearBurnWarning), Is.EqualTo(2));

                // 次の皿が超えていない状態から始まる場合は、超えたときに出る
                output.WorldProperty.Value = World(false, "mapo_tofu", 0.6f, 0.9f);
                output.WorldProperty.Value = Cooking(burnRatio: 0f, dishId: "fried_rice");
                output.WorldProperty.Value = Cooking(burnRatio: 0.3f, dishId: "fried_rice");
                Assert.That(received.Count(r => r.Kind == EffectKind.NearBurnWarning), Is.EqualTo(2));

                output.WorldProperty.Value = Cooking(burnRatio: 0.95f, dishId: "fried_rice");
            }

            Assert.That(received.Count(r => r.Kind == EffectKind.NearBurnWarning), Is.EqualTo(3));
        }

        [Test]
        public void 焦げ警告は鍋に皿がなければ焦げ割合が残っていても出さない()
        {
            // 失敗の直後など、HasOrder=false で古い注文の焦げ割合が残っている公開状態
            Assert.That(UseCase().IsNearBurn(World(false, "fried_rice", 0.5f, 0.9f)), Is.False);
        }

        [Test]
        public void 調理ループは条件が成り立つ間だけ要求し一時停止で止め再開で見直す()
        {
            using var output = new FakeGameOutput(World());
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.WorldProperty.Value = Cooking(0.1f);
                // 毎 Tick 開始し直さない
                output.WorldProperty.Value = Cooking(0.2f);
                output.WorldProperty.Value = Cooking(0.3f);
                output.SetStatus(GameStatus.Paused);
                output.SetStatus(GameStatus.Running);
            }

            Assert.That(loop, Is.EqualTo(new[] { false, true, false, true }));
        }

        [Test]
        public void 調理ループは再開時に条件が崩れていれば始めない()
        {
            using var output = new FakeGameOutput(Cooking(0.4f));
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.SetStatus(GameStatus.Paused);
                // 停止中に加熱が止まったことが公開される
                output.WorldProperty.Value = Cooking(0.4f, heating: false, status: GameStatus.Paused);
                output.SetStatus(GameStatus.Running);
            }

            Assert.That(loop, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void 調理ループは完成と加熱の停止と皿がなくなったときに止まる()
        {
            using var output = new FakeGameOutput(Cooking(0.9f));
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                // 進捗がちょうど 1 になった時点で止まる（Progress < 1 の間だけ鳴らす）
                output.WorldProperty.Value = Cooking(1f);
                Assert.That(handler.CookingLoop.CurrentValue, Is.False);
                output.WorldProperty.Value = Cooking(1.05f);
                output.WorldProperty.Value = Cooking(0.5f, dishId: "mapo_tofu");
                output.WorldProperty.Value = Cooking(0.5f, heating: false, dishId: "mapo_tofu");
                output.WorldProperty.Value = Cooking(0.6f, dishId: "mapo_tofu");
                output.WorldProperty.Value = World(false, "mapo_tofu", 0.6f, 0f, true);
                output.SetStatus(GameStatus.Finished);
            }

            Assert.That(loop, Is.EqualTo(new[] { true, false, true, false, true, false }));
        }

        // C02-05・C02-06。サウンド発注書の「調理」: 適温と、仕様書 6.2 の許容幅の中で調理が進んでいる間だけ鳴らす。
        // Heating を手で作らず、本物の Core が公開した状態を流す。鍋は 120℃で、適温からは外れている。
        // 低温側（下限 125℃）は半分の速さなので、加熱済み Tick が増えない端数だけの Tick でも途切れないことを見る
        [TestCase(125f, 180f, 8)]
        [TestCase(20f, 115f, 4)]
        public void 調理ループは適温の外でも許容幅の中で調理が進む間は完成まで途切れず鳴らす(float min, float max, int ticks)
        {
            var simulation = ToleranceSimulation(min, max, new CookingToleranceRule(10f, 0.5m, 10f));
            using var output = new FakeGameOutput(simulation.Current);
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.PublishState(simulation.Step(new InputFrame(new PotInput(default, true),
                    new FireInput(default, 0.5f, 0))).State);
                Assert.That(output.WorldProperty.Value.Pot.HasOrder, Is.True);
                Assert.That(handler.CookingLoop.CurrentValue, Is.False, "受取の Tick はまだ加熱しない");
                for (int i = 1; i <= ticks; i++)
                {
                    output.PublishState(simulation.Step(default).State);
                    var world = output.WorldProperty.Value;
                    Assert.That(world.Pot.Temperature < min || world.Pot.Temperature > max, Is.True, "適温の外で確かめる");
                    Assert.That(world.Order.Progress >= 1f, Is.EqualTo(i == ticks), $"{i} Tick 目の進捗");
                    Assert.That(handler.CookingLoop.CurrentValue, Is.EqualTo(i < ticks), $"{i} Tick 目");
                }
            }

            Assert.That(loop, Is.EqualTo(new[] { false, true, false }));
        }

        // 1工程4 Tick の料理。どの口にも届く鍋と火を重ねて置き、火力 0.5 で鍋が 120℃になる。妨害は出ない
        static GameSimulation ToleranceSimulation(float min, float max, CookingToleranceRule tolerance)
        {
            var difficulty = new DifficultyRule(new[] { new DishWeight("rice", 1, 1) }, 0.75f, 0.25f, 2, 0.3f,
                0, 0, 0, 0, 0, 1, 200, 1, 1, new IceRule(0.5f, 5, 30, 5));
            var dish = new DishRule("rice", 100, 100, new[] { new StepRule("fry", 4, min, max) });
            var stages = new[] { new FlameStageRule(0, false), new FlameStageRule(0.25f, false),
                new FlameStageRule(0.5f, false), new FlameStageRule(0.75f, true) };
            var rules = new GameRules(100, "normal", 10, 10, 1, 1, 20, 220, 5, new[] { dish }, stages, 200, 1, 2,
                0.25m, 2, new BugRule(200, 25, 1), difficulty, 1m, tolerance);
            var small = HitShape.Circle(0.25f);
            return new GameSimulation(rules, new HitShapeSet(small, small, small, small, small, HitShape.Circle(6)),
                new LayoutRule(new[] { new Vec2(0, 0), new Vec2(10, 0), new Vec2(10, 10), new Vec2(0, 10) },
                    new Dictionary<string, Vec2> { [SpawnIds.Pot] = new Vec2(5, 5), [SpawnIds.Fire] = new Vec2(5, 5) },
                    new[] { new Vec2(0, 5), new Vec2(10, 5) }), seed: 0);
        }

        [Test]
        public void 調理ループは加熱中に営業が終わったら止まる()
        {
            // 営業終了では未完了の皿を失敗にしないので、加熱中の皿が鍋に残ったまま Finished になる（D03 §4）
            using var output = new FakeGameOutput(Cooking(0.5f));
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.SetStatus(GameStatus.Finished);
                Assert.That(handler.CookingLoop.CurrentValue, Is.False);
            }

            Assert.That(loop, Is.EqualTo(new[] { true, false }));
        }

        [TestCase(GameStatus.Finished)]
        [TestCase(GameStatus.Paused)]
        public void 調理ループは加熱の始まりと営業中でなくなる遷移が同時に届いても始めない(GameStatus status)
        {
            // 加熱していない Running から、最後の遷移（または一時停止の遷移）で加熱中・未完成の皿のまま
            // 営業中でなくなる。World と Status は同じ遷移の値として World → Status の順に届く（D03 §4）
            using var output = new FakeGameOutput(Cooking(0.5f, heating: false));
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.PublishState(Cooking(0.5f, heating: true, status: status));
            }

            Assert.That(loop, Is.EqualTo(new[] { false }), "営業中でなくなる遷移で調理ループの開始を要求した");
        }

        [Test]
        public void 調理ループは一時停止中に加熱が始まっていれば再開で1回始める()
        {
            // 加熱していない Running から、一時停止の遷移で加熱あり・未完成の皿になる。
            // 再開の遷移で条件を見直して開始を1回だけ要求し、同じ状態の再通知では開始し直さない
            using var output = new FakeGameOutput(Cooking(0.5f, heating: false));
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.PublishState(Cooking(0.5f, heating: true, status: GameStatus.Paused));
                Assert.That(handler.CookingLoop.CurrentValue, Is.False, "一時停止中に調理ループを始めた");
                output.PublishState(Cooking(0.5f, heating: true, status: GameStatus.Running));
                output.Republish();
            }

            Assert.That(loop, Is.EqualTo(new[] { false, true }));
        }

        [Test]
        public void 調理ループは一時停止中に作り直したHandlerでは始めず再開で始める()
        {
            // 停止中に Game Scope を作り直すと、加熱中・未完成の皿がある Paused の World から Handler が作られる
            // （presentation.md W18-03、D04 §6「再開時は条件を再評価する」）
            using var output = new FakeGameOutput(Cooking(0.5f, status: GameStatus.Paused));
            using var handler = new EffectHandler(output, UseCase());
            Assert.That(handler.CookingLoop.CurrentValue, Is.False, "一時停止中に作った Handler で調理ループを始めた");
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.PublishState(Cooking(0.5f));
                output.Republish();
            }

            Assert.That(loop, Is.EqualTo(new[] { false, true }));
        }

        [Test]
        public void 調理ループは営業終了後に作ったHandlerでは始めない()
        {
            // 営業終了では未完了の皿が鍋に残ったまま Finished になる（D03 §4）
            using var output = new FakeGameOutput(Cooking(0.5f, status: GameStatus.Finished));
            using var handler = new EffectHandler(output, UseCase());
            var loop = new List<bool>();
            using (handler.CookingLoop.Subscribe(loop.Add))
            {
                output.Republish();
            }

            Assert.That(loop, Is.EqualTo(new[] { false }), "営業終了後に作った Handler で調理ループを始めた");
        }

        [Test]
        // テストから新しい事象型は作れないので、null だけを確かめる。足し忘れは「Coreの事象型がすべて対応表にある」で確かめる
        public void 事象がnullなら要求にしない()
        {
            Assert.That(UseCase().Translate(null), Is.Empty);
        }

        [Test]
        public void RegisterTypeIIIで演出のHandlerを解決できる()
        {
            using var output = new FakeGameOutput(Cooking());
            using var settings = new NullSettingsScreen();
            var builder = new ContainerBuilder();
            builder.RegisterInstance(Catalog());
            builder.RegisterInstance<IGameOutput>(output);
            // 同じ登録メソッドで HUD（W15）も登録されるので、その依存も置く
            builder.RegisterInstance<IGameControl>(new NullGameControl());
            builder.RegisterInstance<ISettingsScreen>(settings);
            builder.RegisterTypeIII();

            using (var container = builder.Build())
            {
                var root = container.Resolve<IEffectHandler>();
                Assert.That(root.CookingLoop.CurrentValue, Is.True);
                // 同じ Scope の中では同じインスタンスを返す（Transient ではない）
                Assert.That(container.Resolve<IEffectHandler>(), Is.SameAs(root));
                // Game Scope ごとに作り直す（Scoped）。子の Scope では別のインスタンスになる
                var childCompleted = false;
                IDisposable childSubscription;
                using (var child = container.CreateScope(_ => { }))
                {
                    var handler = child.Resolve<IEffectHandler>();
                    Assert.That(handler, Is.Not.SameAs(root));
                    // W18 は OnCompleted を合図に調理音を止める。Scope の破棄で Handler が破棄されることを確かめる
                    // 子の Scope より長く持ち、Scope の破棄で OnCompleted が届くのを待つ
                    childSubscription = handler.CookingLoop.Subscribe(_ => { }, _ => childCompleted = true);
                    Assert.That(childCompleted, Is.False);
                }
                Assert.That(childCompleted, Is.True, "子の Scope を破棄しても EffectHandler が破棄されなかった");
                childSubscription.Dispose();
            }
        }

        sealed class NullGameControl : IGameControl
        {
            public void Request(ControlRequest request) { }
            public void Exit() { }
        }

        sealed class NullSettingsScreen : ISettingsScreen, IDisposable
        {
            readonly ReactiveProperty<bool> isOpen = new ReactiveProperty<bool>(false);

            public void Open() { }
            public ReadOnlyReactiveProperty<bool> IsOpen => isOpen;
            public void Dispose() => isOpen.Dispose();
        }

        // テスト用の IGameOutput。本物と同じく World → Status → Events の順で配信する。
        // EffectHandler は Status の流れを購読しない（営業状態は World.Status で見る）が、
        // 本物と同じ World → Status の順を保つために、PublishState・SetStatus では Status も流している。
        // WorldProperty に直接入れるテストでは、この Status は World.Status とずれたままになる
        sealed class FakeGameOutput : IGameOutput, IDisposable
        {
            public readonly ReactiveProperty<WorldState> WorldProperty;
            readonly ReactiveProperty<GameStatus> status;
            readonly Subject<GameEvent> events = new Subject<GameEvent>();

            public FakeGameOutput(WorldState initial)
            {
                WorldProperty = new ReactiveProperty<WorldState>(initial);
                status = new ReactiveProperty<GameStatus>(initial.Status);
            }

            public ReadOnlyReactiveProperty<WorldState> World => WorldProperty;
            public ReadOnlyReactiveProperty<GameStatus> Status => status;
            public Observable<GameEvent> Events => events;

            public void Publish(params GameEvent[] gameEvents)
            {
                foreach (var gameEvent in gameEvents)
                {
                    events.OnNext(gameEvent);
                }
            }

            // 同じ内容の公開状態を、新しいインスタンスとして再配信する
            public void Republish()
            {
                var current = WorldProperty.Value;
                WorldProperty.Value = new WorldState(current.Status, current.Statistics, current.RemainingTicks,
                    current.Pot, current.Fire, current.Order, current.Customer, current.Hazards);
            }

            // Type II の GameOutput.Publish（Assets/Program/Game/TypeII/GameOutput.cs、main）と
            // StubGameOutput.Publish（Assets/Program/CompositionRoot/Stubs/StubGameOutput.cs）と同じく、
            // World を流してから World.Status を流す
            public void PublishState(WorldState state)
            {
                WorldProperty.Value = state;
                status.Value = state.Status;
            }

            public void SetStatus(GameStatus value)
            {
                var current = WorldProperty.Value;
                WorldProperty.Value = new WorldState(value, current.Statistics, current.RemainingTicks, current.Pot,
                    current.Fire, current.Order, current.Customer, current.Hazards);
                status.Value = value;
            }

            public void Dispose()
            {
                WorldProperty.Dispose();
                status.Dispose();
                events.Dispose();
            }
        }
    }
}
