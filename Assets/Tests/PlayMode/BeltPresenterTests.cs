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
    // W50：食材が届く前に左のベルトで運び、納品した料理を右のベルトで右の外へ運ぶ（仕様書 12.2、W80 で口ごとのまっすぐなベルトにした）。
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
        static HudDisplay Hud(string dish, bool arrived, bool beforeOpening = false) => new HudDisplay(
            0, 0, 0, 0, 100, false, 0, 0, PotFace.Normal, 0, 0, false, 1, 0.5f,
            dish == null ? null : new MenuCardDisplay(dish, dish, Array.Empty<StepRowDisplay>(), 0, null, DishCookState.Cooking),
            arrived, 0, 1, null, null, beforeOpening: beforeOpening);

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

        [UnityTest, Category("W56"), Description("W56-25")]
        public IEnumerator W56_営業の最初の注文は_最初の公開状態から受け取りまでベルトで運ばない()
        {
            // 購読した時点で、Tick が進む前の最初の公開状態（開店前、まだ届いていない）がある
            source.HudValue.Value = Hud(dish, false, beforeOpening: true);
            using var presenter = Presenter(out var view);
            void AssertNotCarried(string message)
            {
                presenter.Tick();
                Assert.That(Carried(), Is.Empty, message);
                Assert.That(view.IsCarrying, Is.False, message);
            }
            Assert.That(Carried(), Is.Empty, "購読した直後");
            Assert.That(view.IsCarrying, Is.False, "購読した直後");
            yield return null;
            AssertNotCarried("Tick が進む前");

            source.HudValue.Value = Hud(dish, true, beforeOpening: true);
            yield return null;
            AssertNotCarried("開店前");

            source.State.Value = GameStatus.Paused;
            source.HudValue.ForceNotify();
            yield return null;
            AssertNotCarried("開店前の一時停止");
            source.State.Value = GameStatus.Running;
            source.HudValue.ForceNotify();
            yield return null;
            AssertNotCarried("開店前の再開");

            source.HudValue.Value = Hud(dish, true);
            yield return null;
            AssertNotCarried("GO! の後");
        }

        [Test, Category("W56"), Description("W56-26")]
        public void W56_2つ目の注文は最初と同じ料理と口でも今までどおりベルトで運ぶ()
        {
            source.HudValue.Value = Hud(dish, false, beforeOpening: true);
            using var presenter = Presenter(out _);
            foreach (var display in new[]
            {
                Hud(dish, true, beforeOpening: true), Hud(dish, true), Hud(null, false)
            })
            {
                source.HudValue.Value = display;
                Assert.That(Carried(), Is.Empty, "最初の注文は運ばない");
            }

            source.HudValue.Value = Hud(dish, false);
            Assert.That(Carried(), Has.Length.EqualTo(1), "2つ目の注文は運ぶ");
            source.HudValue.Value = Hud(dish, true);
            Assert.That(Carried(), Is.Empty);
        }

        // 画面の左端（16:9 の画面の本番の配置。BeltMotionTests の W80-07 と同じ値）
        const float ScreenLeft = -4.635f;

        // 食材は、どの口でも、画面の左の外から、その口と同じ高さをまっすぐ進んで口の手前に着く（W80）
        [TestCase(5f, TestName = "W80_09_食材は3つの口のどれでも_その口のベルトの高さを通って口の手前に着く(奥)")]
        [TestCase(3f, TestName = "W80_09_食材は3つの口のどれでも_その口のベルトの高さを通って口の手前に着く(中央)")]
        [TestCase(1f, TestName = "W80_09_食材は3つの口のどれでも_その口のベルトの高さを通って口の手前に着く(手前)")]
        public void W80_09_食材は3つの口のどれでも_その口のベルトの高さを通って口の手前に着く(float z)
        {
            var view = new BeltView(board, content.Catalog, sprites);
            var pickup = new Vec2(0, z);
            var port = Foot(pickup);
            // 口のベルトは、箱の口の中心の高さへ持ち上げて置く（W86）。道すじも同じだけ持ち上げる
            var lift = BeltMotion.Fit(content.Catalog, projection, new Vector2(pickup.X, pickup.Z)).Lift;
            Assert.That(lift, Is.GreaterThan(0.5f), "ベルトは足元よりかなり上に置く");

            view.Begin(dish, pickup);
            var carried = Carried().Single();
            Assert.That(carried.transform.position.x, Is.LessThan(ScreenLeft), "画面の左の外から出てくる");
            Assert.That(carried.transform.position.y, Is.EqualTo(port.y + lift).Within(1e-3f), "はじめからその口のベルトの高さ");

            var previous = carried.transform.position.x;
            for (var i = 0; i < 4; i++) // 口の手前で止まる（0.5 秒）まで
            {
                view.Advance(0.1f);
                var position = carried.transform.position;
                Assert.That(position.y, Is.EqualTo(port.y + lift).Within(1e-3f), "その口のベルトと同じ高さを進む");
                Assert.That(position.x, Is.GreaterThan(previous), "右へ進み続ける");
                previous = position.x;
            }

            view.Advance(5f); // 届くのが遅くても、口の手前で待つ
            var distance = Vector2.Distance(carried.transform.position, port + Vector2.up * lift);
            Assert.That(distance, Is.GreaterThan(0f));
            Assert.That(distance, Is.LessThan(0.6f), "口のすぐ手前まで来ている");
        }

        [UnityTest]
        public IEnumerator W50_食材は届くまで口の上まで進まず_最後は口の足元に近づく()
        {
            using var presenter = Presenter(out var view);
            source.HudValue.Value = Hud(dish, false);
            var carried = Carried().Single();
            view.Advance(5f); // 届くのが遅くても、口の手前で待つ
            // 口のベルトは箱の口の中心の高さにあるので、着く先は足元から持ち上げた点（W86）
            var port = Foot(PickupPort) + Vector2.up * BeltMotion.Fit(content.Catalog, projection, new Vector2(PickupPort.X, PickupPort.Z)).Lift;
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

        EntityView[] Ghosts() => board.GetComponentsInChildren<EntityView>()
            .Where(entity => entity.name == "Belt.Ghost").ToArray();

        static float Alpha(EntityView entity) => entity.GetComponentInChildren<SpriteRenderer>().color.a;

        [Test]
        public void W50_食材は速い間だけ後ろに薄い残像がつき_遅くなると消える()
        {
            using var presenter = Presenter(out var view);
            source.HudValue.Value = Hud(dish, false);
            var carried = Carried().Single();

            view.Advance(0.02f); // はじめは速い
            var ghosts = Ghosts();
            Assert.That(ghosts, Has.Length.EqualTo(BeltMotion.GhostCount), "残像が出る");
            Assert.That(Alpha(ghosts[0]), Is.GreaterThan(0.3f).And.LessThanOrEqualTo(0.35f), "手前の残像は35%ほど");
            Assert.That(Alpha(ghosts[ghosts.Length - 1]), Is.LessThan(Alpha(ghosts[0])), "奥ほど薄い");
            Assert.That(ghosts[0].transform.position.x, Is.LessThan(carried.transform.position.x), "進む向きの後ろにある");

            view.Advance(0.23f); // 半分の時間で、遅くなっている
            var slowAlpha = Alpha(Ghosts().First(ghost => ghost.gameObject.activeSelf));
            Assert.That(slowAlpha, Is.LessThan(0.2f), "遅くなるほど薄い（速さに比例）");

            view.Advance(5f); // 口の手前で止まる
            Assert.That(Ghosts(), Is.Empty, "止まる前に残像は消えている");
        }

        [Test]
        public void W50_食材の打ち切りで残像も消える()
        {
            var presenter = Presenter(out var view);
            source.HudValue.Value = Hud(dish, false);
            view.Advance(0.02f);
            Assert.That(Ghosts(), Is.Not.Empty);

            source.HudValue.Value = Hud(null, false); // 客の反応に入って打ち切り
            Assert.That(Ghosts(), Is.Empty);
            source.HudValue.Value = Hud(dish, false);
            view.Advance(0.02f);
            Assert.That(Ghosts(), Is.Not.Empty);
            presenter.Dispose(); // 画面の退出
            Assert.That(Ghosts(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator W50_一時停止の間は残像も止まり_再開すると続きから動く()
        {
            using var presenter = Presenter(out _);
            source.HudValue.Value = Hud(dish, false);
            yield return null;
            presenter.Tick();
            var ghost = Ghosts().First(entity => entity.gameObject.activeSelf);
            var before = ghost.transform.position;

            source.State.Value = GameStatus.Paused;
            for (var i = 0; i < 3; i++)
            {
                yield return null;
                presenter.Tick();
            }
            Assert.That(ghost.gameObject.activeSelf, Is.True);
            Assert.That(ghost.transform.position, Is.EqualTo(before), "一時停止中は残像も動かない");

            source.State.Value = GameStatus.Running;
            // 残像は、本体が残像の間隔より先へ進むまで道すじの始点に留まる。短いフレームでは1フレームで動かないので、
            // 動くまで待つ。上限はフレーム数でなくゲーム内の経過時間で付け、フレームの長さに左右されないようにする
            const float limit = 0.1f;
            for (var waited = 0f;
                waited < limit && ghost != null && ghost.gameObject.activeSelf && ghost.transform.position == before;
                waited += Time.deltaTime)
            {
                yield return null;
                presenter.Tick();
            }
            Assert.That(ghost != null && ghost.gameObject.activeSelf, Is.True, "動くのを待つ間に残像が消えていない");
            Assert.That(ghost.transform.position, Is.Not.EqualTo(before), "再開すると続きから動く");
        }

        EffectRequest Delivery(int portIndex = 1) => new EffectRequest(EffectKind.DeliverySucceeded, 2, null, null,
            AudioIds.DeliverySucceeded, dish, portIndex);

        EntityView DeliveredDish() => board.GetComponentsInChildren<EntityView>()
            .Single(entity => entity.name == "Effect.DeliverySucceeded");

        // 納品した料理は、箱に入った後、その口のベルトの上を水平に右の外へ運ばれる（W80）
        [TestCase(5f, TestName = "W80_10_納品した料理は箱に入った後_その口のベルトで右の外へ運ばれ_運び終えたら消える(奥)")]
        [TestCase(3f, TestName = "W80_10_納品した料理は箱に入った後_その口のベルトで右の外へ運ばれ_運び終えたら消える(中央)")]
        [TestCase(1f, TestName = "W80_10_納品した料理は箱に入った後_その口のベルトで右の外へ運ばれ_運び終えたら消える(手前)")]
        public void W80_10_納品した料理は箱に入った後_その口のベルトで右の外へ運ばれ_運び終えたら消える(float z)
        {
            var deliveryPort = new Vec2(12, z);
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), deliveryPort, PotAt);
            var entity = DeliveredDish();
            var port = Foot(deliveryPort);
            // 口のベルトは箱の口の中心の高さへ持ち上げて置く（W86）。料理もその高さを進む
            var lift = BeltMotion.Fit(content.Catalog, projection, new Vector2(deliveryPort.X, deliveryPort.Z)).Lift;
            Assert.That(lift, Is.GreaterThan(0.5f), "ベルトは足元よりかなり上に置く");

            view.Advance(0.37f, PotAt);
            Assert.That(entity != null, Is.True, "箱に入った後も料理は残る");
            Assert.That(entity.transform.localScale.x, Is.GreaterThan(0f), "箱から出てくる");

            var previous = entity.transform.position.x;
            foreach (var seconds in new[] { 0.8f, 0.5f })
            {
                view.Advance(seconds, PotAt);
                var position = entity.transform.position;
                Assert.That(position.x, Is.GreaterThan(previous), "右へ運ばれ続ける");
                Assert.That(position.y, Is.EqualTo(port.y + lift).Within(1e-3f), "その口のベルトと同じ高さを進む");
                previous = position.x;
            }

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

        [Test]
        public void W50_料理は終わりに向かって速くなるほど残像がつき_打ち切りで消える()
        {
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), DeliveryPort, PotAt);
            view.Advance(0.37f + 0.1f, PotAt); // 運び始めはゆっくり
            Assert.That(Ghosts().Where(ghost => ghost.gameObject.activeSelf), Is.Empty, "ゆっくりの間は残像が出ない");

            view.Advance(1.2f, PotAt); // 速くなっている
            var ghosts = Ghosts().Where(ghost => ghost.gameObject.activeSelf).ToArray();
            Assert.That(ghosts, Has.Length.EqualTo(BeltMotion.GhostCount), "速いと残像が出る");
            var food = Delivered().Single();
            Assert.That(ghosts[0].transform.position, Is.Not.EqualTo(food.transform.position), "本体の後ろにずれている");
            var alpha = ghosts[0].transform.Find("__visual/__art/__content").GetComponent<SpriteRenderer>().color.a;
            Assert.That(alpha, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.35f), "料理の残像は薄い");

            view.Play(new EffectRequest(EffectKind.DishFailed, 3, null, PotAt, null, dish,
                failureReason: DishFailureReason.TimeUp), PotAt, PotAt);
            Assert.That(Ghosts(), Is.Empty, "打ち切りで残像も消える");

            view.Clear();
            view.Play(Delivery(), DeliveryPort, PotAt);
            view.Advance(0.37f + 1.4f, PotAt);
            Assert.That(Ghosts(), Is.Not.Empty);
            view.Clear();
            Assert.That(Ghosts(), Is.Empty, "画面の退出で消える");
        }

        // W69: 納品した料理は皿に載せて運ぶ。皿は料理と同じ親（EntityView）の子なので、後始末も一緒になる。
        SpriteRenderer[] Plates() => board.GetComponentsInChildren<SpriteRenderer>()
            .Where(r => r.name == EntityView.PlateName && r.enabled).ToArray();

        [Test, Category("W69"), Description("W69-06b")]
        public void W69_06b_左のベルトの食材と残像には皿を出さない()
        {
            using var presenter = Presenter(out var view);
            source.HudValue.Value = Hud(dish, false);
            view.Advance(0.02f);
            Assert.That(Ghosts().Where(ghost => ghost.gameObject.activeSelf), Is.Not.Empty, "残像が出ている");
            Assert.That(Carried(), Has.Length.EqualTo(1));
            Assert.That(Plates(), Is.Empty);
        }

        [Test, Category("W69"), Description("W69-07")]
        public void W69_07_運んでいる皿は次の受け取りと失敗と退出と運び終わりで残らない()
        {
            var view = new EffectView(board, content.Catalog, sprites);
            var next = new[]
            {
                ("受け取り", new EffectRequest(EffectKind.DishPickedUp, 3, null, null, AudioIds.DishPickedUp, dish, 0)),
                ("失敗", new EffectRequest(EffectKind.DishFailed, 3, null, PotAt, null, dish,
                    failureReason: DishFailureReason.TimeUp)),
                ("退出", (EffectRequest)null)
            };
            foreach (float seconds in new[] { 0.15f, 1.67f })
            foreach (var (label, request) in next)
            {
                view.Play(Delivery(), DeliveryPort, PotAt);
                view.Advance(seconds, PotAt);
                string where = $"{seconds} 秒の{label}";
                Assert.That(Plates(), Is.Not.Empty, where + "の前には皿がある");
                if (seconds > 1f) Assert.That(Plates().Length, Is.GreaterThan(1), where + "の前には残像の皿もある");

                if (request == null) view.Clear();
                else view.Play(request, request.Kind == EffectKind.DishPickedUp ? PickupPort : PotAt, PotAt);
                Assert.That(Plates(), Is.Empty, where);
                view.Clear();
            }

            view.Play(Delivery(), DeliveryPort, PotAt);
            view.Advance(0.37f + 1.4f, PotAt);
            Assert.That(Plates(), Is.Not.Empty, "運び終わる前");
            view.Advance(BeltMotion.DishSeconds, PotAt);
            Assert.That(Plates(), Is.Empty, "運び終わり");
        }

        [Test, Category("W69"), Description("W69-08")]
        public void W69_08_ベルトの皿と残像は料理と同じ濃さと順番で運ばれる()
        {
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), DeliveryPort, PotAt);
            view.Advance(0.37f + 1.3f, PotAt);

            var food = Delivered().Single();
            var plate = food.transform.Find("__visual/__plate").GetComponent<SpriteRenderer>();
            var dishArt = food.transform.Find("__visual/__art/__content").GetComponent<SpriteRenderer>();
            Assert.That(plate.sprite.name, Is.EqualTo(GameSlotIds.DishPlate));
            Assert.That(plate.sortingOrder, Is.LessThan(dishArt.sortingOrder), "皿は料理より後ろ");
            Assert.That(plate.color.a, Is.EqualTo(1f));
            Assert.That(dishArt.color.a, Is.EqualTo(1f));

            var ghosts = Ghosts().Where(ghost => ghost.gameObject.activeSelf).ToArray();
            Assert.That(ghosts, Has.Length.EqualTo(BeltMotion.GhostCount), "残像が出ている");
            foreach (var ghost in ghosts)
            {
                var ghostPlate = ghost.transform.Find("__visual/__plate");
                Assert.That(ghostPlate, Is.Not.Null, "残像にも皿がある");
                var ghostPlateRenderer = ghostPlate.GetComponent<SpriteRenderer>();
                var ghostDish = ghost.transform.Find("__visual/__art/__content").GetComponent<SpriteRenderer>();
                Assert.That(ghostPlateRenderer.enabled, Is.True);
                Assert.That(ghostDish.color.a, Is.GreaterThan(0f).And.LessThan(1f), "残像は薄い");
                Assert.That(ghostPlateRenderer.color.a, Is.EqualTo(ghostDish.color.a), "皿も料理と同じ濃さ");
                Assert.That(ghostPlateRenderer.sortingOrder, Is.LessThan(plate.sortingOrder), "残像の皿は本体の皿より後ろ");
                Assert.That(ghostDish.sortingOrder, Is.LessThan(plate.sortingOrder), "残像の料理は本体の皿より後ろ");
            }
        }

        // W95: 納品した料理は箱に入るとき、箱の絵の形で切り抜かれて箱の裏に隠れ、箱の外へ出た部分はベルトの上に見える。
        // 重なり順（Layer と order）は変えず、箱の絵の子の SpriteMask と、料理・皿・残像の maskInteraction で決める。
        // 盤面の箱（port.N）は BoardPresenter が作るので、ここでは同じ登録をした代わりの箱を置く
        EntityView Box(int index, Vec2 port)
        {
            var box = board.CreateEntity("port." + index);
            box.SlotId = GameSlotIds.Port;
            box.Show(new EntityVisual(sprites.GetSprite(GameSlotIds.Port), 1f, new Vector2(0.5f, 0f), 0f, SortingLayers.Field));
            box.SetSortingOrder(1);
            box.transform.position = Foot(port);
            var entities = typeof(BoardView).GetField("Entities", BindingFlags.NonPublic | BindingFlags.Instance);
            ((System.Collections.Generic.Dictionary<string, EntityView>)entities.GetValue(board))["port." + index] = box;
            return box;
        }

        SpriteMask[] Masks() => board.GetComponentsInChildren<SpriteMask>()
            .Where(mask => mask.gameObject.activeInHierarchy).ToArray();

        // 料理・皿・本体（透明な鍋）の絵。影は含めない
        static SpriteRenderer[] Parts(EntityView entity) => entity.GetComponentsInChildren<SpriteRenderer>(true)
            .Where(renderer => renderer.name != EntityView.ShadowName).ToArray();

        static void AssertMasked(EntityView entity, SpriteMaskInteraction expected, string message)
        {
            var parts = Parts(entity);
            Assert.That(parts.Select(part => part.name), Does.Contain(EntityView.ContentName).And.Contain(EntityView.PlateName), message);
            foreach (var part in parts) Assert.That(part.maskInteraction, Is.EqualTo(expected), message + " " + part.name);
        }

        [TestCase(5f, TestName = "W95_01_箱に入る前の飛行は切り抜かず皿と料理が今のまま手前に見える(奥)")]
        [TestCase(3f, TestName = "W95_01_箱に入る前の飛行は切り抜かず皿と料理が今のまま手前に見える(中央)")]
        [TestCase(1f, TestName = "W95_01_箱に入る前の飛行は切り抜かず皿と料理が今のまま手前に見える(手前)")]
        public void W95_01_箱に入る前の飛行は切り抜かず皿と料理が今のまま手前に見える(float z)
        {
            var port = new Vec2(12, z);
            var box = Box(1, port);
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), port, PotAt);
            view.Advance(0.1f, PotAt);

            var food = DeliveredDish();
            Assert.That(Masks(), Is.Empty, "箱に掛かるまでは切り抜かない");
            AssertMasked(food, SpriteMaskInteraction.None, "前半");
            var boxLayer = SortingLayer.GetLayerValueFromName(SortingLayers.Field);
            foreach (var part in Parts(food))
                Assert.That(SortingLayer.GetLayerValueFromName(part.sortingLayerName), Is.GreaterThan(boxLayer), "箱より手前の Layer");
            Assert.That(Parts(box).Single(part => part.name == EntityView.ArtName).sortingOrder, Is.EqualTo(1), "箱の順番は変えない");
        }

        [TestCase(5f, TestName = "W95_02_箱に入る所から皿と料理は箱の絵の形で切り抜かれ箱の裏に隠れる(奥)")]
        [TestCase(3f, TestName = "W95_02_箱に入る所から皿と料理は箱の絵の形で切り抜かれ箱の裏に隠れる(中央)")]
        [TestCase(1f, TestName = "W95_02_箱に入る所から皿と料理は箱の絵の形で切り抜かれ箱の裏に隠れる(手前)")]
        public void W95_02_箱に入る所から皿と料理は箱の絵の形で切り抜かれ箱の裏に隠れる(float z)
        {
            var port = new Vec2(12, z);
            var box = Box(1, port);
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), port, PotAt);
            view.Advance(0.22f, PotAt);

            var mask = Masks().Single();
            var boxArt = Parts(box).Single(part => part.name == EntityView.ArtName);
            Assert.That(mask.sprite, Is.SameAs(boxArt.sprite), "箱の絵と同じ形");
            Assert.That(mask.transform.parent, Is.SameAs(boxArt.transform), "箱の絵の子なので、箱の弾みと一緒に動く");
            Assert.That(mask.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(mask.transform.localScale, Is.EqualTo(Vector3.one));
            AssertMasked(DeliveredDish(), SpriteMaskInteraction.VisibleOutsideMask, "箱に入る所");
            foreach (var part in Parts(DeliveredDish()))
                Assert.That(part.sortingLayerName, Is.EqualTo(SortingLayers.Effect), "重なり順そのものは変えない");
            Assert.That(boxArt.maskInteraction, Is.EqualTo(SpriteMaskInteraction.None), "箱の絵は切り抜かない");
        }

        [TestCase(5f, TestName = "W95_03_運ぶ間も料理と皿と残像は箱の絵の形で切り抜かれ_箱の外はベルトの上に見える(奥)")]
        [TestCase(3f, TestName = "W95_03_運ぶ間も料理と皿と残像は箱の絵の形で切り抜かれ_箱の外はベルトの上に見える(中央)")]
        [TestCase(1f, TestName = "W95_03_運ぶ間も料理と皿と残像は箱の絵の形で切り抜かれ_箱の外はベルトの上に見える(手前)")]
        public void W95_03_運ぶ間も料理と皿と残像は箱の絵の形で切り抜かれ_箱の外はベルトの上に見える(float z)
        {
            var port = new Vec2(12, z);
            Box(1, port);
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), port, PotAt);
            // 飛行の途中を挟まずに運搬へ入っても、同じ形にそろう
            view.Advance(0.37f, PotAt);
            Assert.That(Masks(), Has.Length.EqualTo(1));
            AssertMasked(DeliveredDish(), SpriteMaskInteraction.VisibleOutsideMask, "運び始め");

            view.Advance(1.3f, PotAt);
            Assert.That(Masks(), Has.Length.EqualTo(1), "運ぶ間は切り抜きを保つ");
            var food = DeliveredDish();
            AssertMasked(food, SpriteMaskInteraction.VisibleOutsideMask, "運ぶ間");
            var ghosts = Ghosts().Where(ghost => ghost.gameObject.activeSelf).ToArray();
            Assert.That(ghosts, Has.Length.EqualTo(BeltMotion.GhostCount), "残像が出ている");
            foreach (var ghost in ghosts) AssertMasked(ghost, SpriteMaskInteraction.VisibleOutsideMask, "残像");

            // 箱もベルトも Field。料理は Effect なので、箱の外へ出た部分はベルトの上に見える
            var field = SortingLayer.GetLayerValueFromName(SortingLayers.Field);
            foreach (var part in Parts(food).Concat(ghosts.SelectMany(ghost => Parts(ghost))))
                Assert.That(SortingLayer.GetLayerValueFromName(part.sortingLayerName), Is.GreaterThan(field));
            var plate = food.transform.Find("__visual/__plate").GetComponent<SpriteRenderer>();
            var dishArt = food.transform.Find("__visual/__art/__content").GetComponent<SpriteRenderer>();
            Assert.That(plate.sortingOrder, Is.LessThan(dishArt.sortingOrder), "皿は料理より後ろ");
        }

        [Test, Description("W95-04")]
        public void W95_04_受け取りの料理は切り抜かず今のまま()
        {
            Box(0, PickupPort);
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(new EffectRequest(EffectKind.DishPickedUp, 3, null, null, AudioIds.DishPickedUp, dish, 0), PickupPort, PotAt);
            foreach (var seconds in new[] { 0.1f, 0.1f })
            {
                view.Advance(seconds, PotAt);
                Assert.That(Masks(), Is.Empty);
            }
            var food = board.GetComponentsInChildren<EntityView>().Single(entity => entity.name == "Effect.DishPickedUp");
            foreach (var part in Parts(food)) Assert.That(part.maskInteraction, Is.EqualTo(SpriteMaskInteraction.None));
        }

        [Test, Description("W95-05")]
        public void W95_05_切り抜きは次の受け取りと失敗と退出と運び終わりで残らない()
        {
            Box(0, PickupPort);
            var box = Box(1, DeliveryPort);
            var view = new EffectView(board, content.Catalog, sprites);
            var next = new[]
            {
                ("受け取り", new EffectRequest(EffectKind.DishPickedUp, 3, null, null, AudioIds.DishPickedUp, dish, 0)),
                ("失敗", new EffectRequest(EffectKind.DishFailed, 3, null, PotAt, null, dish,
                    failureReason: DishFailureReason.TimeUp)),
                ("退出", (EffectRequest)null)
            };
            foreach (float seconds in new[] { 0.22f, 0.37f + 0.5f })
            foreach (var (label, request) in next)
            {
                view.Play(Delivery(), DeliveryPort, PotAt);
                view.Advance(seconds, PotAt);
                string where = $"{seconds} 秒の{label}";
                Assert.That(Masks(), Has.Length.EqualTo(1), where + "の前には切り抜きがある");

                if (request == null) view.Clear();
                else view.Play(request, request.Kind == EffectKind.DishPickedUp ? PickupPort : PotAt, PotAt);
                Assert.That(Masks(), Is.Empty, where);
                view.Clear();
            }

            view.Play(Delivery(), DeliveryPort, PotAt);
            view.Advance(0.37f + 1.4f, PotAt);
            Assert.That(Masks(), Has.Length.EqualTo(1), "運び終わる前");
            view.Advance(BeltMotion.DishSeconds, PotAt);
            Assert.That(Masks(), Is.Empty, "運び終わり");
            Assert.That(box.GetComponentsInChildren<SpriteMask>(true).Where(mask => mask.gameObject.activeSelf), Is.Empty);
        }

        [Test, Description("W95-06")]
        public void W95_06_盤面に箱がなければ切り抜かず今までどおり手前に出す()
        {
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(), DeliveryPort, PotAt);
            foreach (var seconds in new[] { 0.22f, 0.15f, 0.5f })
            {
                view.Advance(seconds, PotAt);
                Assert.That(Masks(), Is.Empty);
                foreach (var food in Delivered()) AssertMasked(food, SpriteMaskInteraction.None, "箱なし");
            }
            Assert.That(Delivered(), Is.Not.Empty, "運んでいる");
        }

        [Test, Description("W95-07")]
        public void W95_07_左のベルトの食材と残像は切り抜かない()
        {
            Box(0, PickupPort);
            using var presenter = Presenter(out var view);
            source.HudValue.Value = Hud(dish, false);
            view.Advance(0.02f);
            Assert.That(Masks(), Is.Empty);
            var carried = Carried().Single();
            foreach (var part in Parts(carried)) Assert.That(part.maskInteraction, Is.EqualTo(SpriteMaskInteraction.None));
            foreach (var ghost in Ghosts())
                foreach (var part in Parts(ghost)) Assert.That(part.maskInteraction, Is.EqualTo(SpriteMaskInteraction.None));
        }

        // 口が複数あるとき、切り抜きは納品した口の箱の絵にだけ付く（箱の番号を決め打ちしても、ずらしても落ちる）
        [TestCase(3, TestName = "W95_08_口が複数あるとき指定した口の箱の絵だけで切り抜く(口3)")]
        [TestCase(4, TestName = "W95_08_口が複数あるとき指定した口の箱の絵だけで切り抜く(口4)")]
        [TestCase(5, TestName = "W95_08_口が複数あるとき指定した口の箱の絵だけで切り抜く(口5)")]
        public void W95_08_口が複数あるとき指定した口の箱の絵だけで切り抜く(int portIndex)
        {
            var ports = new[] { new Vec2(0, 1), new Vec2(0, 3), new Vec2(0, 5), new Vec2(12, 1), new Vec2(12, 3), new Vec2(12, 5) };
            var boxes = ports.Select((p, i) => Box(i, p)).ToArray();
            var view = new EffectView(board, content.Catalog, sprites);
            view.Play(Delivery(portIndex), ports[portIndex], PotAt);
            view.Advance(0.22f, PotAt);

            var mask = Masks().Single();
            var art = Parts(boxes[portIndex]).Single(part => part.name == EntityView.ArtName);
            Assert.That(mask.transform.parent, Is.SameAs(art.transform), "口" + portIndex + " の箱の絵の子");
            Assert.That(mask.sprite, Is.SameAs(art.sprite));
            for (int i = 0; i < boxes.Length; ++i)
            {
                if (i == portIndex) continue;
                Assert.That(boxes[i].GetComponentsInChildren<SpriteMask>(true), Is.Empty, "口" + i + " の箱には切り抜きを付けない");
            }
            AssertMasked(DeliveredDish(), SpriteMaskInteraction.VisibleOutsideMask, "口" + portIndex);
        }

        EntityView[] Delivered() => board.GetComponentsInChildren<EntityView>()
            .Where(entity => entity.name == "Effect.DeliverySucceeded" && entity.gameObject.activeSelf).ToArray();
    }
}
