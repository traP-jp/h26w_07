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
    // W15 Type III・HUD Model（design/package-tests/presentation.md の W15-01〜05、#123 の鍋側の表情）
    public sealed class HudModelTests
    {
        const float NearBurn = 0.8f;
        const float BurnMark = 0.75f;
        const float ThermoMin = 20f;
        const float ThermoMax = 260f;

        static PresentationCatalog Catalog() => Catalog(
            new PresentationRules(0.9f, 0.7f, NearBurn, 0.5f, "#AADDFF", 0.5f, 1, 2, ThermoMin, ThermoMax,
                OvercookGraceFixture.GraceThreshold));

        static PresentationCatalog Catalog(PresentationRules presentation)
        {
            var rules = new GameRules(180 * GameRules.TicksPerSecond, "none", 16, 6);
            return new PresentationCatalog(
                new StageVisualRule(rules, new Vector2F(0, 0), new Vector2F(16, 0), new Vector2F(13.6f, 3.6f),
                    new Vector2F(2.4f, 3.6f), new Vec2(8, 3), 0.35f, 3),
                presentation,
                new Dictionary<string, SlotVisual>(),
                new Dictionary<string, string>
                {
                    ["fried_rice"] = "炒飯",
                    ["fried_rice.fry"] = "炒める",
                    ["fried_rice.finish"] = "仕上げ",
                    ["mapo_tofu"] = "麻婆豆腐",
                },
                new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<string>>(),
                BurnMark);
        }

        static HudUseCase UseCase() => new HudUseCase(Catalog());

        static WorldState World(PotState pot = default, FireState fire = default, OrderState order = default,
            CustomerState customer = default, GameStatus status = GameStatus.Running, int score = 0,
            long remainingTicks = 6000, long openingTicks = 0)
        {
            return new WorldState(status, new GameStatistics(score, 0, 0, null, 0), remainingTicks,
                pot, fire, order, customer, Array.Empty<HazardState>(), openingTicks: openingTicks);
        }

        static PotState Pot(bool hasOrder, float temperature = 25f) => new PotState(new Vec2(6, 3), hasOrder, temperature);

        static FireState Fire(float power, float effective, int stage = 0, bool chilled = false) =>
            new FireState(new Vec2(10, 3), power, effective, stage, chilled);

        static OrderState Order(string dishId, int stepIndex, float[] stepProgress, float progress = 0f,
            float min = 120f, float max = 160f, long remainingTicks = 1800, bool arrived = true,
            float burnRatio = 0f, bool heating = false, int bugs = 0)
        {
            var stepIds = new[] { "fry", "finish" };
            var heats = new[] { HeatLevel.High, HeatLevel.Mid };
            var steps = stepProgress.Select((p, i) => new StepState(stepIds[i], heats[i], p)).ToArray();
            return new OrderState(dishId, stepIds[stepIndex], progress, min, max, remainingTicks, 0, 1,
                arrived, 0m, bugs, burnRatio, stepIndex, steps, heating);
        }

        [Test]
        public void W15_01_実効火力だけが戻り設定火力と温度は受け取った値のまま()
        {
            var useCase = UseCase();

            var weakened = useCase.Build(World(pot: Pot(true, 137.25f), fire: Fire(0.8f, 0.4f, 1, true)));
            var restored = useCase.Build(World(pot: Pot(true, 151.5f), fire: Fire(0.8f, 0.8f, 3, false)));

            Assert.That(weakened.SetPower, Is.EqualTo(0.8f));
            Assert.That(restored.SetPower, Is.EqualTo(0.8f));
            Assert.That(weakened.EffectivePower, Is.EqualTo(0.4f));
            Assert.That(restored.EffectivePower, Is.EqualTo(0.8f));
            Assert.That(weakened.Temperature, Is.EqualTo(137.25f));
            Assert.That(restored.Temperature, Is.EqualTo(151.5f));
        }

        [Test]
        public void W15_01_Handlerは公開状態が届くたびに表示値を置き換える()
        {
            using var output = new FakeGameOutput(World(fire: Fire(0.8f, 0.4f, 1, true)));
            using var settings = new FakeSettingsScreen();
            using (var handler = new HudHandler(output, UseCase(), new FakeGameControl(), settings))
            {
                Assert.That(handler.Hud.CurrentValue.EffectivePower, Is.EqualTo(0.4f));

                output.WorldProperty.Value = World(fire: Fire(0.8f, 0.8f, 3, false));

                Assert.That(handler.Hud.CurrentValue.SetPower, Is.EqualTo(0.8f));
                Assert.That(handler.Hud.CurrentValue.EffectivePower, Is.EqualTo(0.8f));
            }
        }

        [Test, Category("W56"), Description("W56-24")]
        public void W56_開店前の間だけ開店前の印が付き_到着と受け取り口はそのまま写す()
        {
            var useCase = UseCase();
            var order = Order("fried_rice", 0, new[] { 0f, 0f }, arrived: true);

            var before = useCase.Build(World(pot: Pot(false), order: order, openingTicks: 1));
            var opened = useCase.Build(World(pot: Pot(false), order: order, openingTicks: 0));

            Assert.That(before.BeforeOpening, Is.True);
            Assert.That(opened.BeforeOpening, Is.False);
            Assert.That(before.PortsHighlighted, Is.True);
            Assert.That(before.Card, Is.Not.Null);
            Assert.That(before.Card.DishRemainingTicks, Is.Null, "受け取るまで残り時間を出さない");
        }

        [Test]
        public void W15_02_工程が替わると適温帯と強調行が同じ表示値で替わる()
        {
            var useCase = UseCase();

            var first = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 0, new[] { 0.9f, 0f }, 0.27f, 120f, 160f)));
            var second = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 1, new[] { 1f, 0f }, 0.3f, 180f, 220f)));

            Assert.That(first.TargetMinTemperature, Is.EqualTo(120f));
            Assert.That(first.TargetMaxTemperature, Is.EqualTo(160f));
            Assert.That(first.Card.CurrentRow, Is.EqualTo(0));
            Assert.That(second.TargetMinTemperature, Is.EqualTo(180f));
            Assert.That(second.TargetMaxTemperature, Is.EqualTo(220f));
            Assert.That(second.Card.CurrentRow, Is.EqualTo(1));
            Assert.That(second.Card.Rows[1].IsCurrent, Is.True);
            Assert.That(second.Card.Rows[0].IsCurrent, Is.False);
            Assert.That(second.Card.Rows[1].Name, Is.EqualTo("仕上げ"));
            Assert.That(second.Card.Rows[1].Heat, Is.EqualTo(HeatLevel.Mid));
        }

        [TestCase(DishFailureReason.Burn, PotFace.Burnt)]
        [TestCase(DishFailureReason.Overcook, PotFace.Burnt)]
        [TestCase(DishFailureReason.Oil, PotFace.Burnt)]
        [TestCase(DishFailureReason.TimeUp, PotFace.Normal)]
        [TestCase(DishFailureReason.ZeroScore, PotFace.Normal)]
        public void 失敗の反応中だけ最新の表情を再購読できる(DishFailureReason reason, PotFace expected)
        {
            using var output = new FakeGameOutput(World(pot: Pot(false),
                customer: new CustomerState("c1", ReactionIds.Angry, 60, null)));
            using var settings = new FakeSettingsScreen();
            using var handler = new HudHandler(output, UseCase(), new FakeGameControl(), settings);
            output.Publish(new DishFailed(8, "rice", default, reason));
            output.SetStatus(GameStatus.Paused);
            var face = PotFace.Completed;
            using var sub = handler.Hud.Subscribe(hud => face = hud.Face);
            Assert.That(face, Is.EqualTo(expected));
            output.WorldProperty.Value = World(pot: Pot(false));
            Assert.That(face, Is.EqualTo(PotFace.Normal));
        }

        [Test]
        public void W15_02_注文が交代すると前の料理名と残り時間と反応が残らない()
        {
            var useCase = UseCase();

            var cooking = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 0, new[] { 0.5f, 0f }, remainingTicks: 300)));
            var reacting = useCase.Build(World(pot: Pot(false),
                order: Order("fried_rice", 0, new[] { 0f, 0f }, 0f, remainingTicks: 0),
                customer: new CustomerState("c1", ReactionIds.Success, 60, 0.9f)));
            // 反応が終わった客の Quality が残っていても、反応がなければ出さない
            var next = useCase.Build(World(pot: Pot(false),
                order: Order("mapo_tofu", 0, new[] { 0f, 0f }, remainingTicks: 2400, arrived: false),
                customer: new CustomerState("c1", null, 0, 0.5f)));

            Assert.That(cooking.Card.DishName, Is.EqualTo("炒飯"));
            Assert.That(cooking.Card.DishRemainingTicks, Is.EqualTo(300));
            Assert.That(reacting.ReactionId, Is.EqualTo(ReactionIds.Success));
            Assert.That(reacting.ReactionQuality, Is.EqualTo(0.9f));
            Assert.That(reacting.Face, Is.EqualTo(PotFace.Completed));
            var angry = useCase.Build(World(pot: Pot(false),
                order: Order("fried_rice", 0, new[] { 0f, 0f }, 0f, remainingTicks: 0),
                customer: new CustomerState("c1", ReactionIds.Angry, 60, null)));
            Assert.That(angry.Face, Is.EqualTo(PotFace.Normal));
            Assert.That(next.Face, Is.EqualTo(PotFace.Normal));
            Assert.That(next.Card.DishId, Is.EqualTo("mapo_tofu"));
            Assert.That(next.Card.DishName, Is.EqualTo("麻婆豆腐"));
            Assert.That(next.Card.DishRemainingTicks, Is.Null);
            Assert.That(next.ReactionId, Is.Null);
            Assert.That(next.ReactionQuality, Is.Null);
            Assert.That(next.Card.Rows.Select(r => r.Bar), Is.EqualTo(new[] { 0f, 0f }));
            Assert.That(next.Card.Rows[0].Name, Is.EqualTo("fry"), "工程名が未登録なら工程IDを出す");
        }

        [Test]
        public void W15_02_料理名が未登録なら料理IDを出す()
        {
            var hud = UseCase().Build(World(pot: Pot(true), order: Order("unknown_dish", 0, new[] { 0f, 0f })));

            Assert.That(hud.Card.DishId, Is.EqualTo("unknown_dish"));
            Assert.That(hud.Card.DishName, Is.EqualTo("unknown_dish"));
        }

        [Test]
        public void W15_02_工程が空か工程の番号が範囲外でもどの行も強調しない()
        {
            var useCase = UseCase();
            var empty = new OrderState("fried_rice", null, 0f, 120f, 160f, 1800, 0, 1,
                true, 0m, 0, 0f, 0, Array.Empty<StepState>(), false);
            var outOfRange = new OrderState("fried_rice", null, 0f, 120f, 160f, 1800, 0, 1,
                true, 0m, 0, 0f, 2, new[] { new StepState("fry", HeatLevel.High, 1f), new StepState("finish", HeatLevel.Mid, 1f) },
                false);
            var negative = new OrderState("fried_rice", null, 0f, 120f, 160f, 1800, 0, 1,
                true, 0m, 0, 0f, -1, new[] { new StepState("fry", HeatLevel.High, 0f), new StepState("finish", HeatLevel.Mid, 0f) },
                false);

            var emptyHud = useCase.Build(World(pot: Pot(true), order: empty));
            var outOfRangeHud = useCase.Build(World(pot: Pot(true), order: outOfRange));
            var negativeHud = useCase.Build(World(pot: Pot(true), order: negative));

            Assert.That(emptyHud.Card.Rows, Is.Empty);
            Assert.That(outOfRangeHud.Card.Rows.Select(r => r.IsCurrent), Is.EqualTo(new[] { false, false }));
            Assert.That(negativeHud.Card.Rows.Select(r => r.IsCurrent), Is.EqualTo(new[] { false, false }),
                "負の工程の番号を範囲に収めて1行目を強調しない");
        }

        [Test]
        public void HudUseCaseはnullのカタログと公開状態を受け付けない()
        {
            Assert.Throws<ArgumentNullException>(() => new HudUseCase(null));
            Assert.Throws<ArgumentNullException>(() => UseCase().Build(null));
        }

        [Test]
        public void W15_02_食材の到着で両口を強調し受取Tickに残り時間の初期値を出す()
        {
            var useCase = UseCase();

            var ordered = useCase.Build(World(pot: Pot(false),
                order: Order("fried_rice", 0, new[] { 0f, 0f }, remainingTicks: 1800, arrived: false)));
            var arrived = useCase.Build(World(pot: Pot(false),
                order: Order("fried_rice", 0, new[] { 0f, 0f }, remainingTicks: 1800, arrived: true)));
            var pickedUp = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 0, new[] { 0f, 0f }, remainingTicks: 1800, arrived: true)));

            Assert.That(ordered.Card, Is.Not.Null);
            Assert.That(ordered.PortsHighlighted, Is.False);
            Assert.That(ordered.Card.DishRemainingTicks, Is.Null);
            Assert.That(arrived.PortsHighlighted, Is.True);
            Assert.That(arrived.PickupPortIndex, Is.EqualTo(0));
            Assert.That(arrived.DeliveryPortIndex, Is.EqualTo(1));
            Assert.That(arrived.Card.DishRemainingTicks, Is.Null);
            Assert.That(pickedUp.PortsHighlighted, Is.True);
            Assert.That(pickedUp.Card.DishRemainingTicks, Is.EqualTo(1800));
            Assert.That(pickedUp.Card.Rows.Select(r => r.Bar), Is.EqualTo(new[] { 0f, 0f }));
        }

        [TestCase(ReactionIds.Angry, 0.70f, 1, true)]
        [TestCase(ReactionIds.Angry, 0.40f, 2, true)]
        [TestCase(ReactionIds.Angry, 0f, 1, false)]
        [TestCase(ReactionIds.Angry, 0.70f, 0, false)]
        [TestCase(ReactionIds.Success, 0.70f, 0, false)]
        [TestCase(null, 0.70f, 1, false)]
        public void 品質が残っても虫の混入で怒られたときだけ理由を添える(string reaction, float quality, int bugs, bool show)
        {
            var hud = UseCase().Build(World(pot: Pot(false),
                order: Order("fried_rice", 1, new[] { 1f, 1f }, 1f, bugs: bugs),
                customer: new CustomerState("c1", reaction, 30, quality)));
            Assert.That(hud.ShowMixedBug, Is.EqualTo(show));
        }

        // 虫が混入すると客は怒るが、得点があれば納品は成功（仕様書 3・11.2・12.2）。0点の品質は必ず 0
        [TestCase(ReactionIds.Angry, 0.70f, 1, PotFace.Completed)]
        [TestCase(ReactionIds.Angry, 0f, 1, PotFace.Normal)]
        [TestCase(ReactionIds.Success, 0.90f, 0, PotFace.Completed)]
        [TestCase(null, 0.70f, 1, PotFace.Normal)]
        public void 鍋側は客が怒っても得点のある納品なら反応の間だけ喜ぶ(string reaction, float quality, int bugs, PotFace expected)
        {
            var hud = UseCase().Build(World(pot: Pot(false),
                order: Order("fried_rice", 1, new[] { 1f, 1f }, 1f, bugs: bugs),
                customer: new CustomerState("c1", reaction, 30, quality)));

            Assert.That(hud.Face, Is.EqualTo(expected));
            Assert.That(hud.ReactionId, Is.EqualTo(reaction));
        }

        [Test]
        public void W15_02_客の反応中はカードと強調が消える()
        {
            var hud = UseCase().Build(World(pot: Pot(false),
                order: Order("fried_rice", 1, new[] { 1f, 1f }, 1f, arrived: true),
                customer: new CustomerState("c1", ReactionIds.Angry, 30, 0f)));

            Assert.That(hud.Card, Is.Null);
            Assert.That(hud.PortsHighlighted, Is.False);
            Assert.That(hud.HasTargetBand, Is.False);
            Assert.That(hud.TargetMinTemperature, Is.EqualTo(0f));
            Assert.That(hud.TargetMaxTemperature, Is.EqualTo(0f));
            Assert.That(hud.ReactionId, Is.EqualTo(ReactionIds.Angry));
            Assert.That(hud.ReactionQuality, Is.EqualTo(0f));
        }

        [Test]
        public void W15_02_営業の残り時間と得点は受け取った値のまま()
        {
            var hud = UseCase().Build(World(score: 1234, remainingTicks: 4321));

            Assert.That(hud.Score, Is.EqualTo(1234));
            Assert.That(hud.RemainingTicks, Is.EqualTo(4321));
            Assert.That(hud.Card, Is.Null);
        }

        [Test]
        public void W15_03_確定した営業状態でメニューを開閉し再開の要求だけでは閉じない()
        {
            using var output = new FakeGameOutput(World());
            var control = new FakeGameControl();
            using var settings = new FakeSettingsScreen();
            using (var handler = new HudHandler(output, UseCase(), control, settings))
            {
                var menu = new List<bool>();
                using (handler.MenuOpen.Subscribe(menu.Add))
                {
                    output.SetStatus(GameStatus.Paused);

                    handler.OpenSettings();
                    handler.OpenSettings();
                    Assert.That(settings.OpenCount, Is.EqualTo(1));

                    settings.Close();
                    handler.Resume();
                    Assert.That(control.Requests, Is.EqualTo(new[] { ControlRequest.Resume }));
                    Assert.That(handler.MenuOpen.CurrentValue, Is.True, "Status が Running になるまでは開いたまま");

                    output.SetStatus(GameStatus.Running);
                }

                Assert.That(menu, Is.EqualTo(new[] { false, true, false }));
            }
        }

        [Test]
        public void W15_03_途中退出は停止中に一度だけ所定の契約へ渡す()
        {
            using var output = new FakeGameOutput(World());
            var control = new FakeGameControl();
            using var settings = new FakeSettingsScreen();
            using (var handler = new HudHandler(output, UseCase(), control, settings))
            {
                handler.ExitToTitle();
                Assert.That(control.ExitCount, Is.EqualTo(0), "営業中はメニューの操作を受け付けない");

                output.SetStatus(GameStatus.Paused);
                handler.ExitToTitle();

                Assert.That(control.ExitCount, Is.EqualTo(1));
                Assert.That(control.Requests, Is.Empty);
            }
        }

        [Test]
        public void W15_03_設定画面が開いている間は再開と途中退出を受け付けない()
        {
            using var output = new FakeGameOutput(World());
            var control = new FakeGameControl();
            using var settings = new FakeSettingsScreen();
            using (var handler = new HudHandler(output, UseCase(), control, settings))
            {
                output.SetStatus(GameStatus.Paused);
                handler.OpenSettings();

                handler.Resume();
                handler.ExitToTitle();
                Assert.That(control.Requests, Is.Empty, "設定画面が開いている間は再開を渡さない");
                Assert.That(control.ExitCount, Is.EqualTo(0), "設定画面が開いている間は途中退出を渡さない");

                // 設定画面を閉じれば、また受け付ける
                settings.Close();
                handler.Resume();
                handler.ExitToTitle();
                Assert.That(control.Requests, Is.EqualTo(new[] { ControlRequest.Resume }));
                Assert.That(control.ExitCount, Is.EqualTo(1));
            }
        }

        [Test]
        public void W15_03_営業中のメニュー操作は契約に渡さない()
        {
            using var output = new FakeGameOutput(World());
            var control = new FakeGameControl();
            using var settings = new FakeSettingsScreen();
            using (var handler = new HudHandler(output, UseCase(), control, settings))
            {
                handler.Resume();
                handler.OpenSettings();

                Assert.That(control.Requests, Is.Empty);
                Assert.That(settings.OpenCount, Is.EqualTo(0));
            }
        }

        [Test]
        public void W15_03_営業が終わった後はメニューを開かず操作も渡さない()
        {
            using var output = new FakeGameOutput(World());
            var control = new FakeGameControl();
            using var settings = new FakeSettingsScreen();
            using (var handler = new HudHandler(output, UseCase(), control, settings))
            {
                output.SetStatus(GameStatus.Finished);
                Assert.That(handler.MenuOpen.CurrentValue, Is.False, "メニューは Paused の間だけ開く");

                handler.ExitToTitle();
                handler.Resume();
                handler.OpenSettings();

                Assert.That(control.ExitCount, Is.EqualTo(0));
                Assert.That(control.Requests, Is.Empty);
                Assert.That(settings.OpenCount, Is.EqualTo(0));
            }
        }

        [Test]
        public void W15_03_破棄した後はメニューの操作を契約に渡さない()
        {
            using var output = new FakeGameOutput(World());
            var control = new FakeGameControl();
            using var settings = new FakeSettingsScreen();
            // 破棄した後の呼び出しをわざと確かめるため、using を使わず2回 Dispose する
#pragma warning disable IDISP016, IDISP017
            var handler = new HudHandler(output, UseCase(), control, settings);
            output.SetStatus(GameStatus.Paused);

            handler.Dispose();
            handler.Dispose();
            handler.ExitToTitle();
            handler.Resume();
            handler.OpenSettings();
#pragma warning restore IDISP016, IDISP017

            Assert.That(control.ExitCount, Is.EqualTo(0));
            Assert.That(control.Requests, Is.Empty);
            Assert.That(settings.OpenCount, Is.EqualTo(0));
        }

        [Test]
        public void W15_03_破棄した後は公開状態を受け取らない()
        {
            using var output = new FakeGameOutput(World(score: 1));
            var scores = new List<int>();
            var menu = new List<bool>();
            using var settings = new FakeSettingsScreen();
            using (var handler = new HudHandler(output, UseCase(), new FakeGameControl(), settings))
            using (handler.Hud.Subscribe(h => scores.Add(h.Score)))
            using (handler.MenuOpen.Subscribe(menu.Add))
            {
                Assert.That(output.WorldSubscriberCount, Is.EqualTo(1));
                Assert.That(output.StatusSubscriberCount, Is.EqualTo(1));

                handler.Dispose();
                output.WorldProperty.Value = World(score: 2);
                output.SetStatus(GameStatus.Paused);
            }

            // Handler 自身の値を閉じるだけでなく、IGameOutput への購読も解除していること
            Assert.That(output.WorldSubscriberCount, Is.EqualTo(0));
            Assert.That(output.StatusSubscriberCount, Is.EqualTo(0));
            Assert.That(scores, Is.EqualTo(new[] { 1 }));
            Assert.That(menu, Is.EqualTo(new[] { false }));
        }

        [Test]
        public void W15_04_2工程の強調行と進捗と完成と加熱しすぎを区別しバーは100で止まる()
        {
            var useCase = UseCase();

            var firstDone = useCase.Build(World(pot: Pot(true), order: Order("fried_rice", 1, new[] { 1f, 0f }, 0.3f)));
            var secondRunning = useCase.Build(World(pot: Pot(true), order: Order("fried_rice", 1, new[] { 1f, 0.5f }, 0.65f)));
            var completed = useCase.Build(World(pot: Pot(true), order: Order("fried_rice", 1, new[] { 1f, 1f }, 1f)));
            var overheated = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 1, new[] { 1f, 1.2f }, 1.2f, burnRatio: 0.5f)));

            Assert.That(firstDone.Card.CurrentRow, Is.EqualTo(1));
            Assert.That(firstDone.Card.Rows.Select(r => r.Bar), Is.EqualTo(new[] { 1f, 0f }));
            Assert.That(firstDone.Card.CookState, Is.EqualTo(DishCookState.Cooking));

            Assert.That(secondRunning.Card.CurrentRow, Is.EqualTo(1));
            Assert.That(secondRunning.Card.Rows.Select(r => r.Bar), Is.EqualTo(new[] { 1f, 0.5f }));
            Assert.That(secondRunning.Card.CookState, Is.EqualTo(DishCookState.Cooking));

            Assert.That(completed.Card.Rows.Select(r => r.Bar), Is.EqualTo(new[] { 1f, 1f }));
            Assert.That(completed.Card.CookState, Is.EqualTo(DishCookState.Completed));

            Assert.That(overheated.Card.Rows.Select(r => r.Bar), Is.EqualTo(new[] { 1f, 1f }));
            Assert.That(overheated.Card.CookState, Is.EqualTo(DishCookState.Overheated));
        }

        // 加熱しすぎの境目は balance.json の core.overcook.gracePct。ちょうどの進捗はまだ完成のまま、次の Tick で加熱しすぎ。
        [TestCase(0.999f, DishCookState.Cooking, TestName = "W15_04_完成の直前は調理中")]
        [TestCase(1f, DishCookState.Completed, TestName = "W15_04_ちょうど100パーセントは完成")]
        [TestCase(OvercookGraceFixture.OneTickBeforeGrace, DishCookState.Completed, TestName = "W15_04_加熱しすぎの境目の1Tick前は完成のまま")]
        [TestCase(OvercookGraceFixture.AtGrace, DishCookState.Completed, TestName = "W15_04_加熱しすぎの境目ちょうどは完成のまま")]
        [TestCase(OvercookGraceFixture.OneTickAfterGrace, DishCookState.Overheated, TestName = "W15_04_加熱しすぎの境目の次のTickは加熱しすぎ")]
        public void W15_04_加熱しすぎの境目はgracePctで決まる(float progress, DishCookState expected)
        {
            var hud = UseCase().Build(World(pot: Pot(true),
                order: Order("fried_rice", 1, new[] { 1f, 1f }, progress)));

            Assert.That(hud.Card.CookState, Is.EqualTo(expected));
        }

        // gracePct を書かない読み込み（既定の 100）では、100% を超えたら加熱しすぎ
        [TestCase(1f, DishCookState.Completed, TestName = "W15_04_既定ではちょうど100パーセントは完成")]
        [TestCase(1.001f, DishCookState.Overheated, TestName = "W15_04_既定では100パーセントを超えたら加熱しすぎ")]
        public void W15_04_gracePctを書かない読み込みでは100パーセントを超えたら加熱しすぎ(float progress, DishCookState expected)
        {
            var useCase = new HudUseCase(Catalog(
                new PresentationRules(0.9f, 0.7f, NearBurn, 0.5f, "#AADDFF", 0.5f, 1, 2, ThermoMin, ThermoMax,
                    OvercookGraceFixture.ThresholdFromGracePct(null))));

            var hud = useCase.Build(World(pot: Pot(true), order: Order("fried_rice", 1, new[] { 1f, 1f }, progress)));

            Assert.That(hud.Card.CookState, Is.EqualTo(expected));
        }

        [Test]
        public void W15_04_進捗バーは0未満を0で止める()
        {
            var hud = UseCase().Build(World(pot: Pot(true), order: Order("fried_rice", 0, new[] { -0.1f, 0f })));

            Assert.That(hud.Card.Rows.Select(r => r.Bar), Is.EqualTo(new[] { 0f, 0f }));
        }

        [Test]
        public void W15_05_焼却目盛りは最大段階の下限で温度計の範囲はカタログの値()
        {
            var hud = UseCase().Build(World());

            Assert.That(hud.BurnMark, Is.EqualTo(BurnMark));
            Assert.That(hud.ThermometerMinTemperature, Is.EqualTo(ThermoMin));
            Assert.That(hud.ThermometerMaxTemperature, Is.EqualTo(ThermoMax));
        }

        [Test]
        public void W15_05_火だけの弱体化は設定値を保ち実効の低下を示す()
        {
            var hud = UseCase().Build(World(pot: Pot(true, 180f), fire: Fire(1f, 0.6f, 2, true)));

            Assert.That(hud.SetPower, Is.EqualTo(1f));
            Assert.That(hud.EffectivePower, Is.EqualTo(0.6f));
            Assert.That(hud.FireWeakened, Is.True);
            Assert.That(hud.FlameStage, Is.EqualTo(2));
        }

        [Test]
        public void W15_05_火の弱体はChilledをそのまま渡し火力の差から判定し直さない()
        {
            var useCase = UseCase();

            // 設定火力 0 でも火に氷が当たれば Chilled は true（W42-B-01）
            var zeroChilled = useCase.Build(World(fire: Fire(0f, 0f, 0, true)));
            // 実効が設定より小さくても Chilled が false なら弱体を示さない
            var lowerNotChilled = useCase.Build(World(fire: Fire(1f, 0.6f, 2, false)));

            Assert.That(zeroChilled.FireWeakened, Is.True);
            Assert.That(zeroChilled.SetPower, Is.EqualTo(0f));
            Assert.That(zeroChilled.EffectivePower, Is.EqualTo(0f));
            Assert.That(lowerNotChilled.FireWeakened, Is.False);
        }

        [Test]
        public void W15_05_鍋だけの冷却は補正後の温度をそのまま渡し火力の低下を示さない()
        {
            var hud = UseCase().Build(World(pot: Pot(true, 95.5f), fire: Fire(1f, 1f, 3, false)));

            Assert.That(hud.Temperature, Is.EqualTo(95.5f));
            Assert.That(hud.SetPower, Is.EqualTo(1f));
            Assert.That(hud.EffectivePower, Is.EqualTo(1f));
            Assert.That(hud.FireWeakened, Is.False);
            Assert.That(hud.FlameStage, Is.EqualTo(3));
        }

        [Test]
        public void W15_05_焦げ間近の警告は次の皿に残らない()
        {
            var useCase = UseCase();

            var nearBurn = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 0, new[] { 0.5f, 0f }, burnRatio: 0.9f)));
            var failed = useCase.Build(World(pot: Pot(false),
                order: Order("fried_rice", 0, new[] { 0.5f, 0f }, burnRatio: 0.9f),
                customer: new CustomerState("c1", ReactionIds.Angry, 30, 0f)));
            var nextDish = useCase.Build(World(pot: Pot(true),
                order: Order("mapo_tofu", 0, new[] { 0f, 0f }, burnRatio: 0f)));

            Assert.That(nearBurn.Face, Is.EqualTo(PotFace.NearBurnWarning));
            Assert.That(failed.Face, Is.EqualTo(PotFace.Normal));
            Assert.That(nextDish.Face, Is.EqualTo(PotFace.Normal));
        }

        [Test]
        public void 鍋側の表情は警告と完成が重なると警告を優先する()
        {
            var hud = UseCase().Build(World(pot: Pot(true),
                order: Order("fried_rice", 1, new[] { 1f, 1f }, 1f, burnRatio: 0.85f)));

            Assert.That(hud.Face, Is.EqualTo(PotFace.NearBurnWarning));
            Assert.That(hud.Card.CookState, Is.EqualTo(DishCookState.Completed));
        }

        [Test]
        public void 鍋側の表情は完成で喜びそれ以外は通常()
        {
            var useCase = UseCase();

            var completed = useCase.Build(World(pot: Pot(true), order: Order("fried_rice", 1, new[] { 1f, 1f }, 1f)));
            var overheated = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 1, new[] { 1f, 1.1f }, 1.07f, burnRatio: 0.3f)));
            var cooking = useCase.Build(World(pot: Pot(true), order: Order("fried_rice", 0, new[] { 0.5f, 0f })));
            // 1 のすぐ下はまだ完成ではない（ほぼ 1 を完成とみなさない）
            var almostDone = useCase.Build(World(pot: Pot(true), order: Order("fried_rice", 1, new[] { 1f, 0.998f }, 0.999f)));
            var empty = useCase.Build(World(pot: Pot(false)));

            Assert.That(completed.Face, Is.EqualTo(PotFace.Completed));
            Assert.That(overheated.Face, Is.EqualTo(PotFace.Completed));
            Assert.That(cooking.Face, Is.EqualTo(PotFace.Normal));
            Assert.That(almostDone.Face, Is.EqualTo(PotFace.Normal));
            Assert.That(almostDone.Card.CookState, Is.EqualTo(DishCookState.Cooking));
            Assert.That(empty.Face, Is.EqualTo(PotFace.Normal));
        }

        [Test]
        public void 焦げ警告はしきい値を超えている間だけでしきい値ちょうどでは出ない()
        {
            var useCase = UseCase();

            var atThreshold = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 0, new[] { 0.5f, 0f }, burnRatio: NearBurn)));
            var above = useCase.Build(World(pot: Pot(true),
                order: Order("fried_rice", 0, new[] { 0.5f, 0f }, burnRatio: 0.81f)));

            Assert.That(atThreshold.Face, Is.EqualTo(PotFace.Normal));
            Assert.That(above.Face, Is.EqualTo(PotFace.NearBurnWarning));
        }

        [Test]
        public void RegisterTypeIIIでHUDのHandlerを解決できる()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(Catalog());
            using var output = new FakeGameOutput(World(score: 7));
            builder.RegisterInstance<IGameOutput>(output);
            builder.RegisterInstance<IGameControl>(new FakeGameControl());
            using var settings = new FakeSettingsScreen();
            builder.RegisterInstance<ISettingsScreen>(settings);
            builder.RegisterTypeIII();

            using (var container = builder.Build())
            {
                Assert.That(container.Resolve<IHudHandler>().Hud.CurrentValue.Score, Is.EqualTo(7));
                Assert.That(output.WorldSubscriberCount, Is.EqualTo(1));
                Assert.That(output.StatusSubscriberCount, Is.EqualTo(1));
            }

            // Scope の破棄で HudHandler が Dispose され、購読が解除される
            Assert.That(output.WorldSubscriberCount, Is.EqualTo(0));
            Assert.That(output.StatusSubscriberCount, Is.EqualTo(0));
        }

        sealed class FakeGameOutput : IGameOutput, IDisposable
        {
            public readonly ReactiveProperty<WorldState> WorldProperty;
            readonly ReactiveProperty<GameStatus> status;
            readonly Subject<GameEvent> events = new Subject<GameEvent>();
            readonly CountingProperty<WorldState> world;
            readonly CountingProperty<GameStatus> countedStatus;

            public FakeGameOutput(WorldState initial)
            {
                WorldProperty = new ReactiveProperty<WorldState>(initial);
                status = new ReactiveProperty<GameStatus>(initial.Status);
                world = new CountingProperty<WorldState>(WorldProperty);
                countedStatus = new CountingProperty<GameStatus>(status);
            }

            public ReadOnlyReactiveProperty<WorldState> World => world;
            public ReadOnlyReactiveProperty<GameStatus> Status => countedStatus;
            public Observable<GameEvent> Events => events;
            public void Publish(GameEvent value) => events.OnNext(value);

            // いま World・Status を購読している数（購読解除の漏れを見つけるため）
            public int WorldSubscriberCount => world.SubscriberCount;
            public int StatusSubscriberCount => countedStatus.SubscriberCount;

            // 本物と同じく World → Status の順で配信する。
            public void SetStatus(GameStatus value)
            {
                var current = WorldProperty.Value;
                WorldProperty.Value = new WorldState(value, current.Statistics, current.RemainingTicks, current.Pot,
                    current.Fire, current.Order, current.Customer, current.Hazards);
                status.Value = value;
            }

            public void Dispose()
            {
                // 包みは中身を持たないが、持ち主として閉じておく（中身はこの後で閉じる）
                world.Dispose();
                countedStatus.Dispose();
                WorldProperty.Dispose();
                status.Dispose();
                events.Dispose();
            }
        }

        // 中の ReactiveProperty をそのまま流しつつ、購読の数を増減させる包み
        sealed class CountingProperty<T> : ReadOnlyReactiveProperty<T>
        {
            readonly ReactiveProperty<T> inner;

            public CountingProperty(ReactiveProperty<T> inner)
            {
                this.inner = inner;
            }

            public int SubscriberCount { get; private set; }

            public override T CurrentValue => inner.CurrentValue;

            protected override IDisposable SubscribeCore(Observer<T> observer)
            {
                SubscriberCount++;
                var subscription = inner.Subscribe(observer.OnNext, observer.OnErrorResume, observer.OnCompleted);
                var released = false;
                return Disposable.Create(() =>
                {
                    if (released)
                    {
                        return;
                    }
                    released = true;
                    SubscriberCount--;
                    subscription.Dispose();
                });
            }

            // 中の Property は FakeGameOutput が閉じる。
            // 基底（R3 の ReadOnlyReactiveProperty）の Dispose は abstract で、呼べる base.Dispose がない
#pragma warning disable IDISP010
            public override void Dispose()
            {
            }
#pragma warning restore IDISP010
        }

        // ---- W89（#218）：皿の残り時間の円の分母。最初に見えた値を満タンにして、客か注文が替わったら忘れる ----

        [Test, Description("W89-13")]
        public void W89_13_最初に見えた値が満タンで_減るにつれて割合が下がる()
        {
            var memory = new DishTimerMemory();
            Assert.That(memory.Fraction("c1/rice", 1200), Is.EqualTo(1f), "受け取った直後");
            Assert.That(memory.Fraction("c1/rice", 600), Is.EqualTo(0.5f).Within(1e-6f), "半分の時間");
            Assert.That(memory.Fraction("c1/rice", 1), Is.EqualTo(1f / 1200f).Within(1e-6f), "時間切れの直前");
            Assert.That(memory.Fraction("c1/rice", 0), Is.EqualTo(0f), "時間切れ");
        }

        [Test, Description("W89-14")]
        public void W89_14_客か注文が替わると新しい値が満タンになる()
        {
            var memory = new DishTimerMemory();
            memory.Fraction("c1/rice", 1200);
            Assert.That(memory.Fraction("c1/rice", 300), Is.EqualTo(0.25f).Within(1e-6f));

            Assert.That(memory.Fraction("c2/rice", 900), Is.EqualTo(1f), "客が替わった");
            Assert.That(memory.Fraction("c2/rice", 450), Is.EqualTo(0.5f).Within(1e-6f), "新しい満タンが分母になる");
            Assert.That(memory.Fraction("c2/tofu", 1500), Is.EqualTo(1f), "注文が替わった");
        }

        [Test, Description("W89-15")]
        public void W89_15_同じ組でも残りが増えたら次の皿として満タンにし直す()
        {
            // 客の一覧が空だと客の ID が無く、続けて同じ料理が来ても組が替わらない
            var memory = new DishTimerMemory();
            memory.Fraction("/rice", 1200);
            memory.Fraction("/rice", 60);
            Assert.That(memory.Fraction("/rice", 1200), Is.EqualTo(1f));
            Assert.That(memory.Fraction("/rice", 600), Is.EqualTo(0.5f).Within(1e-6f));
        }

        [Test, Description("W89-16")]
        public void W89_16_忘れた後は次に見えた値が満タンになる()
        {
            var memory = new DishTimerMemory();
            memory.Fraction("c1/rice", 1200);
            memory.Forget();
            Assert.That(memory.Fraction("c1/rice", 600), Is.EqualTo(1f), "営業の途中から表示を作り直した場合も同じ");
            Assert.That(memory.Fraction("c1/rice", 300), Is.EqualTo(0.5f).Within(1e-6f));
        }

        [Test, Description("W89-17")]
        public void W89_17_最初の値が0なら割合は0で_0で割らない()
        {
            var memory = new DishTimerMemory();
            Assert.That(memory.Fraction("c1/rice", 0), Is.EqualTo(0f));
            Assert.That(memory.Fraction("c1/rice", 0), Is.EqualTo(0f));
        }

        sealed class FakeGameControl : IGameControl
        {
            public readonly List<ControlRequest> Requests = new List<ControlRequest>();
            public int ExitCount;

            public void Request(ControlRequest request) => Requests.Add(request);
            public void Exit() => ExitCount++;
        }

        sealed class FakeSettingsScreen : ISettingsScreen, IDisposable
        {
            readonly ReactiveProperty<bool> isOpen = new ReactiveProperty<bool>(false);
            public int OpenCount;

            public ReadOnlyReactiveProperty<bool> IsOpen => isOpen;

            public void Open()
            {
                OpenCount++;
                isOpen.Value = true;
            }

            public void Close() => isOpen.Value = false;

            public void Dispose() => isOpen.Dispose();
        }
    }
}
