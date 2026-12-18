using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
    // W50：食材が届く前に左のベルトで運び、納品した料理を右のベルトで奥へ運ぶ（仕様書 12.2）。
    // 届く時刻（▼と盤面の食材）は変えず、運ぶ見た目だけを出す。
    public sealed class BeltPresenterTests
    {
        static readonly Vec2 PickupPort = new Vec2(0, 5);
        static readonly Vec2 DeliveryPort = new Vec2(12, 3);
        static readonly Vec2 PotAt = new Vec2(6, 3);

        sealed class Source : IHudHandler, IBoardHandler, IGameStatusReader, IDisposable
        {
            public readonly ReactiveProperty<HudDisplay> HudValue = new ReactiveProperty<HudDisplay>(Hud(null, false));
            public readonly ReactiveProperty<GameStatus> State = new ReactiveProperty<GameStatus>(GameStatus.Running);
            readonly ReactiveProperty<BoardDisplay> board = new ReactiveProperty<BoardDisplay>(new BoardDisplay(
                new BoardItem(PotAt, GameSlotIds.Pot), null, new BoardItem(new Vec2(4, 3), GameSlotIds.Fire(1)), false, null,
                new[] { new PortDisplay(PickupPort, false), new PortDisplay(DeliveryPort, false) },
                Array.Empty<HazardDisplay>()));

            public ReadOnlyReactiveProperty<HudDisplay> Hud => HudValue;
            public ReadOnlyReactiveProperty<bool> MenuOpen { get; } = new ReactiveProperty<bool>(false);
            public ReadOnlyReactiveProperty<bool> SettingsOpen { get; } = new ReactiveProperty<bool>(false);
            public ReadOnlyReactiveProperty<GameStatus> Status => State;
            public ReadOnlyReactiveProperty<BoardDisplay> Board => board;
            public void Resume() { }
            public void OpenSettings() { }
            public void ExitToTitle() { }

            public void Dispose()
            {
                HudValue.Dispose();
                State.Dispose();
                board.Dispose();
            }
        }

        // dish が null なら注文なし（客の反応中）。pickup は左の受け取り口（0 番）
        static HudDisplay Hud(string dish, bool arrived) => new HudDisplay(0, 0, 0, 0, 100, false, 0, 0, PotFace.Normal,
            0, 0, false, 1, 0.5f,
            dish == null ? null : new MenuCardDisplay(dish, dish, Array.Empty<StepRowDisplay>(), 0, null, DishCookState.Cooking),
            arrived, 0, 1, null, null);

        Source source;
        StubSprites sprites;
        BoardView board;
        EntityView leftBelt;
        EntityView rightBelt;
        GameContent content;
        string dish;
        StageProjection projection;

        [SetUp]
        public void SetUp()
        {
            content = new GameContent(ContentData.Read(file =>
                Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes), "normal");
            dish = content.GetRules().Dishes.Keys.First();
            projection = new StageProjection(content.Catalog.Stage);
            source = new Source();
            sprites = new StubSprites();
            board = new GameObject("Board").AddComponent<BoardView>();
            leftBelt = Belt("BeltLeft", GameSlotIds.LeftBelt, new Vector3(0.025f, 4.2f, 0f));
            rightBelt = Belt("BeltRight", GameSlotIds.RightBelt, new Vector3(29.105f, 4.2f, 0f));
        }

        [TearDown]
        public void TearDown()
        {
            if (board != null) Object.Destroy(board.gameObject);
            source?.Dispose();
            sprites?.Dispose();
        }

        // 本番の Game シーンと同じく、ベルトは盤面の固定の絵として置く
        EntityView Belt(string name, string slotId, Vector3 position)
        {
            var view = new GameObject(name).AddComponent<EntityView>();
            view.transform.SetParent(board.transform, false);
            view.transform.position = position;
            view.SlotId = slotId;
            var fixedViews = typeof(BoardView).GetField("fixedViews", BindingFlags.NonPublic | BindingFlags.Instance);
            ((System.Collections.Generic.List<EntityView>)fixedViews.GetValue(board)).Add(view);
            return view;
        }

        BeltPresenter Presenter(out BeltView view)
        {
            view = new BeltView(board, content.Catalog, sprites);
            var presenter = new BeltPresenter(source, source, source, view);
            presenter.Initialize();
            return presenter;
        }

        EntityView[] Carried() => board.GetComponentsInChildren<EntityView>()
            .Where(entity => entity.name == "Belt.Ingredients").ToArray();

        Vector2 Foot(Vec2 port) => projection.ToWorld(new Vector2(port.X, port.Z));

        [UnityTest]
        public IEnumerator W50_食材が届く前は受け取り口まで運び_届いたら消して盤面の食材に任せる()
        {
            using var presenter = Presenter(out var view);
            Assert.That(Carried(), Is.Empty, "注文がないときは運ばない");

            source.HudValue.Value = Hud(dish, false);
            var carried = Carried().Single();
            Assert.That(carried.SlotId, Is.EqualTo(GameSlotIds.DishIngredients(dish)));
            var port = Foot(PickupPort);
            float before = Vector2.Distance(carried.transform.position, port);
            Assert.That(carried.transform.position.x, Is.LessThan(leftBelt.transform.position.x - 4f), "画面の左の外から出てくる");

            yield return null;
            presenter.Tick();
            yield return null;
            presenter.Tick();
            Assert.That(Vector2.Distance(carried.transform.position, port), Is.LessThan(before), "受け取り口へ近づく");

            // 同じ状態の再通知では運び直さない
            var position = carried.transform.position;
            source.HudValue.ForceNotify();
            Assert.That(Carried().Single(), Is.SameAs(carried));
            Assert.That(carried.transform.position, Is.EqualTo(position));

            // 食材が届いた（指定口の強調）。受け取り口の ▼ と食材は盤面が出すので、ここは消える
            source.HudValue.Value = Hud(dish, true);
            Assert.That(Carried(), Is.Empty);
            Assert.That(view.IsCarrying, Is.False);
        }

        [UnityTest]
        public IEnumerator W50_食材は届くまで口の上まで進まず_最後は口の足元に近づく()
        {
            using var presenter = Presenter(out var view);
            source.HudValue.Value = Hud(dish, false);
            var carried = Carried().Single();
            view.Advance(5f); // 届くのが遅くても、口の手前で待つ
            var port = Foot(PickupPort);
            float distance = Vector2.Distance(carried.transform.position, port);
            Assert.That(distance, Is.GreaterThan(0f));
            Assert.That(distance, Is.LessThan(0.6f), "口のすぐ手前まで来ている");
            yield return null;
        }

        [UnityTest]
        public IEnumerator W50_注文が終わって客の反応に入ったら運ぶのを打ち切る()
        {
            using var presenter = Presenter(out _);
            source.HudValue.Value = Hud(dish, false);
            Assert.That(Carried(), Has.Length.EqualTo(1));

            source.HudValue.Value = Hud(null, false);
            Assert.That(Carried(), Is.Empty);

            // 次の注文では、また最初から運ぶ
            source.HudValue.Value = Hud(dish, false);
            Assert.That(Carried(), Has.Length.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator W50_一時停止の間は運ぶ動きが止まり_再開すると続きから動く()
        {
            using var presenter = Presenter(out _);
            source.HudValue.Value = Hud(dish, false);
            var carried = Carried().Single();
            yield return null;
            presenter.Tick();
            yield return null;
            presenter.Tick();
            Assert.That(carried.transform.position, Is.Not.EqualTo(Foot(PickupPort)));

            source.State.Value = GameStatus.Paused;
            presenter.Tick();
            var paused = carried.transform.position;
            for (var i = 0; i < 3; i++)
            {
                yield return null;
                presenter.Tick();
                Assert.That(carried.transform.position, Is.EqualTo(paused), "一時停止中は動かない");
            }

            source.State.Value = GameStatus.Running;
            yield return null;
            presenter.Tick();
            Assert.That(carried.transform.position, Is.Not.EqualTo(paused), "再開すると動く");
            Assert.That(Vector2.Distance(carried.transform.position, Foot(PickupPort)),
                Is.LessThan(Vector2.Distance(paused, Foot(PickupPort))), "続きから口へ向かう");
        }

        [Test]
        public void W50_左のベルトが盤面になければ何も出さない()
        {
            Object.DestroyImmediate(leftBelt.gameObject);
            using var presenter = Presenter(out var view);
            source.HudValue.Value = Hud(dish, false);
            Assert.That(Carried(), Is.Empty);
            Assert.That(view.IsCarrying, Is.False);
        }

        [Test]
        public void W50_画面を出るときに運んでいる絵を消す()
        {
            var presenter = Presenter(out _);
            source.HudValue.Value = Hud(dish, false);
            Assert.That(Carried(), Has.Length.EqualTo(1));
            presenter.Dispose();
            Assert.That(Carried(), Is.Empty);
        }

        EffectRequest Delivery() => new EffectRequest(EffectKind.DeliverySucceeded, 2, null, null,
            AudioIds.DeliverySucceeded, dish, 1);

        EntityView DeliveredDish() => board.GetComponentsInChildren<EntityView>()
            .Single(entity => entity.name == "Effect.DeliverySucceeded");

        [Test]
        public void W50_納品した料理は箱に入った後_右のベルトで奥へ運ばれ_運び終えたら消える()
        {
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), DeliveryPort, PotAt);
            var entity = DeliveredDish();
            var port = Foot(DeliveryPort);

            view.Advance(0.37f, PotAt);
            Assert.That(entity != null, Is.True, "箱に入った後も料理は残る");
            float first = Vector2.Distance(entity.transform.position, port);
            Assert.That(entity.transform.localScale.x, Is.GreaterThan(0f), "箱から出てくる");

            view.Advance(0.8f, PotAt);
            var middle = entity.transform.position;
            Assert.That(middle.y, Is.GreaterThan(port.y), "奥（上）へ運ばれる");
            Assert.That(Vector2.Distance(middle, port), Is.GreaterThan(first));

            view.Advance(0.5f, PotAt);
            Assert.That(entity.transform.position.y, Is.GreaterThan(middle.y), "上の帯まで上り続ける");

            view.Advance(BeltMotion.DishSeconds, PotAt);
            Assert.That(entity == null || !entity.gameObject.activeSelf, Is.True, "運び終えたら消える");
        }

        [Test]
        public void W50_右のベルトがなければ納品の演出は箱に入るところで終わる()
        {
            Object.DestroyImmediate(rightBelt.gameObject);
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), DeliveryPort, PotAt);
            var entity = DeliveredDish();

            view.Advance(0.37f, PotAt);
            Assert.That(entity == null || !entity.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void W50_運んでいる料理は次の受け取りと失敗と画面の退出で打ち切る()
        {
            var view = new EffectView(board, content.Catalog, sprites);
            foreach (var next in new[]
            {
                new EffectRequest(EffectKind.DishPickedUp, 3, null, null, AudioIds.DishPickedUp, dish, 0),
                new EffectRequest(EffectKind.DishFailed, 3, null, PotAt, null, dish,
                    failureReason: DishFailureReason.TimeUp)
            })
            {
                view.Play(Delivery(), DeliveryPort, PotAt);
                view.Advance(0.5f, PotAt);
                Assert.That(Delivered(), Is.Not.Empty, "運んでいる");

                view.Play(next, next.Kind == EffectKind.DishPickedUp ? PickupPort : PotAt, PotAt);
                Assert.That(Delivered(), Is.Empty, next.Kind + " で打ち切る");
                view.Clear();
            }

            view.Play(Delivery(), DeliveryPort, PotAt);
            view.Advance(0.5f, PotAt);
            view.Clear();
            Assert.That(Delivered(), Is.Empty, "画面の退出で消える");
        }

        EntityView[] Delivered() => board.GetComponentsInChildren<EntityView>()
            .Where(entity => entity.name == "Effect.DeliverySucceeded" && entity.gameObject.activeSelf).ToArray();
    }
}
