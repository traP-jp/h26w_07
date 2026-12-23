using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class EffectPresenterTests
    {
        sealed class Source : IEffectHandler, IGameStatusReader, IBoardHandler, IDisposable
        {
            public readonly Subject<EffectRequest> Requests = new Subject<EffectRequest>();
            public readonly ReactiveProperty<bool> Heating = new ReactiveProperty<bool>();
            public readonly ReactiveProperty<GameStatus> State = new ReactiveProperty<GameStatus>(GameStatus.Running);
            readonly ReactiveProperty<BoardDisplay> board = new ReactiveProperty<BoardDisplay>(Display());

            static BoardDisplay Display(params HazardDisplay[] hazards) => new BoardDisplay(
                new BoardItem(new Vec2(5, 3), GameSlotIds.Pot), null,
                new BoardItem(new Vec2(4, 3), GameSlotIds.Fire(1)), false, null,
                new[] { new PortDisplay(new Vec2(0, 1), true) }, hazards);

            public void SetHazards(params HazardDisplay[] hazards) => board.Value = Display(hazards);

            public Observable<EffectRequest> Effects => Requests;
            public ReadOnlyReactiveProperty<bool> CookingLoop => Heating;
            public ReadOnlyReactiveProperty<GameStatus> Status => State;
            public ReadOnlyReactiveProperty<BoardDisplay> Board => board;
            public void SetBoard(BoardDisplay display)
            {
                if (board.Value == display) board.ForceNotify();
                else board.Value = display;
            }

            public void Dispose()
            {
                Requests.Dispose();
                Heating.Dispose();
                State.Dispose();
                board.Dispose();
            }
        }

        sealed class Services : IAudioPlayer, ISpriteResolver
        {
            public readonly List<string> Sounds = new List<string>();
            // BGM は効果音の列に混ぜず、別に記録する
            public readonly List<string> Bgm = new List<string>();
            public Sprite Sprite;
            public Sprite GetSprite(string slotId) => Sprite;
            public void PlaySe(string id) => Sounds.Add(id);
            public void StartLoopSe(string id) => Sounds.Add("+" + id);
            public void StopLoopSe(string id) => Sounds.Add("-" + id);
            public void PlayBgm(string id) => Bgm.Add("+" + id);
            public void StopBgm() => Bgm.Add("-");
        }

        static readonly Vec2 Point = new Vec2(3, 2);
        Services services;
        Source source;
        BoardView board;
        EffectView view;
        EffectPresenter presenter;
        GameContent content;
        EffectUseCase translate;
        string dish;
        // 食材が届く前のベルトの動き（BeltPresenter）が HUD の表示を購読するので、Scope には注文のない HUD を渡す
        HudPresenterTests.StubHudHandler hud;

        [SetUp]
        public void SetUp()
        {
            content = new GameContent(ContentData.Read(file =>
                Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes), "normal");
            dish = content.GetRules().Dishes.Keys.First();
            translate = new EffectUseCase(content.Catalog);
            services = new Services
            {
                Sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 2, 2), Vector2.zero)
            };
            board = new GameObject("Board").AddComponent<BoardView>();
            source = new Source();
            hud = new HudPresenterTests.StubHudHandler(new HudDisplay(0, 0, 0, 0, 100, false, 0, 0, PotFace.Normal,
                0, 0, false, 1, 0.5f, null, false, 0, 0, null, null));

            view = new EffectView(board, content.Catalog, services);
            presenter = new EffectPresenter(source, source, source, view, services);
            presenter.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            presenter?.Dispose();
            source?.Dispose();
            hud?.Dispose();
            if (board != null) Object.Destroy(board.gameObject);
            if (services != null) Object.Destroy(services.Sprite);
        }

        EntityView[] Active => board.GetComponentsInChildren<EntityView>();

        void Publish(GameEvent gameEvent)
        {
            foreach (var request in translate.Translate(gameEvent)) source.Requests.OnNext(request);
        }

        [Test]
        public void W18_落下予告は音だけ鳴らし_同じTickで皿が終了しても予告を描き直さない()
        {
            // 事象より先に皿終了後の World が届き、盤面の予告は消えている。
            Assert.That(source.Board.CurrentValue.Hazards, Is.Empty);
            Publish(new FallingWarned(1, 7, HazardKinds.Oil, Point));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.FallingWarned }));
            Assert.That(Active, Is.Empty);

            Publish(new DishFailed(1, dish, Point, DishFailureReason.Burn));
            Assert.That(Active.Single().SlotId, Is.EqualTo(GameSlotIds.DishBurnt(dish)));
        }

        [UnityTest]
        public IEnumerator W18_皿終了で盤面から消えた落下予告を同じTickの演出が再生成しない()
        {
            var shape = HitShape.Circle(0.3f);
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape, shape);
            // 盤面と演出で同じ入力元を使い、営業状態の購読も本番と同様に解決する。
            presenter.Dispose();
            using var scope = BuildScope(shapes);
            var warning = new BoardItem(Point, GameSlotIds.Warning, opacity: 0.5f);
            source.SetHazards(new HazardDisplay(7, HazardKinds.Oil, warning));
            var original = Active.Single(entity => entity.SlotId == GameSlotIds.Warning);
            Assert.That(original.name, Is.EqualTo("hazard.7"));

            // GameOutput と同じ順序で、皿終了後の盤面を先に、同じ Tick の事象を後に渡す。
            source.SetHazards();
            Publish(new FallingWarned(1, 7, HazardKinds.Oil, Point));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.FallingWarned }));
            Assert.That(Active.Any(entity => entity != original && entity.SlotId == GameSlotIds.Warning), Is.False);
            yield return null; // BoardView.Release の Destroy を待つ。
            Assert.That(original == null, Is.True);
            Assert.That(Active.Any(entity => entity.SlotId == GameSlotIds.Warning), Is.False);
            Assert.That(Active.Any(entity => entity.SlotId == GameSlotIds.Pot), Is.True);
        }

        [UnityTest]
        public IEnumerator W18_01_消滅後の焼却は事象の位置に一度だけ出る()
        {
            source.Requests.OnNext(new EffectRequest(EffectKind.BugBurned, 1, 99, Point, "test.se"));
            var entity = Active.Single();
            var expected = new StageProjection(content.Catalog.Stage).ToWorld(new Vector2(Point.X, Point.Z));
            Assert.That((Vector2)entity.transform.position, Is.EqualTo(expected));
            Assert.That(services.Sounds, Is.EqualTo(new[] { "test.se" }));
            view.Advance(1f);
            yield return null;
            Assert.That(entity == null, Is.True);
        }

        [UnityTest]
        public IEnumerator W18_02_一時停止と再開で動きと音が同期する()
        {
            Publish(new OilHitFire(1, 3, Point));
            view.Advance(0.25f);
            var beforePause = Active.Single().transform.localScale;
            Assert.That(beforePause.x, Is.GreaterThan(1f));
            source.Heating.Value = true;
            source.State.Value = GameStatus.Paused;
            source.Heating.Value = false;
            var entity = Active.Single();
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                presenter.Tick();
                Assert.That(entity.transform.localScale, Is.EqualTo(beforePause));
            }
            source.State.Value = GameStatus.Running;
            Assert.That(services.Sounds.Count, Is.EqualTo(3));
            source.Heating.Value = true;
            // 停止前の 0.25 秒と合わせて終了する（巻き戻ると残る）。
            presenter.Tick();
            if (Active.Length > 0) Assert.That(entity.transform.localScale, Is.Not.EqualTo(beforePause));
            view.Advance(0.26f);
            Assert.That(Active, Is.Empty);
            source.State.Value = GameStatus.Finished;
            var id = EffectSeIds.CookingLoop;
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OilHitFire, "+" + id, "-" + id, "+" + id, "-" + id, AudioIds.BusinessEnded }));
            Assert.That(services.Bgm, Is.Empty, "効果音の担当は BGM を触らない");
        }

        LifetimeScope BuildScope(HitShapeSet shapes = null) => LifetimeScope.Create(builder =>
        {
            builder.RegisterInstance<IEffectHandler>(source);
            builder.RegisterInstance<IGameStatusReader>(source);
            builder.RegisterInstance<IBoardHandler>(source);
            builder.RegisterInstance<IHudHandler>(hud);
            builder.RegisterInstance<IAudioPlayer>(services);
            builder.RegisterInstance<ISpriteResolver>(services);
            builder.RegisterInstance(content.Catalog);
            builder.RegisterInstance(board);
            if (shapes != null)
            {
                builder.RegisterInstance(shapes);
                builder.RegisterEntryPoint<BoardPresenter>();
            }
            builder.RegisterEffects();
        });

        [Test]
        public void W18_03_停止中に破棄して再構築しても音と購読を持ち越さない()
        {
            presenter.Dispose();
            float scale = Time.timeScale;
            using (BuildScope())
            {
                Publish(new OilHitFire(1, 3, Point));
                Assert.That(Active.Length, Is.EqualTo(1));
                source.State.Value = GameStatus.Paused;
            }
            Assert.That(Active, Is.Empty);
            Assert.That(Time.timeScale, Is.EqualTo(scale));
            using var next = BuildScope();
            source.State.Value = GameStatus.Running;
            source.Heating.Value = true;
            source.Heating.Dispose();
            Publish(new OilHitFire(2, 3, Point));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OilHitFire, "+" + AudioIds.Cooking, "-" + AudioIds.Cooking }));
            string bgm = "+" + AudioIds.KitchenBgm;
            Assert.That(services.Bgm, Is.EqualTo(new[] { bgm, "-", bgm }));
        }

        [Test, Category("W91"), Description("W91-06")]
        public void W91_06_営業の状態が変わってもBGMを止めず鳴らし直さない()
        {
            presenter.Dispose();
            string bgm = "+" + AudioIds.KitchenBgm;
            using (BuildScope())
            {
                Assert.That(services.Bgm, Is.EqualTo(new[] { bgm }));
                foreach (var status in new[] { GameStatus.Paused, GameStatus.Running, GameStatus.Finished })
                {
                    source.State.Value = status;
                    Assert.That(services.Bgm, Is.EqualTo(new[] { bgm }), status.ToString());
                }
            }
            Assert.That(services.Bgm, Is.EqualTo(new[] { bgm, "-" }));
        }

        [Test]
        public void W18_04_炎上と失敗で音は一度だけで自然終了と退出のどちらでも消える()
        {
            Publish(new OilHitFire(1, 3, Point));
            Assert.That(Active.Single().SlotId, Is.EqualTo(GameSlotIds.Flare));
            var projection = new StageProjection(content.Catalog.Stage);
            Assert.That((Vector2)Active.Single().transform.position, Is.EqualTo(projection.ToWorld(new Vector2(3, 2))));
            Publish(new DishFailed(1, dish, new Vec2(7, 4), DishFailureReason.Oil));
            Assert.That((Vector2)Active.Last().transform.localPosition, Is.EqualTo(projection.ToWorld(new Vector2(7, 4))));
            Assert.That(Smoke(), Has.Length.EqualTo(3));
            var renderer = Active.Last().GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == EntityView.ContentName);
            Assert.That(renderer.enabled && renderer.sprite == services.Sprite, Is.True);
            Assert.That(Active.Select(e => e.SlotId), Is.EqualTo(new[] { GameSlotIds.Flare, GameSlotIds.DishBurnt(dish) }));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OilHitFire }));
            view.Advance(1f);
            Assert.That(Active.Single().SlotId, Is.EqualTo(GameSlotIds.DishBurnt(dish)));
            Assert.That(renderer.color.a, Is.EqualTo(1f));
            view.Advance(0.35f);
            Assert.That(renderer.color.a, Is.EqualTo(0.5f).Within(0.001f));
            view.Advance(0.15f);
            Assert.That(renderer.color.a, Is.Zero.Within(0.001f));
            Assert.That(Smoke(), Has.Length.EqualTo(3));
            view.Advance(0.5f);
            Assert.That(Active, Is.Empty);
            Publish(new OilHitFire(2, 3, Point));
            presenter.Dispose();
            Assert.That(Active, Is.Empty);
        }

        [Test]
        public void 受け渡しの伸縮は再描画中も足元を動かさず中断時に元へ戻す()
        {
            const string id = "hamburg_steak";
            var shape = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape, shape);
            var potAt = new Vec2(2, 1);
            var display = new BoardDisplay(new BoardItem(potAt, GameSlotIds.Pot),
                new BoardItem(potAt, GameSlotIds.DishCooking(id)), new BoardItem(Point, GameSlotIds.Fire(1)),
                false, null, new[] { new PortDisplay(new Vec2(0, 1), true), new PortDisplay(new Vec2(12, 3), true) },
                Array.Empty<HazardDisplay>());
            source.SetBoard(display);
            using var scene = new BoardPresenter(source, source, board, content.Catalog, services, shapes);
            scene.Initialize();
            Assert.That(scene.TryGetView("pot", out var pot), Is.True);
            Assert.That(scene.TryGetView("port.0", out var box), Is.True);
            Assert.That(scene.TryGetView("port.1", out var destination), Is.True);
            var food = pot.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == EntityView.ContentName);
            var boxArt = box.transform.Find(EntityView.VisualName);
            var potArt = pot.transform.Find(EntityView.VisualName);
            var destinationArt = destination.transform.Find(EntityView.VisualName);
            var origin = box.transform.position;
            var scale = destinationArt.localScale;
            Publish(new DishPickedUp(1, id, 0));
            view.Advance(0.09f);
            source.SetBoard(display);
            Assert.That(box.transform.position, Is.EqualTo(origin));
            Assert.That(boxArt.localPosition.y, Is.Positive);
            Assert.That(food.color.a, Is.Zero);
            view.Advance(0.17f);
            Assert.That(potArt.localPosition.y, Is.Negative);
            Assert.That(food.color.a, Is.EqualTo(1f));
            view.Clear();
            Assert.That(potArt.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(boxArt.localPosition, Is.EqualTo(Vector3.zero));
            source.Requests.OnNext(new EffectRequest(EffectKind.DeliverySucceeded, 2, null, null,
                AudioIds.DeliverySucceeded, id, 1));
            view.Advance(0.27f);
            Assert.That(destinationArt.localScale.y, Is.LessThan(scale.y));
            presenter.Stop();
            Assert.That(destinationArt.localScale, Is.EqualTo(scale));
        }

        // 受け取りの途中（箱が上がり、鍋の中身が透明な 0.09 秒）で中断しても、箱と鍋が元の姿勢に戻る
        sealed class PickupScene : IDisposable
        {
            public BoardPresenter Scene;
            public Transform BoxArt, PotArt;
            public SpriteRenderer Food;
            public Vector3 BoxScale, PotScale;
            public void Dispose() => Scene.Dispose();
        }

        PickupScene StartPickup(string id, float seconds = 0.09f)
        {
            var shape = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape, shape);
            var potAt = new Vec2(2, 1);
            var display = new BoardDisplay(new BoardItem(potAt, GameSlotIds.Pot),
                new BoardItem(potAt, GameSlotIds.DishCooking(id)), new BoardItem(Point, GameSlotIds.Fire(1)),
                false, null, new[] { new PortDisplay(new Vec2(0, 1), true), new PortDisplay(new Vec2(12, 3), true) },
                Array.Empty<HazardDisplay>());
            source.SetBoard(display);
            var scene = new BoardPresenter(source, source, board, content.Catalog, services, shapes);
            scene.Initialize();
            Assert.That(scene.TryGetView("pot", out var pot), Is.True);
            Assert.That(scene.TryGetView("port.0", out var box), Is.True);
            var result = new PickupScene
            {
                Scene = scene,
                Food = pot.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == EntityView.ContentName),
                BoxArt = box.transform.Find(EntityView.VisualName),
                PotArt = pot.transform.Find(EntityView.VisualName)
            };
            result.BoxScale = result.BoxArt.localScale;
            result.PotScale = result.PotArt.localScale;
            Publish(new DishPickedUp(1, id, 0));
            view.Advance(seconds);
            return result;
        }

        // 中断前は、箱が上がり、鍋の中身は透明になっている
        static void AssertBoxRising(PickupScene scene)
        {
            Assert.That(scene.BoxArt.localPosition.y, Is.Positive);
            Assert.That(scene.Food.color.a, Is.Zero);
        }

        // 中断前は、鍋が沈み、鍋の中身が消えかけている（0 と 1 の間）
        static void AssertPotSinking(PickupScene scene)
        {
            Assert.That(scene.PotArt.localPosition.y, Is.Negative);
            Assert.That(scene.Food.color.a, Is.GreaterThan(0f).And.LessThan(1f));
        }

        void AssertRestored(PickupScene scene)
        {
            Assert.That(scene.BoxArt.localPosition, Is.EqualTo(Vector3.zero), "箱の高さ");
            Assert.That(scene.BoxArt.localScale, Is.EqualTo(scene.BoxScale), "箱の伸縮");
            Assert.That(scene.PotArt.localPosition, Is.EqualTo(Vector3.zero), "鍋の沈み");
            Assert.That(scene.PotArt.localScale, Is.EqualTo(scene.PotScale), "鍋の伸縮");
            Assert.That(scene.Food.color.a, Is.EqualTo(1f), "鍋の中身のα");
        }

        [Test]
        public void 受け取りの途中で退出すると箱と鍋の中身が元に戻る()
        {
            using var scene = StartPickup("hamburg_steak");
            AssertBoxRising(scene);
            presenter.Stop();
            AssertRestored(scene);
        }

        [Test]
        public void 受け取りの途中で皿が終わると箱と鍋の中身が元に戻る()
        {
            using var scene = StartPickup("hamburg_steak");
            AssertBoxRising(scene);
            Publish(new DishFailed(2, "hamburg_steak", new Vec2(2, 1), DishFailureReason.TimeUp));
            AssertRestored(scene);
        }

        // 着地（0.19 秒〜）の途中で中断しても、沈んだ鍋と消えかけた中身が元に戻る
        [Test]
        public void 受け取りの着地中に退出すると鍋の沈みと中身が元に戻る()
        {
            using var scene = StartPickup("hamburg_steak", 0.22f);
            AssertPotSinking(scene);
            presenter.Stop();
            AssertRestored(scene);
        }

        [Test]
        public void 受け取りの着地中に皿が終わると鍋の沈みと中身が元に戻る()
        {
            using var scene = StartPickup("hamburg_steak", 0.22f);
            AssertPotSinking(scene);
            Publish(new DishFailed(2, "hamburg_steak", new Vec2(2, 1), DishFailureReason.TimeUp));
            AssertRestored(scene);
        }

        [UnityTest]
        public IEnumerator Tickは移動した鍋の現在位置を演出へ渡す()
        {
            const string id = "hamburg_steak";
            var oldPot = new Vec2(5, 3);
            var newPot = new Vec2(11, 4);
            var previousDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 0.1f;
            try
            {
                yield return null; // 固定の経過時間が効くのを待つ
                Publish(new DishPickedUp(1, id, 0));
                var food = Active.Single();
                source.SetBoard(new BoardDisplay(new BoardItem(newPot, GameSlotIds.Pot), null,
                    new BoardItem(Point, GameSlotIds.Fire(1)), false, null,
                    new[] { new PortDisplay(new Vec2(0, 1), true) }, Array.Empty<HazardDisplay>()));
                float elapsed = 0f;
                for (int i = 0; i < 3; i++)
                {
                    yield return null;
                    elapsed += Time.deltaTime;
                    presenter.Tick();
                }
                // 飛行の終わり（0.25 秒）を過ぎ、受け取り全体（0.36 秒）の前
                Assert.That(elapsed, Is.InRange(0.25f, 0.35f));
                var projection = new StageProjection(content.Catalog.Stage);
                Assert.That(Vector2.Distance(food.transform.position, projection.ToWorld(new Vector2(newPot.X, newPot.Z))),
                    Is.LessThan(0.001f));
                Assert.That(Vector2.Distance(food.transform.position, projection.ToWorld(new Vector2(oldPot.X, oldPot.Z))),
                    Is.GreaterThan(1f));
            }
            finally
            {
                Time.captureDeltaTime = previousDelta;
            }
        }

        [Test]
        public void 到着と受取で発光を重ねず食材が移動する鍋を追い停止と退出に従う()
        {
            const string id = "hamburg_steak";
            Publish(new OrderArrived(1, id, 0));
            Assert.That(Active, Is.Empty);
            Publish(new DishPickedUp(1, id, 0));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OrderArrived, AudioIds.DishPickedUp }));
            var food = Active.Single();
            Assert.That(food.SlotId, Is.EqualTo(GameSlotIds.DishIngredients(id)));
            var projection = new StageProjection(content.Catalog.Stage);
            var start = projection.ToWorld(new Vector2(0, 1));
            Assert.That(Vector2.Distance(food.transform.position, start), Is.LessThan(0.001f));
            view.Advance(0.125f, new Vec2(8, 3));
            var middle = projection.ToWorld(new Vector2(4, 2));
            Assert.That(food.transform.position.x, Is.EqualTo(middle.x).Within(0.001f));
            Assert.That(food.transform.position.y, Is.GreaterThan(middle.y + 1f));
            var frozen = food.transform.position;
            source.State.Value = GameStatus.Paused;
            presenter.Tick();
            Assert.That(food.transform.position, Is.EqualTo(frozen));
            source.State.Value = GameStatus.Running;
            view.Advance(0.125f, new Vec2(9, 4));
            var finish = projection.ToWorld(new Vector2(9, 4));
            Assert.That(Vector2.Distance(food.transform.position, finish), Is.LessThan(0.001f));
            presenter.Stop();
            Assert.That(Active, Is.Empty);
        }

        [Test]
        public void 飛んでいる料理の描画順は今いる位置の奥行きに従う()
        {
            const string id = "hamburg_steak";
            Publish(new DishPickedUp(1, id, 0));
            var food = Active.Single();
            var art = food.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == EntityView.ArtName);
            var slot = content.Catalog.Slots[GameSlotIds.DishIngredients(id)];
            // 口は奥行き 1。鍋の奥行き 4 に着くと、描画順も 4 の値になる。
            Assert.That(art.sortingOrder,
                Is.EqualTo(SortingLayers.OrderFor(SortingLayers.Effect, 1f, slot.Elevation, slot.Order)));
            view.Advance(0.25f, new Vec2(11, 4));
            Assert.That(art.sortingOrder,
                Is.EqualTo(SortingLayers.OrderFor(SortingLayers.Effect, 4f, slot.Elevation, slot.Order)));
        }

        [Test, Category("W65"), Description("W65-04")]
        public void 同時完成と納品は料理を二重に描かず指定口に運び音を順番に鳴らす()
        {
            const string id = "hamburg_steak";
            Publish(new DishCompleted(4, id, new Vec2(5, 3)));
            source.Requests.OnNext(new EffectRequest(EffectKind.DeliverySucceeded, 4, null, null,
                AudioIds.DeliverySucceeded, id, 0));
            var food = Active.Single();
            var projection = new StageProjection(content.Catalog.Stage);
            Assert.That(food.SlotId, Is.EqualTo(GameSlotIds.DishDone(id)));
            Assert.That(Vector2.Distance(food.transform.position, projection.ToWorld(new Vector2(5, 3))),
                Is.LessThan(0.001f));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted }), "納品音は着地まで鳴らさない");
            var origin = food.transform.position;
            // 納品の後に空の鍋が動いても、料理は納品した地点から飛ぶ
            source.SetBoard(new BoardDisplay(new BoardItem(new Vec2(10, 5), GameSlotIds.Pot), null,
                new BoardItem(new Vec2(4, 3), GameSlotIds.Fire(1)), false, null,
                new[] { new PortDisplay(new Vec2(0, 1), true) }, Array.Empty<HazardDisplay>()));
            presenter.Advance(0.05f);
            Assert.That(food.transform.position, Is.EqualTo(origin));
            Assert.That(food.transform.localScale.x, Is.GreaterThan(1f));
            presenter.Advance(0.20f);
            Assert.That(Vector2.Distance(food.transform.position, projection.ToWorld(new Vector2(0, 1))),
                Is.LessThan(0.001f));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted, AudioIds.DeliverySucceeded }));
            presenter.Advance(0.12f);
            Assert.That(Active, Is.Empty);
            Assert.That(services.Sounds.Count, Is.EqualTo(2));
        }

        [Test]
        public void 反応が0Tickでも納品中の料理を次皿に持ち越さない()
        {
            source.Requests.OnNext(new EffectRequest(EffectKind.DeliverySucceeded, 4, null, null,
                AudioIds.DeliverySucceeded, "fried_rice", 0));
            Assert.That(Active.Single().SlotId, Is.EqualTo(GameSlotIds.DishDone("fried_rice")));
            Publish(new DishPickedUp(5, "hamburg_steak", 0));
            Assert.That(Active.Single().SlotId, Is.EqualTo(GameSlotIds.DishIngredients("hamburg_steak")));
        }

        void Deliver(ReactionKind? reaction, int port = 0) => source.Requests.OnNext(new EffectRequest(
            EffectKind.DeliverySucceeded, 4, null, null, AudioIds.DeliverySucceeded, "hamburg_steak", port, reaction: reaction));

        // 星の入れ物（納品口の上に置く）と、今見えている星
        EntityView[] StarRoots() => Active.Where(entity => entity.name == "Effect.DeliveryStars").ToArray();

        SpriteRenderer[] Stars() => board.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.name == "DeliveryStar" && r.enabled).ToArray();

        static readonly string[] DeliverySound = { AudioIds.DeliverySucceeded };

        [Test, Category("W65"), Description("W65-01")]
        public void W65_01_納品成功の音は着地で一度だけ鳴る()
        {
            Deliver(ReactionKind.Great);
            Assert.That(services.Sounds, Is.Empty, "要求と同時には鳴らさない");
            presenter.Advance(0.24f);
            Assert.That(services.Sounds, Is.Empty, "着地の直前");
            presenter.Advance(0.02f);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound));
            for (int i = 0; i < 3; i++) presenter.Advance(1f);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound), "着地の後に鳴らし直さない");
        }

        [Test, Category("W65"), Description("W65-02")]
        public void W65_02_待っている納品音は一時停止で止まり再開で一度だけ鳴る()
        {
            Deliver(ReactionKind.Great);
            presenter.Advance(0.1f);
            source.State.Value = GameStatus.Paused;
            for (int i = 0; i < 3; i++) presenter.Advance(1f);
            Assert.That(services.Sounds, Is.Empty);
            Assert.That(StarRoots(), Is.Empty);

            source.State.Value = GameStatus.Running;
            Assert.That(services.Sounds, Is.Empty, "再開した瞬間には鳴らさない");
            presenter.Advance(0.1f);
            Assert.That(services.Sounds, Is.Empty, "停止の前と合わせて 0.2 秒");
            presenter.Advance(0.06f);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound), "停止の前の続きから進む");
            Assert.That(StarRoots(), Has.Length.EqualTo(1));

            // 星が出ている途中の停止でも、星は止まったまま残る
            presenter.Advance(0.1f);
            var positions = Stars().Select(star => star.transform.position).ToArray();
            Assert.That(positions, Is.Not.Empty);
            source.State.Value = GameStatus.Paused;
            presenter.Advance(1f);
            Assert.That(Stars().Select(star => star.transform.position), Is.EqualTo(positions));
        }

        [Test, Category("W65"), Description("W65-03")]
        public void W65_03_着地の前に退出すると納品音も星も出ず入り直しても出ない()
        {
            Deliver(ReactionKind.Great);
            presenter.Advance(0.1f);
            presenter.Dispose();
            presenter.Advance(1f);
            Assert.That(services.Sounds, Is.Empty);
            Assert.That(Active, Is.Empty);

            presenter = new EffectPresenter(source, source, source, view, services);
            presenter.Initialize();
            presenter.Advance(1f);
            Assert.That(services.Sounds, Is.Empty, "前の画面の音を持ち越さない");
            Assert.That(Active, Is.Empty);

            // 星が出ている途中の退出でも、星を残さない
            Deliver(ReactionKind.Great);
            presenter.Advance(0.3f);
            Assert.That(StarRoots(), Has.Length.EqualTo(1));
            presenter.Dispose();
            Assert.That(Active, Is.Empty);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound));
        }

        [Test, Category("W65"), Description("W65-05")]
        public void W65_05_星は着地の時刻に指定の納品口から外へ飛び終わると消える()
        {
            BoardDisplay WithPorts(params PortDisplay[] ports) => new BoardDisplay(
                new BoardItem(new Vec2(5, 3), GameSlotIds.Pot), null, new BoardItem(new Vec2(4, 3), GameSlotIds.Fire(1)),
                false, null, ports, Array.Empty<HazardDisplay>());
            source.SetBoard(WithPorts(new PortDisplay(new Vec2(0, 1), true), new PortDisplay(new Vec2(12, 3), true)));
            Deliver(ReactionKind.Great, port: 1);
            // 着地の前に公開状態の口が替わっても、納品した口から出す
            source.SetBoard(WithPorts(new PortDisplay(new Vec2(0, 1), true), new PortDisplay(new Vec2(3, 5), true)));
            presenter.Advance(0.24f);
            Assert.That(StarRoots(), Is.Empty, "着地より先に出さない");

            presenter.Advance(0.02f);
            var root = StarRoots().Single();
            Assert.That(root.SlotId, Is.EqualTo(GameSlotIds.Star));
            var port = new StageProjection(content.Catalog.Stage).ToWorld(new Vector2(12, 3));
            Assert.That(Vector2.Distance(root.transform.position, port + Vector2.up * 0.65f), Is.LessThan(0.001f));
            var first = Stars().Single();
            Assert.That(first.sprite, Is.SameAs(services.Sprite));
            Assert.That(first.sortingLayerName, Is.EqualTo(SortingLayers.Effect));
            float near = first.transform.localPosition.magnitude;
            presenter.Advance(0.15f);
            Assert.That(first.transform.localPosition.magnitude, Is.GreaterThan(near + 0.5f), "口から離れていく");

            presenter.Advance(0.16f + 0.36f);
            Assert.That(StarRoots(), Is.Empty);
            Assert.That(Stars(), Is.Empty);
        }

        [TestCase(ReactionKind.Great, 1, 5)]
        [TestCase(ReactionKind.Good, 3, 3)]
        [TestCase(ReactionKind.Meh, 0, 0)]
        [TestCase(ReactionKind.Angry, 0, 0)]
        [Category("W65"), Description("W65-06")]
        public void W65_06_星の数は段で変わり大満足だけ少しずつずれて出る(ReactionKind reaction, int early, int all)
        {
            Deliver(reaction);
            presenter.Advance(DeliveryTiming.LandingSeconds);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound), "音は段で変えない");
            presenter.Advance(0.02f);
            Assert.That(Stars(), Has.Length.EqualTo(early));
            presenter.Advance(0.15f);
            Assert.That(Stars(), Has.Length.EqualTo(all));
            presenter.Advance(1f);
            Assert.That(Stars(), Is.Empty);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound));
        }

        [TestCase(EffectKind.DishPickedUp)]
        [TestCase(EffectKind.DishFailed)]
        [Category("W65"), Description("W65-06b")]
        public void W65_06b_次の皿の受け取りと失敗で料理は打ち切っても納品音と星は残る(EffectKind next)
        {
            const string id = "hamburg_steak";
            Deliver(ReactionKind.Good);
            presenter.Advance(0.1f);
            source.Requests.OnNext(next == EffectKind.DishPickedUp
                ? new EffectRequest(next, 5, null, null, null, id, 0)
                : new EffectRequest(next, 5, null, Point, null, id, failureReason: DishFailureReason.TimeUp));
            Assert.That(Active.Any(entity => entity.SlotId == GameSlotIds.DishDone(id)), Is.False, "納品の料理は打ち切る");
            Assert.That(services.Sounds, Is.Empty, "打ち切りで早めない");
            presenter.Advance(0.15f);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound));
            presenter.Advance(0.02f);
            Assert.That(Stars(), Has.Length.EqualTo(3));

            // 星が出ている途中に打ち切りが来ても、星は最後まで流す
            source.Requests.OnNext(new EffectRequest(EffectKind.DishPickedUp, 6, null, null, null, id, 0));
            Assert.That(Stars(), Has.Length.EqualTo(3));
            presenter.Advance(1f);
            Assert.That(Stars(), Is.Empty);
            Assert.That(services.Sounds, Is.EqualTo(DeliverySound));
        }

        [Test, Category("W65"), Description("W65-12")]
        public void W65_12_納品の始めに鍋が沈んで跳ね打ち切りで元に戻る()
        {
            var shape = HitShape.Circle(0.5f);
            using var scene = new BoardPresenter(source, source, board, content.Catalog, services,
                new HitShapeSet(shape, shape, shape, shape, shape, shape));
            scene.Initialize();
            Assert.That(scene.TryGetView("pot", out var pot), Is.True);
            var art = pot.transform.Find(EntityView.VisualName);
            var foot = pot.transform.position;
            var scale = art.localScale;

            Deliver(ReactionKind.Good);
            presenter.Advance(0.03f);
            Assert.That(art.localPosition.y, Is.Negative, "0.06 秒まで沈む");
            presenter.Advance(0.09f);
            Assert.That(art.localPosition.y, Is.Positive, "その後に跳ねる");
            Assert.That(pot.transform.position, Is.EqualTo(foot), "足元は動かさない");
            presenter.Advance(0.08f);
            Assert.That(art.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(art.localScale, Is.EqualTo(scale));

            Deliver(ReactionKind.Good);
            presenter.Advance(0.12f);
            Assert.That(art.localPosition.y, Is.Positive);
            presenter.Stop();
            Assert.That(art.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(art.localScale, Is.EqualTo(scale));
        }

        [Test, Category("W65"), Description("W65-14")]
        public void W65_14_営業終了では着地を待たずに納品音を一度だけ鳴らす()
        {
            // 最後の Tick は、Finished が届いた後に事象が届く。結果画面へ移る前に鳴らし切る
            source.State.Value = GameStatus.Finished;
            Publish(new DishCompleted(4, dish, Point));
            Deliver(ReactionKind.Great);
            var both = new[] { AudioIds.BusinessEnded, AudioIds.DishCompleted, AudioIds.DeliverySucceeded };
            Assert.That(services.Sounds, Is.EqualTo(both));
            presenter.Advance(DeliveryTiming.LandingSeconds);
            Assert.That(services.Sounds, Is.EqualTo(both), "着地でもう一度鳴らさない");
            Assert.That(StarRoots(), Has.Length.EqualTo(1), "星は予定の時刻に出す");
            presenter.Advance(1f);
            presenter.Dispose();
            Assert.That(services.Sounds, Is.EqualTo(both));

            // 着地を待つ間に営業が終わったときも、その場で鳴らす
            services.Sounds.Clear();
            source.State.Value = GameStatus.Running;
            presenter = new EffectPresenter(source, source, source, view, services);
            presenter.Initialize();
            Deliver(ReactionKind.Great);
            presenter.Advance(0.1f);
            Assert.That(services.Sounds, Is.Empty);
            source.State.Value = GameStatus.Finished;
            var endedAfterDelivery = new[] { AudioIds.DeliverySucceeded, AudioIds.BusinessEnded };
            Assert.That(services.Sounds, Is.EqualTo(endedAfterDelivery));
            presenter.Advance(1f);
            presenter.Dispose();
            Assert.That(services.Sounds, Is.EqualTo(endedAfterDelivery));
        }

        [Test]
        public void BusinessEndSoundPlaysOnceOnFinishAndNeverOnPauseExitOrResubscription()
        {
            source.State.Value = GameStatus.Paused;
            source.State.Value = GameStatus.Running;
            Assert.That(services.Sounds, Is.Empty);
            presenter.Dispose();
            Assert.That(services.Sounds, Is.Empty);

            presenter = new EffectPresenter(source, source, source, view, services);
            presenter.Initialize();
            source.State.Value = GameStatus.Finished;
            source.State.ForceNotify();
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.BusinessEnded }));
            presenter.Dispose();

            presenter = new EffectPresenter(source, source, source, view, services);
            presenter.Initialize();
            source.State.ForceNotify();
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.BusinessEnded }));
        }

        SpriteRenderer[] Smoke() => board.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.name == "BurnSmoke" && r.enabled).ToArray();

        [Test]
        public void W80_11_焦げの揺れの間も口ごとのベルトは盤面と一緒に動き_絵の大きさは変わらない()
        {
            // シーンのベルトは、その側にベルトがある印。絵は口ごとに BoardPresenter が出す
            foreach (var slot in new[] { GameSlotIds.LeftBelt, GameSlotIds.RightBelt })
            {
                var marker = board.CreateEntity(slot);
                marker.SlotId = slot;
                ((List<EntityView>)board.FixedViews).Add(marker);
            }
            var shape = HitShape.Circle(0.3f);
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape, shape);
            var display = new BoardDisplay(new BoardItem(new Vec2(5, 3), GameSlotIds.Pot), null,
                new BoardItem(new Vec2(4, 3), GameSlotIds.Fire(1)), false, null,
                new[] { new PortDisplay(new Vec2(0, 1), false), new PortDisplay(new Vec2(12, 3), false) },
                Array.Empty<HazardDisplay>());
            source.SetBoard(display);
            using var scene = new BoardPresenter(source, source, board, content.Catalog, services, shapes);
            scene.Initialize();
            Assert.That(scene.TryGetView("belt.0", out var left), Is.True);
            Assert.That(scene.TryGetView("belt.1", out var right), Is.True);
            var belts = new[] { left, right };
            var rest = belts.Select(belt => belt.transform.position).ToArray();
            SpriteRenderer Art(EntityView belt) => belt.GetComponentsInChildren<SpriteRenderer>().Single(r => r.sprite != null);
            var size = belts.Select(belt => Art(belt).bounds.size).ToArray();
            var origin = board.transform.position;

            void CheckFollowing(string label)
            {
                var shift = board.transform.position - origin;
                for (var i = 0; i < belts.Length; i++)
                {
                    Assert.That(Vector3.Distance(belts[i].transform.position, rest[i] + shift), Is.LessThan(1e-4f),
                        $"{label}: belt.{i} は盤面と同じだけ動く");
                    Assert.That(Vector3.Distance(Art(belts[i]).bounds.size, size[i]), Is.LessThan(1e-4f),
                        $"{label}: belt.{i} の絵の大きさは変わらない");
                }
            }

            Publish(new DishFailed(1, dish, Point, DishFailureReason.Burn));
            Assert.That(board.transform.position.x, Is.Not.EqualTo(origin.x), "揺れている");
            CheckFollowing("揺れの直後");
            view.Advance(0.28f);
            CheckFollowing("揺れの途中");
            source.SetBoard(display); // 揺れの途中に描き直しても、揺れの分だけずれない
            CheckFollowing("揺れの途中の描き直し");
            view.Clear();
            Assert.That(board.transform.position, Is.EqualTo(origin));
            for (var i = 0; i < belts.Length; i++)
                Assert.That(Vector3.Distance(belts[i].transform.position, rest[i]), Is.LessThan(1e-4f), $"belt.{i} は元の位置に戻る");
        }

        [UnityTest]
        public IEnumerator 焦げで盤面が揺れ煙が広がり一時停止を挟んでも元の位置に戻る()
        {
            var origin = new Vector3(1, 2, 0);
            board.transform.position = origin;
            var background = board.CreateEntity("Backdrop");
            background.SlotId = GameSlotIds.Backdrop;
            ((List<EntityView>)board.FixedViews).Add(background);
            var fixedPoint = background.transform.position;
            Publish(new DishFailed(1, dish, Point, DishFailureReason.Burn));
            var clouds = Smoke();
            Assert.That(clouds, Has.Length.EqualTo(5));
            var initialScale = clouds[2].transform.localScale.x;
            var offset = board.transform.position - origin;
            Assert.That(offset.x, Is.EqualTo(0.34f).Within(0.001f));
            Assert.That(offset.y, Is.Zero);
            Assert.That(Vector3.Distance(background.transform.position, fixedPoint), Is.LessThan(0.0001f));
            Publish(new OilHitFire(2, 3, Point));
            var flare = Active.Single(e => e.SlotId == GameSlotIds.Flare);
            var foot = new StageProjection(content.Catalog.Stage).ToWorld(new Vector2(Point.X, Point.Z));
            Assert.That(Vector2.Distance(flare.transform.position, foot + (Vector2)offset), Is.LessThan(0.0001f));

            source.State.Value = GameStatus.Paused;
            yield return null;
            presenter.Tick();
            Assert.That(board.transform.position, Is.EqualTo(origin + offset));
            Assert.That(clouds[2].transform.localScale.x, Is.EqualTo(initialScale));
            source.State.Value = GameStatus.Running;
            view.Advance(0.28f);
            var moved = board.transform.position - origin;
            Assert.That(moved.x, Is.LessThan(-0.2f));
            Assert.That(moved.y, Is.Zero);
            Assert.That(Vector3.Distance(background.transform.position, fixedPoint), Is.LessThan(0.0001f));
            Assert.That(Vector2.Distance(flare.transform.position, foot + (Vector2)moved), Is.LessThan(0.0001f));
            var scale = content.Catalog.Slots[GameSlotIds.Smoke].Scale;
            Assert.That(clouds[2].transform.localScale.x, Is.EqualTo(scale * 1.55f * 1.5f).Within(0.001f));
            Assert.That(clouds[0].transform.position.x, Is.LessThan(foot.x));
            Assert.That(clouds[4].transform.position.x, Is.GreaterThan(foot.x));
            view.Advance(0.66f); // 0.94秒
            Assert.That(board.transform.position.x, Is.Not.EqualTo(origin.x));
            Assert.That(board.transform.position.y, Is.EqualTo(origin.y));
            view.Advance(0.06f); // 1秒
            Assert.That(board.transform.position, Is.EqualTo(origin));
            view.Advance(0.75f); // 1.75秒
            Assert.That(clouds[2].color.a, Is.InRange(0.1f, 0.9f));
            view.Advance(0.26f);
            Assert.That(board.transform.position, Is.EqualTo(origin));
            Assert.That(Smoke(), Is.Empty);
            Assert.That(Active.Single(), Is.SameAs(background));
            Assert.That(Vector3.Distance(background.transform.position, fixedPoint), Is.LessThan(0.0001f));
        }

        [Test]
        public void 焦げで揺れている途中に盤面が描き直した絵も揺れについてきて_止まると元の位置に戻る()
        {
            var shape = HitShape.Circle(0.3f);
            using var boardPresenter = new BoardPresenter(source, source, board, content.Catalog, services,
                new HitShapeSet(shape, shape, shape, shape, shape, shape));
            boardPresenter.Initialize();
            var projection = new StageProjection(content.Catalog.Stage);
            var potFoot = projection.ToWorld(new Vector2(5, 3));
            var warningFoot = projection.ToWorld(new Vector2(Point.X, Point.Z));
            Publish(new DishFailed(1, dish, Point, DishFailureReason.Burn));
            view.Advance(0.28f);
            var moved = (Vector2)board.transform.position;
            Assert.That(moved.x, Is.LessThan(-0.2f), "揺れている途中");

            // 公開状態の更新で、鍋と予告を揺れの途中に描き直す
            source.SetHazards(new HazardDisplay(7, HazardKinds.Oil, new BoardItem(Point, GameSlotIds.Warning)));
            var pot = Active.Single(entity => entity.SlotId == GameSlotIds.Pot);
            var warning = Active.Single(entity => entity.SlotId == GameSlotIds.Warning);
            Assert.That(Vector2.Distance(pot.transform.position, potFoot + moved), Is.LessThan(0.0001f), "描き直した鍋も揺れについてくる");
            Assert.That(Vector2.Distance(warning.transform.position, warningFoot + moved), Is.LessThan(0.0001f), "新しい予告も揺れについてくる");

            view.Advance(0.72f); // 1秒
            Assert.That(board.transform.position, Is.EqualTo(Vector3.zero));
            Assert.That(Vector2.Distance(pot.transform.position, potFoot), Is.LessThan(0.0001f), "揺れが止まれば元の位置");
            Assert.That(Vector2.Distance(warning.transform.position, warningFoot), Is.LessThan(0.0001f), "予告も元の位置");
        }

        [TestCase(0.1f)]
        [TestCase(0.9f)]
        public void 手前と奥で煙の接地点と幅に投影を適用する(float depth)
        {
            var projection = new StageProjection(content.Catalog.Stage);
            var pos = new Vec2(3, projection.Board.y * depth);
            Publish(new DishFailed(1, dish, pos, DishFailureReason.Burn));
            view.Advance(0.45f);
            var cloud = Smoke()[2];
            var slot = content.Catalog.Slots[GameSlotIds.Smoke];
            var pivot = Vector2.Scale(new Vector2(slot.Pivot.X, slot.Pivot.Y), cloud.sprite.rect.size);
            var local = (pivot - cloud.sprite.pivot) / cloud.sprite.pixelsPerUnit;
            var logical = new Vector2(pos.X, pos.Z);
            var distortion = projection.Distortion(GameSlotIds.Smoke, logical);
            var offset = Vector2.up * (slot.Elevation + 1.9f * 1.5f + 2.4f * 0.45f / 2f);
            var expected = projection.ToWorld(logical) + (Vector2)board.transform.position + distortion.Apply(offset);
            Assert.That(Vector2.Distance(cloud.transform.TransformPoint(local), expected), Is.LessThan(0.0001f));
            var width = Vector2.right * (slot.Scale * 1.55f * 1.5f);
            Assert.That(Vector2.Distance(cloud.transform.TransformVector(Vector3.right), distortion.Apply(width)),
                Is.LessThan(0.0001f));
        }

        [Test]
        public void 揺れの途中に退出しても盤面の位置を戻し煙を残さない()
        {
            Publish(new DishFailed(1, dish, Point, DishFailureReason.Overcook));
            Assert.That(Smoke(), Has.Length.EqualTo(5));
            presenter.Dispose();
            Assert.That(board.transform.position, Is.EqualTo(Vector3.zero));
            Assert.That(Smoke(), Is.Empty);
        }

        [TestCase(DishFailureReason.Burn, true)]
        [TestCase(DishFailureReason.Overcook, true)]
        [TestCase(DishFailureReason.ZeroScore, false)]
        [TestCase(DishFailureReason.TimeUp, false)]
        public void 焦げ表示の条件と次の皿の受取(DishFailureReason reason, bool burnt)
        {
            Publish(new DishFailed(1, dish, Point, reason));
            Assert.That(Active.Single().SlotId == GameSlotIds.DishBurnt(dish), Is.EqualTo(burnt));
            Assert.That(Smoke().Length, Is.EqualTo(burnt ? 5 : 0));
            Assert.That(board.transform.position != Vector3.zero, Is.EqualTo(burnt));
            source.Requests.OnNext(new EffectRequest(EffectKind.DishPickedUp, 1, null, null, null, dish, 0));
            Assert.That(board.transform.position, Is.EqualTo(Vector3.zero));
            Assert.That(Smoke(), Is.Empty);
            Assert.That(Active.Any(e => e.SlotId == GameSlotIds.DishBurnt(dish)), Is.False);
        }

        [Test]
        public void 完成直後に鍋を動かしても元の位置にもう一皿残らない()
        {
            const string id = "hamburg_steak";
            var shape = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape, shape);
            BoardDisplay DoneAt(Vec2 position) => new BoardDisplay(new BoardItem(position, GameSlotIds.Pot),
                new BoardItem(position, GameSlotIds.DishDone(id)), new BoardItem(Point, GameSlotIds.Fire(1)),
                false, null, Array.Empty<PortDisplay>(), Array.Empty<HazardDisplay>());
            source.SetBoard(DoneAt(Point));
            using var scene = new BoardPresenter(source, source, board, content.Catalog, services, shapes);
            scene.Initialize();
            Assert.That(scene.TryGetView("pot", out var pot), Is.True);
            var origin = pot.transform.position;
            Publish(new DishCompleted(4, id, Point));
            source.SetBoard(DoneAt(new Vec2(7, 3)));
            view.Advance(0.2f);
            Assert.That(pot.transform.position, Is.Not.EqualTo(origin));
            var dishes = board.GetComponentsInChildren<SpriteRenderer>()
                .Where(r => r.name == EntityView.ContentName && r.enabled && r.color.a > 0f).ToArray();
            Assert.That(dishes, Has.Length.EqualTo(1));
            Assert.That(dishes[0].transform.IsChildOf(pot.transform), Is.True);
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted }));
        }

        // 料理の絵は鍋と同じ範囲で書き出してある。演出の間に常設の鍋が動いても、もう1つの鍋が見えてはいけない
        [Test]
        public void W48_ハンバーグの完成と焦げの演出は鍋を見せず料理だけを残す()
        {
            const string hamburg = "hamburg_steak";
            var sprites = new StubSprites();
            presenter.Dispose();
            view = new EffectView(board, content.Catalog, sprites);
            presenter = new EffectPresenter(source, source, source, view, services);
            presenter.Initialize();
            try
            {
                var pot = sprites.GetSprite(GameSlotIds.Pot);
                foreach (var (gameEvent, slotId, other) in new (GameEvent, string, string)[]
                {
                    (new DishCompleted(1, hamburg, Point), GameSlotIds.DishDone(hamburg), GameSlotIds.DishBurnt(hamburg)),
                    (new DishFailed(2, hamburg, Point, DishFailureReason.Burn), GameSlotIds.DishBurnt(hamburg), GameSlotIds.DishDone(hamburg))
                })
                {
                    view.Clear();
                    Publish(gameEvent);

                    var entity = Active.Single();
                    var renderers = entity.GetComponentsInChildren<SpriteRenderer>();
                    Assert.That(entity.SlotId, Is.EqualTo(slotId));
                    var art = renderers.Single(r => r.name == EntityView.ArtName);
                    Assert.That(art.color.a, Is.EqualTo(0f), slotId + " の鍋の絵は透明");
                    var food = renderers.Single(r => r.name == EntityView.ContentName);
                    Assert.That(food.enabled && food.color.a > 0f, Is.True, slotId + " の料理の絵");
                    Assert.That(food.sprite, Is.SameAs(sprites.GetSprite(slotId)), slotId + " の料理の絵");
                    Assert.That(food.sprite, Is.Not.SameAs(pot), slotId + " に鍋の絵を描かない");
                    Assert.That(food.sprite, Is.Not.SameAs(sprites.GetSprite(other)), slotId + " と " + other + " を取り違えない");
                }
            }
            finally
            {
                presenter.Dispose();
                presenter = null;
                view.Clear();
                sprites.Dispose();
            }
        }

        [Test]
        public void 同じTickで完成した料理は事象の地点に現れ納品時の鍋から指定口へ飛ぶ()
        {
            // 完成事象と納品時の盤面で位置の取り違えを検出できるよう、異なる座標を与える。
            var pot = new Vec2(5, 3);
            var target = new Vec2(12, 3);
            source.SetBoard(new BoardDisplay(new BoardItem(pot, GameSlotIds.Pot), null,
                new BoardItem(new Vec2(4, 3), GameSlotIds.Fire(1)), false, null,
                new[] { new PortDisplay(new Vec2(0, 1), true), new PortDisplay(target, true) },
                Array.Empty<HazardDisplay>()));
            var projection = new StageProjection(content.Catalog.Stage);
            Vector2 World(Vec2 p) => projection.ToWorld(new Vector2(p.X, p.Z));
            Vector2 FoodPosition() => Active.Single(e => e.SlotId == GameSlotIds.DishDone(dish)).transform.position;

            Publish(new DishCompleted(4, dish, Point));
            Assert.That(FoodPosition(), Is.EqualTo(World(Point)));

            // Publish は保持中の注文を渡さないため、納品要求には料理と右の口を明示する。
            source.Requests.OnNext(new EffectRequest(EffectKind.DeliverySucceeded, 4, null, null,
                AudioIds.DeliverySucceeded, dishId: dish, portIndex: 1));
            Assert.That(FoodPosition(), Is.EqualTo(World(pot)));
            view.Advance(0.125f);
            Assert.That(FoodPosition().x, Is.GreaterThan(World(pot).x).And.LessThan(World(target).x));
            view.Advance(0.125f);
            Assert.That(Vector2.Distance(FoodPosition(), World(target)), Is.LessThan(0.001f));
        }

        [Test]
        public void 到着と受取が同じTickでも発光を重ねず両方の音を鳴らす()
        {
            Publish(new OrderArrived(1, dish, 0));
            Publish(new DishPickedUp(1, dish, 0));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OrderArrived, AudioIds.DishPickedUp }));
            Assert.That(Active.Any(entity => entity.SlotId == GameSlotIds.PortHighlight), Is.False);
        }

        [Test]
        public void 工程変更は盤面にカードを出さず完了音を一度鳴らす()
        {
            Publish(new StepAdvanced(1, dish, 1));
            Assert.That(Active, Is.Empty);
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.StepAdvanced }));
        }

        // W69: 納品した料理を皿（dish.plate）に載せて見せる（仕様書 12.2）。
        SpriteRenderer[] Plates() => board.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.name == EntityView.PlateName).ToArray();

        [Test, Category("W69"), Description("W69-05")]
        public void W69_05_納品した料理の後ろに皿が出て箱へ飛び込む間いっしょに動く()
        {
            Deliver(ReactionKind.Good);
            // 期待値は皿のスロットと絵から計算する（鍋の値を当てる・皿を置かない実装を検出するため）
            var plateSlot = content.Catalog.Slots[GameSlotIds.DishPlate];
            var potSlot = content.Catalog.Slots[GameSlotIds.Pot];
            Assert.That(plateSlot.Scale, Is.Not.EqualTo(potSlot.Scale), "皿と鍋の倍率が同じだと取り違えを検出できない");
            var sprite = services.Sprite;
            var size = sprite.rect.size / sprite.pixelsPerUnit;
            var importPivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            var offset = Vector2.Scale(importPivot - new Vector2(plateSlot.Pivot.X, plateSlot.Pivot.Y), size) * plateSlot.Scale
                + Vector2.up * plateSlot.Elevation;
            foreach (float seconds in new[] { 0f, 0.15f })
            {
                presenter.Advance(seconds);
                var food = Active.Single(entity => entity.name == "Effect.DeliverySucceeded");
                var root = food.transform.Find(EntityView.VisualName);
                var art = root.Find(EntityView.ArtName);
                var plate = root.Find(EntityView.PlateName);
                Assert.That(plate, Is.Not.Null, seconds + " 秒の皿");
                var plateRenderer = plate.GetComponent<SpriteRenderer>();
                var contentRenderer = art.Find(EntityView.ContentName).GetComponent<SpriteRenderer>();
                Assert.That(plateRenderer.enabled, Is.True, seconds + " 秒の皿");
                Assert.That(plateRenderer.sortingLayerName, Is.EqualTo(contentRenderer.sortingLayerName));
                Assert.That(plateRenderer.sortingOrder, Is.LessThan(contentRenderer.sortingOrder), "料理より後ろ");
                Assert.That(Quaternion.Angle(art.localRotation, Quaternion.identity), Is.GreaterThan(0.01f),
                    seconds + " 秒の歪みの回転 θ が 0 でない（回転の比較が空振りしない）");
                Assert.That(Quaternion.Angle(plate.localRotation, art.localRotation), Is.LessThan(0.01f),
                    seconds + " 秒でも料理と同じ歪みの回転");
                Assert.That(plate.localScale.x, Is.EqualTo(plateSlot.Scale).Within(1e-5f), seconds + " 秒の皿の倍率 x");
                Assert.That(plate.localScale.y, Is.EqualTo(plateSlot.Scale).Within(1e-5f), seconds + " 秒の皿の倍率 y");
                Assert.That(plate.localScale.z, Is.EqualTo(1f).Within(1e-5f), seconds + " 秒の皿の倍率 z");
                var expected = art.localRotation * new Vector3(offset.x, offset.y, 0f);
                Assert.That(plate.localPosition.x, Is.EqualTo(expected.x).Within(1e-4f), seconds + " 秒の皿の位置 x");
                Assert.That(plate.localPosition.y, Is.EqualTo(expected.y).Within(1e-4f), seconds + " 秒の皿の位置 y");
                Assert.That(plate.localPosition.z, Is.EqualTo(expected.z).Within(1e-4f), seconds + " 秒の皿の位置 z");
            }
        }

        [Test, Category("W69"), Description("W69-06")]
        public void W69_06_受け取りと失敗と炎上では皿を出さない()
        {
            const string id = "hamburg_steak";
            var shape = HitShape.Circle(0.5f);
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape, shape);
            source.SetBoard(new BoardDisplay(new BoardItem(Point, GameSlotIds.Pot),
                new BoardItem(Point, GameSlotIds.DishDone(id)), new BoardItem(Point, GameSlotIds.Fire(1)),
                false, null, new[] { new PortDisplay(new Vec2(0, 1), true) }, Array.Empty<HazardDisplay>()));
            using var scene = new BoardPresenter(source, source, board, content.Catalog, services, shapes);
            scene.Initialize();
            Assert.That(board.GetComponentsInChildren<SpriteRenderer>()
                .Any(r => r.name == EntityView.ContentName && r.enabled), Is.True, "鍋の中に料理がある");
            Assert.That(Plates(), Is.Empty, "盤面の鍋の中身には皿を付けない");

            source.Requests.OnNext(new EffectRequest(EffectKind.DishPickedUp, 1, null, null, null, id, 0));
            Assert.That(Active.Any(entity => entity.SlotId == GameSlotIds.DishIngredients(id)), Is.True);
            Assert.That(Plates(), Is.Empty, "受け取り");
            foreach (var reason in new[]
                { DishFailureReason.Burn, DishFailureReason.Oil, DishFailureReason.Overcook, DishFailureReason.TimeUp })
            {
                view.Clear();
                Publish(new DishFailed(1, id, Point, reason));
                Assert.That(Active.Any(entity => entity.name.StartsWith("Effect.", StringComparison.Ordinal)), Is.True,
                    reason.ToString());
                Assert.That(Plates(), Is.Empty, "失敗 " + reason);
            }
            view.Clear();
            Publish(new OilHitFire(1, 3, Point));
            Assert.That(Active.Any(entity => entity.name == "Effect.OilHitFire"), Is.True);
            Assert.That(Plates(), Is.Empty, "炎上");

            // 皿を探す検査が空振りしていないことを、納品で確かめる
            view.Clear();
            Deliver(ReactionKind.Good);
            Assert.That(Plates().Where(plate => plate.enabled).ToArray(), Has.Length.EqualTo(1), "納品には皿が出る");
        }

        public enum PlateSetup { NoImage, MissingFile, Omitted }

        // 本物の ISpriteResolver（PresentationService）で皿の絵を解決する Scope。catalog の皿の指定を setup で変える
        LifetimeScope PlateScope(PlateSetup setup, string image, out EffectView plateView)
        {
            var data = ContentData.Read(file => Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            switch (setup)
            {
                case PlateSetup.NoImage: data.Visuals.Dish.Plate.Image = image; break;
                case PlateSetup.MissingFile: data.Visuals.Dish.Plate.Image = "dish/w69_missing.png"; break;
                default: data.Visuals.Dish.Plate = null; break;
            }
            var catalog = new GameContent(data, "normal").Catalog;
            var scope = LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance(catalog);
                builder.RegisterPresentationServices();
            });
            plateView = new EffectView(board, catalog, scope.Container.Resolve<ISpriteResolver>());
            return scope;
        }

        static readonly Vec2 PlatePort = new Vec2(12, 3);

        EffectRequest PlateDelivery() => new EffectRequest(EffectKind.DeliverySucceeded, 2, null, null,
            AudioIds.DeliverySucceeded, "hamburg_steak", 1);

        Sprite PlateSprite() => board.GetComponentsInChildren<SpriteRenderer>()
            .Single(r => r.name == EntityView.PlateName && r.enabled).sprite;

        [UnityTest, Category("W69"), Description("W69-09")]
        public IEnumerator W69_09_皿の絵が無くても白い楕円が出て使い回され最後に捨てられる([Values] PlateSetup setup)
        {
            var scope = PlateScope(setup, null, out var plateView);
            Sprite first;
            Texture2D texture;
            try
            {
                plateView.Play(PlateDelivery(), PlatePort, Point);
                first = PlateSprite();
                texture = first.texture;
                Assert.That(first.name, Is.EqualTo(GameSlotIds.DishPlate));
                Assert.That(texture.GetPixel(0, 0).a, Is.EqualTo(0f), "四隅は透明");
                Assert.That(texture.GetPixel(texture.width - 1, texture.height - 1).a, Is.EqualTo(0f), "四隅は透明");
                Assert.That(texture.GetPixel(texture.width / 2, texture.height / 2), Is.EqualTo(Color.white), "中央は不透明の白");

                plateView.Play(PlateDelivery(), PlatePort, Point);
                Assert.That(PlateSprite(), Is.SameAs(first), "次の納品でも同じ絵を使い回す");
            }
            finally
            {
                plateView.Clear();
                scope.Dispose();
            }
            yield return null;
            Assert.That(first == null, Is.True, "Scope を破棄すると絵が消える");
            Assert.That(texture == null, Is.True, "画像も消える");
        }

        [Test, Category("W69"), Description("W69-10")]
        public void W69_10_皿に画像を割り当てるとその画像が出る()
        {
            var scope = PlateScope(PlateSetup.NoImage, "w41_shared.png", out var plateView);
            try
            {
                plateView.Play(PlateDelivery(), PlatePort, Point);
                Assert.That(PlateSprite(), Is.SameAs(Resources.Load<Sprite>("art/w41_shared")));
            }
            finally
            {
                plateView.Clear();
                scope.Dispose();
            }
        }

        [Test, Category("W65"), Description("W65-04")]
        public void 同じTickで完成と納品の両方を順に再生する()
        {
            Publish(new DishCompleted(4, dish, Point));
            Publish(new DeliverySucceeded(4, 200, 1f));
            Assert.That(Active.Single().SlotId, Is.EqualTo(GameSlotIds.DishDone(dish)));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted }));
            presenter.Advance(DeliveryTiming.LandingSeconds);
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted, AudioIds.DeliverySucceeded }));
            presenter.Advance(1f);
            Assert.That(services.Sounds.Count, Is.EqualTo(2));
        }
    }
}
