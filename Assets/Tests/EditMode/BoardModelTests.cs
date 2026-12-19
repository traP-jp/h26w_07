using System;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;

namespace Hackathon26Win07.Tests.EditMode
{
    // W13：公開状態から盤面の表示一覧を作る（Type III・盤面 Model）。
    // 配置は D09 2章の検証用の値（幅12・奥行き6、左右に3口ずつ。前半が受け取り口、後半が納品口）。
    public sealed class BoardModelTests
    {
        static readonly Vec2[] Ports =
        {
            new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1),
            new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1),
        };

        static readonly Vec2 PotAt = new Vec2(5, 3);
        static readonly Vec2 FireAt = new Vec2(7, 3);

        const float NearBurnSmokeThreshold = 0.8f;
        const float WarningOpacity = 0.5f;
        const float BugWarningOpacity = 0.4f;
        const float DropSeconds = 0.5f;
        const float DropElevation = 3f;

        FakeGameOutput _output;

        [SetUp]
        public void SetUp()
        {
            _output = new FakeGameOutput(World());
        }

        [TearDown]
        public void TearDown()
        {
            _output.Dispose();
        }

        [Test, Description("W13-01")]
        public void W13_01_虫の集合が変わると一覧も追従し_消えた虫は含まれない()
        {
            _output.Publish(World(hazards: new[] { Bug(1, 2, 2), Bug(2, 4, 4) }));
            using var handler = CreateHandler();

            _output.Publish(World(hazards: new[] { Bug(2, 4.5f, 4), Bug(3, 9, 1) }));

            var hazards = handler.Board.CurrentValue.Hazards;
            Assert.That(hazards.Select(h => h.Id), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(hazards[0].Item.Position.X, Is.EqualTo(4.5f), "2 の移動を反映する");
            Assert.That(hazards[1].Item.SlotId, Is.EqualTo("hazard.bug"));
            Assert.That(hazards[1].Kind, Is.EqualTo(HazardKinds.Bug));
            Assert.That(hazards[1].Falling, Is.Null);

            // 同じ状態をもう一度受けても ID は重複しない
            _output.Publish(World(hazards: new[] { Bug(2, 4.5f, 4), Bug(3, 9, 1) }));
            Assert.That(handler.Board.CurrentValue.Hazards.Select(h => h.Id), Is.EqualTo(new[] { 2, 3 }));
        }

        [Test, Description("W13-02")]
        public void W13_02_料理の表示は食材から調理中と完成を経て納品後に消え_指定口は注文に追従する()
        {
            using var handler = CreateHandler();

            // 注文が決まり、食材はまだ届いていない：食材なし、強調なし
            _output.Publish(World(order: Order("fried_rice", 0f, pickup: 1, delivery: 3, arrived: false)));
            Assert.That(Board(handler).Ingredients, Is.Null);
            Assert.That(HighlightedPorts(handler), Is.Empty);

            // 食材が届いた：受け取り口（左中央）に食材、受け取り口と納品口（右奥）を強調。鍋はまだ空
            _output.Publish(World(order: Order("fried_rice", 0f, pickup: 1, delivery: 3)));
            Assert.That(Board(handler).Ingredients?.SlotId, Is.EqualTo("dish.fried_rice.ingredients"));
            Assert.That(Board(handler).Ingredients?.Position, Is.EqualTo(Ports[1]));
            Assert.That(Board(handler).Dish, Is.Null);
            Assert.That(HighlightedPorts(handler), Is.EqualTo(new[] { 1, 3 }));

            // 受け取った：食材は消え、鍋の位置に調理中の料理
            _output.Publish(World(order: Order("fried_rice", 0.4f, pickup: 1, delivery: 3), potHasOrder: true));
            Assert.That(Board(handler).Ingredients, Is.Null);
            Assert.That(Board(handler).Dish?.SlotId, Is.EqualTo("dish.fried_rice.cooking"));
            Assert.That(Board(handler).Dish?.Position, Is.EqualTo(PotAt));
            Assert.That(HighlightedPorts(handler), Is.EqualTo(new[] { 3 }));

            Assert.That(Board(handler).Ports.Any(port => port.CompletedDish), Is.False);

            // 完成（100%）と、加熱しすぎ（100% 超）はどちらも完成の絵
            _output.Publish(World(order: Order("fried_rice", 1f, pickup: 1, delivery: 3), potHasOrder: true));
            Assert.That(Board(handler).Dish?.SlotId, Is.EqualTo("dish.fried_rice.done"));
            Assert.That(Board(handler).Ports.Count(port => port.CompletedDish), Is.EqualTo(1));
            Assert.That(Board(handler).Ports[3].CompletedDish, Is.True);
            _output.Publish(World(order: Order("fried_rice", 1.2f, pickup: 1, delivery: 3), potHasOrder: true));
            Assert.That(Board(handler).Dish?.SlotId, Is.EqualTo("dish.fried_rice.done"));
            Assert.That(Board(handler).Ports.Count(port => port.CompletedDish), Is.EqualTo(1));
            Assert.That(Board(handler).Ports[3].CompletedDish, Is.True);

            // 納品して客が反応している：鍋は空、強調なし。次の注文が決まっていても反応中は出さない
            _output.Publish(World(
                order: Order("mapo_tofu", 0f, pickup: 0, delivery: 5),
                customer: new CustomerState("customer", ReactionIds.Success, 60)));
            Assert.That(Board(handler).Dish, Is.Null);
            Assert.That(Board(handler).Ingredients, Is.Null);
            Assert.That(HighlightedPorts(handler), Is.Empty);

            // 次の食材が届くまでは矢印を戻さない。
            _output.Publish(World(order: Order("mapo_tofu", 0f, pickup: 0, delivery: 5, arrived: false)));
            Assert.That(HighlightedPorts(handler), Is.Empty);

            // 次の注文：指定口が新しい注文に追従する
            _output.Publish(World(order: Order("mapo_tofu", 0f, pickup: 0, delivery: 5)));
            Assert.That(HighlightedPorts(handler), Is.EqualTo(new[] { 0, 5 }));
            Assert.That(Board(handler).Ingredients?.Position, Is.EqualTo(Ports[0]));
        }

        [Test, Description("W13-03")]
        public void W13_03_予告がある状態から購読を始めても予告の地点と種類がすぐにそろう()
        {
            // 落ちるまで 2 秒ある（DropSeconds より前）ので、落下物はまだなく、予告の絵だけが出る。氷は帯、油は円の絵（W54）
            _output.Publish(World(hazards: new[]
            {
                new HazardState(7, HazardKinds.Ice, new Vec2(3, 2), HazardStates.Warning, Ticks(2f)),
                new HazardState(8, HazardKinds.Oil, new Vec2(8, 4), HazardStates.Warning, Ticks(2f)),
            }));

            using var handler = CreateHandler();

            var hazards = Board(handler).Hazards;
            Assert.That(hazards.Select(h => h.Id), Is.EqualTo(new[] { 7, 8 }));
            Assert.That(hazards.Select(h => h.Item.SlotId), Is.EqualTo(new[] { "hazard.warning.band", "hazard.warning" }));
            Assert.That(hazards.Select(h => h.Item.Opacity), Is.EqualTo(new[] { WarningOpacity, WarningOpacity }));
            Assert.That(hazards.Select(h => h.Falling.HasValue), Is.All.False, "落ちるまで 2 秒あるので、まだ落ちてこない");
            // 初回の通知だけで、予告地点と種類の両方が読み取れる
            Assert.That(hazards.Select(h => h.Kind), Is.EqualTo(new[] { HazardKinds.Ice, HazardKinds.Oil }));
            Assert.That(hazards.Select(h => h.Item.Position), Is.EqualTo(new[] { new Vec2(3, 2), new Vec2(8, 4) }));
            // 過去の事象列に依存しない：事象の購読を始めない
            Assert.That(_output.EventSubscriptions, Is.EqualTo(0));
        }

        [Test, Description("W13-04")]
        public void W13_04_炎は公開された段階の絵になり_弱体の間だけ弱体の絵を重ね_鍋だけの冷却では変わらない()
        {
            // 炎の段階の境界の判定は Core が行う（W42-B-01）。表示は公開された段階をそのまま使う（D05-4）
            using var handler = CreateHandler();
            for (var stage = 0; stage <= 3; stage++)
            {
                _output.Publish(World(fire: new FireState(FireAt, 1f, stage / 3f, stage, false)));
                Assert.That(Board(handler).Fire.SlotId, Is.EqualTo($"kitchen.fire.{stage}"));
                Assert.That(Board(handler).Fire.OverlaySlotId, Is.Null);
                Assert.That(Board(handler).FireChilled, Is.False);
            }

            // 設定は最大のまま、氷で実効だけが最大段階を下回った：段階が下がり、弱体の絵を重ねる
            _output.Publish(World(fire: new FireState(FireAt, 1f, 0.5f, 2, true)));
            Assert.That(Board(handler).Fire.SlotId, Is.EqualTo("kitchen.fire.2"));
            Assert.That(Board(handler).Fire.OverlaySlotId, Is.EqualTo("effect.chill"));
            Assert.That(Board(handler).FireChilled, Is.True);

            // 解除で元に戻る
            _output.Publish(World(fire: new FireState(FireAt, 1f, 1f, 3, false)));
            Assert.That(Board(handler).Fire.SlotId, Is.EqualTo("kitchen.fire.3"));
            Assert.That(Board(handler).Fire.OverlaySlotId, Is.Null);
            Assert.That(Board(handler).FireChilled, Is.False);

            // 鍋だけが冷えた（鍋の温度が下がっただけ）：炎は変わらない
            _output.Publish(World(fire: new FireState(FireAt, 1f, 1f, 3, false), potTemperature: 5f));
            Assert.That(Board(handler).Fire.SlotId, Is.EqualTo("kitchen.fire.3"));
            Assert.That(Board(handler).Fire.OverlaySlotId, Is.Null);
        }

        [TestCase(0.5f, 0.2f, false, TestName = "W13_05_通常では煙を出さない")]
        [TestCase(OvercookGraceFixture.OneTickBeforeGrace, 0.2f, false, TestName = "W13_05_加熱しすぎの境目の1Tick前では煙を出さない")]
        [TestCase(OvercookGraceFixture.AtGrace, 0.2f, false, TestName = "W13_05_加熱しすぎの境目ちょうどでは煙を出さない")]
        [TestCase(OvercookGraceFixture.OneTickAfterGrace, 0.2f, true, TestName = "W13_05_加熱しすぎの境目の次のTickでは煙を出す")]
        [TestCase(1.05f, 0.85f, true, TestName = "W13_05_焦げ間近なら加熱しすぎの境目の手前でも煙を出す")]
        [TestCase(1.2f, 0.2f, true, TestName = "W13_05_加熱しすぎでは料理に煙を出す")]
        [TestCase(0.5f, 0.85f, true, TestName = "W13_05_焦げ間近では料理に煙を出す")]
        [TestCase(0.5f, NearBurnSmokeThreshold, false, TestName = "W13_05_焦げの割合がしきい値ちょうどでは煙を出さない")]
        [TestCase(1f, 0.2f, false, TestName = "W13_05_ちょうど100パーセントでは煙を出さない")]
        public void W13_05_煙(float progress, float burnRatio, bool smoking)
        {
            using var handler = CreateHandler();

            _output.Publish(World(order: Order("fried_rice", progress, 1, 3, burnRatio: burnRatio), potHasOrder: true));

            Assert.That(Board(handler).Dish?.OverlaySlotId, Is.EqualTo(smoking ? "effect.smoke" : null));
        }

        // gracePct を書かない読み込み（既定の 100）では、仕様書どおり 100% を超えたら煙を出す
        [TestCase(1f, false, TestName = "W13_05_既定ではちょうど100パーセントで煙を出さない")]
        [TestCase(1.001f, true, TestName = "W13_05_既定では100パーセントを超えたら煙を出す")]
        public void W13_05_gracePctを書かない読み込みでは100パーセントを超えたら煙を出す(float progress, bool smoking)
        {
            var catalog = Catalog(new PresentationRules(0.9f, 0.7f, NearBurnSmokeThreshold, 0.5f, "#ABCDEF",
                WarningOpacity, DropSeconds, DropElevation, 0, 0, OvercookGraceFixture.ThresholdFromGracePct(null)));
            using var handler = new BoardHandler(_output, new BoardUseCase(Layout(), catalog));

            _output.Publish(World(order: Order("fried_rice", progress, 1, 3, burnRatio: 0.2f), potHasOrder: true));

            Assert.That(Board(handler).Dish?.OverlaySlotId, Is.EqualTo(smoking ? "effect.smoke" : null));
        }

        [Test, Description("W13-05")]
        public void W13_05_次の皿には煙を残さない()
        {
            using var handler = CreateHandler();
            _output.Publish(World(order: Order("fried_rice", 1.2f, 1, 3, burnRatio: 0.9f), potHasOrder: true));
            Assert.That(Board(handler).Dish?.OverlaySlotId, Is.EqualTo("effect.smoke"));

            // 次の皿を受け取った：Core は焦げの割合と進捗を新しい皿の値で公開する
            _output.Publish(World(order: Order("mapo_tofu", 0f, 0, 5), potHasOrder: true));
            Assert.That(Board(handler).Dish?.SlotId, Is.EqualTo("dish.mapo_tofu.cooking"));
            Assert.That(Board(handler).Dish?.OverlaySlotId, Is.Null);
        }

        [TestCase(HazardKinds.Ice, 0.6f, null)]
        [TestCase(HazardKinds.Ice, 0.5f, DropElevation)]
        [TestCase(HazardKinds.Ice, 0.25f, DropElevation / 2f)]
        [TestCase(HazardKinds.Ice, 0f, 0f)]
        [TestCase(HazardKinds.Oil, 0.6f, null)]
        [TestCase(HazardKinds.Oil, 0.25f, DropElevation / 2f)]
        public void 落下物は落ちる前のDropSeconds秒の間_高い所から予告地点へ下りてくる(string kind, float remainingSeconds, float? elevation)
        {
            _output.Publish(World(hazards: new[]
            {
                new HazardState(4, kind, new Vec2(6, 3), HazardStates.Warning, Ticks(remainingSeconds)),
            }));
            using var handler = CreateHandler();

            var falling = Board(handler).Hazards[0].Falling;
            if (elevation == null)
            {
                Assert.That(falling, Is.Null);
                return;
            }
            Assert.That(falling?.Elevation, Is.EqualTo(elevation.Value).Within(1e-5f));
            Assert.That(falling?.SlotId, Is.EqualTo("hazard." + kind));
            Assert.That(falling?.Position, Is.EqualTo(new Vec2(6, 3)));
            Assert.That(falling?.Opacity, Is.EqualTo(1f));
        }

        [TestCase(2f)]
        [TestCase(0.25f)]
        [TestCase(0f)]
        [Description("W13-03")]
        public void W52_虫の予告は薄い虫の絵だけで_斜線も落下中の絵も出さない(float remainingSeconds)
        {
            _output.Publish(World(hazards: new[] { BugWarning(5, 6, 3, remainingSeconds) }));
            using var handler = CreateHandler();

            var hazard = Board(handler).Hazards.Single();
            Assert.That((hazard.Id, hazard.Kind), Is.EqualTo((5, HazardKinds.Bug)));
            Assert.That(hazard.Item.SlotId, Is.EqualTo("hazard.bug"));
            Assert.That(hazard.Item.Opacity, Is.EqualTo(BugWarningOpacity));
            Assert.That(hazard.Item.Position, Is.EqualTo(new Vec2(6, 3)));
            Assert.That(hazard.Item.Elevation, Is.Zero);
            Assert.That(hazard.Item.OverlaySlotId, Is.Null);
            Assert.That(hazard.Falling, Is.Null);
        }

        [Test, Description("W13-03")]
        public void W52_虫の予告と落下の予告が並んでも_それぞれの絵と不透明度になる()
        {
            _output.Publish(World(hazards: new[]
            {
                BugWarning(1, 2, 2, 0.25f),
                new HazardState(2, HazardKinds.Ice, new Vec2(6, 3), HazardStates.Warning, Ticks(0.25f)),
                Bug(3, 9, 1),
            }));
            using var handler = CreateHandler();

            var hazards = Board(handler).Hazards;
            Assert.That(hazards.Select(h => h.Id), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(hazards.Select(h => h.Item.SlotId), Is.EqualTo(new[] { "hazard.bug", "hazard.warning.band", "hazard.bug" }));
            Assert.That(hazards.Select(h => h.Item.Opacity), Is.EqualTo(new[] { BugWarningOpacity, WarningOpacity, 1f }));
            Assert.That(hazards.Select(h => h.Falling?.SlotId), Is.EqualTo(new[] { null, "hazard.ice", null }));
        }

        [Test]
        public void 鍋と火と受け渡し口は配置と公開状態の位置に置く()
        {
            using var handler = CreateHandler();

            var board = Board(handler);
            Assert.That(board.Pot.SlotId, Is.EqualTo("kitchen.pot"));
            Assert.That(board.Pot.Position, Is.EqualTo(PotAt));
            Assert.That(board.Fire.Position, Is.EqualTo(FireAt));
            Assert.That(board.Ports.Select(p => p.Position), Is.EqualTo(Ports));
            Assert.That(board.Ports.Select(p => p.SlotId).Distinct(), Is.EqualTo(new[] { "field.port" }));
            Assert.That(board.Ports.Any(p => p.IsHighlighted), Is.False);
        }

        [Test]
        public void 表示の決まっていない妨害の種類は誤りにする()
        {
            var useCase = new BoardUseCase(Layout(), Catalog());

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                useCase.Build(World(hazards: new[] { new HazardState(1, "meteor", new Vec2(1, 1), HazardStates.Moving) })));
        }

        [Test]
        public void 破棄したあとは配信を受けても一覧を届けない()
        {
            using var handler = CreateHandler();
            var received = new List<BoardDisplay>();
            using (handler.Board.Subscribe(received.Add))
            {
                handler.Dispose();
                var countAtDispose = received.Count;

                _output.Publish(World(hazards: new[] { Bug(1, 1, 1) }));

                Assert.That(received.Count, Is.EqualTo(countAtDispose));
            }
        }

        BoardHandler CreateHandler() => new BoardHandler(_output, new BoardUseCase(Layout(), Catalog()));

        static BoardDisplay Board(BoardHandler handler) => handler.Board.CurrentValue;

        static int[] HighlightedPorts(BoardHandler handler)
        {
            return Board(handler).Ports
                .Select((port, index) => (port, index))
                .Where(p => p.port.IsHighlighted)
                .Select(p => p.index)
                .ToArray();
        }

        static long Ticks(float seconds) => (long)Math.Round(seconds * GameRules.TicksPerSecond);

        static LayoutRule Layout()
        {
            return new LayoutRule(
                new[] { new Vec2(0.5f, 0.5f), new Vec2(11.5f, 0.5f), new Vec2(11.5f, 5.5f), new Vec2(0.5f, 5.5f) },
                new Dictionary<string, Vec2> { [SpawnIds.Pot] = PotAt, [SpawnIds.Fire] = FireAt },
                Ports);
        }

        static PresentationCatalog Catalog() => Catalog(
            new PresentationRules(0.9f, 0.7f, NearBurnSmokeThreshold, 0.5f, "#ABCDEF", WarningOpacity,
                DropSeconds, DropElevation, 0, 0, OvercookGraceFixture.GraceThreshold,
                bugWarningOpacity: BugWarningOpacity));

        static PresentationCatalog Catalog(PresentationRules presentation)
        {
            return new PresentationCatalog(
                new StageVisualRule(new GameRules(1, "none", 12, 6), new Vector2F(-6, -3), new Vector2F(6, -3),
                    new Vector2F(4, 2), new Vector2F(-4, 2), new Vec2(6, 3), 0.35f, 3),
                presentation,
                new Dictionary<string, SlotVisual>(),
                new Dictionary<string, string>(),
                new Dictionary<string, string>(),
                new Dictionary<string, IReadOnlyList<string>>());
        }

        static WorldState World(
            OrderState order = default,
            bool potHasOrder = false,
            float potTemperature = 20f,
            FireState? fire = null,
            CustomerState customer = default,
            IEnumerable<HazardState> hazards = null)
        {
            return new WorldState(
                GameStatus.Running,
                new GameStatistics(0, 0, 0, null, 0),
                600,
                new PotState(PotAt, potHasOrder, potTemperature),
                fire ?? new FireState(FireAt, 0.5f, 0.5f, 1, false),
                order,
                customer,
                hazards ?? Array.Empty<HazardState>());
        }

        static OrderState Order(string dishId, float progress, int pickup, int delivery,
            bool arrived = true, float burnRatio = 0f)
        {
            return new OrderState(dishId, "fry", progress, 120f, 160f, 600, pickup, delivery,
                arrived, 0m, 0, burnRatio, 0, new[] { new StepState("fry", HeatLevel.Mid, progress) }, false);
        }

        static HazardState Bug(int id, float x, float z)
        {
            return new HazardState(id, HazardKinds.Bug, new Vec2(x, z), HazardStates.Moving, 300);
        }

        static HazardState BugWarning(int id, float x, float z, float remainingSeconds)
        {
            return new HazardState(id, HazardKinds.Bug, new Vec2(x, z), HazardStates.Warning, Ticks(remainingSeconds));
        }

        // IGameOutput の代役。Events の購読回数を数える
        sealed class FakeGameOutput : IGameOutput, IDisposable
        {
            readonly ReactiveProperty<WorldState> _world;
            readonly ReactiveProperty<GameStatus> _status = new ReactiveProperty<GameStatus>(GameStatus.Running);

            public FakeGameOutput(WorldState initial)
            {
                _world = new ReactiveProperty<WorldState>(initial);
                Events = Observable.Defer(() =>
                {
                    EventSubscriptions++;
                    return Observable.Never<GameEvent>();
                });
            }

            public ReadOnlyReactiveProperty<WorldState> World => _world;
            public ReadOnlyReactiveProperty<GameStatus> Status => _status;
            public Observable<GameEvent> Events { get; }

            public int EventSubscriptions { get; private set; }

            public void Publish(WorldState world) => _world.Value = world;

            public void Dispose()
            {
                _status.Dispose();
                _world.Dispose();
            }
        }
    }
}
