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

            public void SetCompletedDish(Vec2 position, string dishId)
            {
                var current = board.Value;
                board.Value = new BoardDisplay(new BoardItem(position, GameSlotIds.Pot),
                    new BoardItem(position, GameSlotIds.DishDone(dishId)), current.Fire, false, null,
                    current.Ports, current.Hazards);
            }

            public Observable<EffectRequest> Effects => Requests;
            public ReadOnlyReactiveProperty<bool> CookingLoop => Heating;
            public ReadOnlyReactiveProperty<GameStatus> Status => State;
            public ReadOnlyReactiveProperty<BoardDisplay> Board => board;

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
            public Sprite Sprite;
            public Sprite GetSprite(string slotId) => Sprite;
            public void PlaySe(string id) => Sounds.Add(id);
            public void StartLoopSe(string id) => Sounds.Add("+" + id);
            public void StopLoopSe(string id) => Sounds.Add("-" + id);
            public void PlayBgm(string id) => Assert.Fail();
            public void StopBgm() => Assert.Fail();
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

            view = new EffectView(board, content.Catalog, services);
            presenter = new EffectPresenter(source, source, source, view, services);
            presenter.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            presenter?.Dispose();
            source?.Dispose();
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
            var shapes = new HitShapeSet(shape, shape, shape, shape, shape);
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
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OilHitFire, "+" + id, "-" + id, "+" + id, "-" + id }));
        }

        LifetimeScope BuildScope(HitShapeSet shapes = null) => LifetimeScope.Create(builder =>
        {
            builder.RegisterInstance<IEffectHandler>(source);
            builder.RegisterInstance<IGameStatusReader>(source);
            builder.RegisterInstance<IBoardHandler>(source);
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

        // 常設の口の強調（BoardPresenter）と同じ絵を重ねるので、左の口では同じように裏返っていないと二重に見える。
        // 歪みの傾きは位置ごとに違うため、絵の横軸が画面の右を向くか左を向くかで確かめる
        [TestCase(EffectKind.OrderArrived, 0f, true)]
        [TestCase(EffectKind.DishPickedUp, 0f, true)]
        [TestCase(EffectKind.OrderArrived, 12f, false)]
        [TestCase(EffectKind.BugBurned, 0f, false)]
        public void 一時的な口の強調だけが左の口で左右反転する(EffectKind kind, float x, bool mirrored)
        {
            foreach (var z in new[] { 5f, 3f, 1f })
            {
                view.Clear();
                view.Play(new EffectRequest(kind, 1, null, null, null, dish), new Vec2(x, z));

                var entity = Active.Single();
                var art = entity.transform.Find($"{EntityView.VisualName}/{EntityView.ArtName}");
                var foot = new StageProjection(content.Catalog.Stage).ToWorld(new Vector2(x, z));
                Assert.That(art.TransformVector(Vector3.right).x, mirrored ? Is.Negative : Is.Positive, $"z={z}");
                if (kind != EffectKind.BugBurned)
                {
                    // 口の強調は傾きもせん断もせず、縦横同じ倍率になる（左右は向きだけが違う）
                    Vector2 right = art.TransformVector(Vector3.right), up = art.TransformVector(Vector3.up);
                    Assert.That(right.y, Is.EqualTo(0f).Within(1e-4f), $"z={z} 横軸は水平");
                    Assert.That(up.x, Is.EqualTo(0f).Within(1e-4f), $"z={z} 縦軸は垂直");
                    Assert.That(Mathf.Abs(right.x), Is.EqualTo(up.y).Within(1e-4f), $"z={z} 縦横の倍率");
                }
                Assert.That(Vector2.Distance(entity.transform.position, foot), Is.LessThan(1e-4f), $"z={z} の足元");
            }
        }

        SpriteRenderer[] Smoke() => board.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.name == "BurnSmoke" && r.enabled).ToArray();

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

        // 料理の絵は鍋と同じ範囲で書き出してある。演出の間に常設の鍋が動いても、もう1つの鍋が見えてはいけない。
        // スロットごとに別の絵を返す代役で、鍋・完成・焦げのどの絵がどこに入ったかを見分ける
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
        public void 到着と受取が同じTickでも口の強調をFieldに置き両方の音を鳴らす()
        {
            Publish(new OrderArrived(1, dish, 0));
            Publish(new DishPickedUp(1, dish, 0));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OrderArrived, AudioIds.DishPickedUp }));
            Assert.That(Active, Has.Length.EqualTo(2));
            foreach (var entity in Active)
            {
                Assert.That(entity.SlotId, Is.EqualTo(GameSlotIds.PortHighlight));
                var art = entity.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == EntityView.ArtName);
                Assert.That(art.sortingLayerName, Is.EqualTo(SortingLayers.Field));
            }
        }

        [Test]
        public void 工程変更は盤面にカードを出さず完了音を一度鳴らす()
        {
            Publish(new StepAdvanced(1, dish, 1));
            Assert.That(Active, Is.Empty);
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.StepAdvanced }));
        }

        [Test]
        public void 完成直後に鍋を動かしても元の位置に料理が残らない()
        {
            presenter.Dispose();
            var shape = HitShape.Circle(0.3f);
            using var scope = BuildScope(new HitShapeSet(shape, shape, shape, shape, shape));
            // 本番と同じく、完成した Tick の盤面を事象より先に届ける。
            source.SetCompletedDish(Point, dish);
            var pot = Active.Single(e => e.name == "pot");
            var start = pot.transform.position;
            Publish(new DishCompleted(4, dish, Point));
            source.SetCompletedDish(new Vec2(5, 2), dish);

            Assert.That(pot.transform.position, Is.Not.EqualTo(start));
            var dishes = board.GetComponentsInChildren<SpriteRenderer>()
                .Where(r => r.enabled && r.name == EntityView.ContentName).ToArray();
            Assert.That(dishes, Has.Length.EqualTo(1));
            Assert.That(dishes[0].transform.IsChildOf(pot.transform), Is.True);
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted }));
        }

        [Test]
        public void 同じTickで完成と納品の両方を順に再生する()
        {
            Publish(new DishCompleted(4, dish, Point));
            Publish(new DeliverySucceeded(4, 200, 1f));

            // 納品は得点と温度計・客の反応で示し、盤面には完成した料理だけを出す。
            var completed = Active.Single();
            Assert.That(completed.SlotId, Is.EqualTo(GameSlotIds.DishDone(dish)));
            // 納品後の盤面の鍋 (5, 3) ではなく、完成事象の地点 (3, 2) に料理が残る。
            var expected = new StageProjection(content.Catalog.Stage).ToWorld(new Vector2(Point.X, Point.Z));
            Assert.That((Vector2)completed.transform.position, Is.EqualTo(expected));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted, AudioIds.DeliverySucceeded }));
        }
    }
}
