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
            readonly ReactiveProperty<BoardDisplay> board = new ReactiveProperty<BoardDisplay>(new BoardDisplay(
                new BoardItem(Point, GameSlotIds.Pot), null, default, false, null,
                new[] { new PortDisplay(Point, true) }, Array.Empty<HazardDisplay>()));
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
            StartPresentation();
        }

        void StartPresentation()
        {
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
            source.Heating.Value = true;
            source.State.Value = GameStatus.Paused;
            source.Heating.Value = false;
            var entity = Active.Single();
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                presenter.Tick();
                Assert.That(entity.transform.localScale, Is.EqualTo(Vector3.one));
            }
            source.State.Value = GameStatus.Running;
            Assert.That(services.Sounds.Count, Is.EqualTo(3));
            source.Heating.Value = true;
            presenter.Tick();
            Assert.That(entity.transform.localScale.x, Is.GreaterThan(1f));
            source.State.Value = GameStatus.Finished;
            var id = EffectSeIds.CookingLoop;
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OilHitFire, "+" + id, "-" + id, "+" + id, "-" + id }));
        }

        [Test]
        public void W18_03_停止中に破棄して再構築しても音と購読を持ち越さない()
        {
            float scale = Time.timeScale;
            Publish(new OilHitFire(1, 3, Point));
            source.State.Value = GameStatus.Paused;
            presenter.Dispose();
            Assert.That(Active, Is.Empty);
            Assert.That(Time.timeScale, Is.EqualTo(scale));
            StartPresentation();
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
            Publish(new DishFailed(1, dish, Point, DishFailureReason.Oil));
            Assert.That(Active.Select(e => e.SlotId), Is.EqualTo(new[] { GameSlotIds.Flare, GameSlotIds.DishBurnt(dish) }));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.OilHitFire }));
            view.Advance(1f);
            Assert.That(Active, Is.Empty);
            Publish(new OilHitFire(2, 3, Point));
            presenter.Dispose();
            Assert.That(Active, Is.Empty);
        }

        [TestCase(DishFailureReason.Burn, true)]
        [TestCase(DishFailureReason.Overcook, true)]
        [TestCase(DishFailureReason.ZeroScore, false)]
        [TestCase(DishFailureReason.TimeUp, false)]
        public void 焦げ表示の条件と次の皿の受取(DishFailureReason reason, bool burnt)
        {
            Publish(new DishFailed(1, dish, Point, reason));
            Assert.That(Active.Single().SlotId == GameSlotIds.DishBurnt(dish), Is.EqualTo(burnt));
            source.Requests.OnNext(new EffectRequest(EffectKind.DishPickedUp, 1, null, null, null, dish, 0));
            Assert.That(Active.Any(e => e.SlotId == GameSlotIds.DishBurnt(dish)), Is.False);
        }

        [Test]
        public void 同じTickで完成と納品の両方を順に再生する()
        {
            Publish(new DishCompleted(4, dish, Point));
            Publish(new DeliverySucceeded(4, 200, 1f));
            Assert.That(Active.Length, Is.EqualTo(2));
            Assert.That(services.Sounds, Is.EqualTo(new[] { AudioIds.DishCompleted, AudioIds.DeliverySucceeded }));
        }
    }
}
