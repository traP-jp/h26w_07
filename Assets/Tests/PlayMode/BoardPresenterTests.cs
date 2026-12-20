using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W14：盤面の表示一覧を EntityView に反映する（Type III・盤面 View）。
    // Handler のスタブから ID 付きの表示一覧を本物の Presenter に渡す（presentation.md の単体確認）。
    public sealed class BoardPresenterTests
    {
        const float ChillFlameScale = 0.6f;
        const float ShadowOpacity = 0.4f;
        const float ShadowFadeElevation = 2f;
        const float Tolerance = 1e-4f;
        const float IngredientsScale = 1.5f;

        // 倍率と pivot を既定から変えたスロット（食材）。ほかのテストでは使わない
        static readonly string IngredientsSlot = GameSlotIds.DishIngredients("fried_rice");

        // ▼のスロットの倍率と高さ。倍率は本番と同じ値で、かけ忘れや高さの足し忘れを見分けられるよう 1 と 0 を避ける
        const float MarkerScale = 0.8f;
        const float MarkerElevation = 0.2f;

        static readonly Vec2 PotAt = new Vec2(4, 2);
        static readonly Vec2 FireAt = new Vec2(6, 3);
        static readonly Vector2F DefaultPivot = new Vector2F(0.5f, 0f);

        // 左右対称でない接地点。反転の軸が画像の中心か接地点かを区別できる
        static readonly Vector2F PortPivot = new Vector2F(0.3f, 0.1f);

        // 左の口用の▼の絵は初めから左向きに描いてあるので、接地点も左右が逆になる
        static readonly Vector2F MirroredPortPivot = new Vector2F(0.7f, 0.1f);

        // 口ごとのベルト（W80）。倍率と接地点は本番に近い値で、重なり順は他と区別できる値にする。左右で接地点を変える
        const float BeltScale = 0.82f;
        const int BeltOrder = 7;
        static readonly Vector2F LeftBeltPivot = new Vector2F(0.9639f, 0.6086f);
        static readonly Vector2F RightBeltPivot = new Vector2F(0.0361f, 0.6086f);

        // 奥・中央・手前の左3口と右3口
        static readonly Vec2[] SixPorts =
        {
            new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1), new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1)
        };

        ReactiveProperty<BoardDisplay> _board;
        StubHandler _handler;
        StubStatus _game;
        StubSprites _sprites;
        BoardView _view;
        BoardPresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _board = new ReactiveProperty<BoardDisplay>(Display());
            _handler = new StubHandler(_board);
            _game = new StubStatus();
            _sprites = new StubSprites();
            _view = new GameObject("BoardView").AddComponent<BoardView>();
            _presenter = new BoardPresenter(_handler, _game, _view, Catalog(), _sprites, Shapes());
            _presenter.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _presenter.Dispose();
            Object.Destroy(_view.gameObject);
            _sprites.Dispose();
            _game.Dispose();
            _board.Dispose();
        }

        [UnityTest, Description("W14-02")]
        public IEnumerator W14_02_妨害のViewはIDの集合の差分で作り直し_同じIDのViewは同じものを使う()
        {
            _board.Value = Display(hazards: new[] { Bug(1, 2, 2), Bug(2, 4, 4) });
            var first = View("hazard.1");
            var second = View("hazard.2");

            _board.Value = Display(hazards: new[] { Bug(2, 5, 4), Bug(3, 9, 1) });
            yield return null;

            Assert.That(HazardKeys(), Is.EquivalentTo(new[] { "hazard.2", "hazard.3" }));
            Assert.That(first == null, Is.True, "1 の View は管理対象から外れて破棄される");
            Assert.That(View("hazard.2"), Is.SameAs(second), "2 の View は同じもの");
            Assert.That(Children("hazard.3"), Is.EqualTo(1));

            _board.Value = Display(hazards: new[] { Bug(2, 5, 4), Bug(3, 9, 1) });
            yield return null;
            Assert.That(View("hazard.2"), Is.SameAs(second));
            Assert.That(Children("hazard.3"), Is.EqualTo(1));

            _presenter.Rebuild();
            yield return null;
            Assert.That(second == null, Is.True, "作り直すと古い View は破棄される");
            Assert.That(View("hazard.2"), Is.Not.SameAs(second), "作り直した後は新しい View");
            Assert.That(HazardKeys(), Is.EquivalentTo(new[] { "hazard.2", "hazard.3" }));
            Assert.That(Children("hazard."), Is.EqualTo(2), "作り直した後も2体");
        }

        [UnityTest, Description("W14-05")]
        public IEnumerator W14_05_加熱しすぎと焦げ間近では料理の位置に煙が出て_戻すと消え_再通知で増えない()
        {
            // 鍋と異なる座標で、煙が料理の位置を使うことを区別する。
            var dishAt = new Vec2(PotAt.X + 1f, PotAt.Z);
            var dishFoot = Projection().ToWorld(new Vector2(dishAt.X, dishAt.Z));

            // 加熱しすぎ（W13 が完成の絵に煙を重ねた一覧）
            _board.Value = Display(dish: new BoardItem(dishAt, "dish.fried_rice.done", GameSlotIds.Smoke));
            yield return null;
            Assert.That(Children("pot.overlay"), Is.EqualTo(1));
            Assert.That(View("pot.overlay").SlotId, Is.EqualTo("effect.smoke"));
            Assert.That(Vector2.Distance(View("pot.overlay").transform.position, dishFoot), Is.LessThan(Tolerance));

            // 通常に戻す
            _board.Value = Display(dish: Dish("dish.fried_rice.cooking", smoking: false));
            yield return null;
            Assert.That(Children("pot.overlay"), Is.EqualTo(0));

            // 焦げ間近（調理中の絵に煙）。同じ状態を何度通知しても煙は1つ
            for (var i = 0; i < 3; i++)
            {
                _board.Value = Display(dish: Dish("dish.fried_rice.cooking", smoking: true));
                yield return null;
            }
            Assert.That(Children("pot.overlay"), Is.EqualTo(1));

            // 次の皿
            _board.Value = Display(dish: Dish("dish.mapo_tofu.cooking", smoking: false));
            yield return null;
            Assert.That(Children("pot.overlay"), Is.EqualTo(0));

            // 煙が出たまま提出して鍋が空になる。中身と煙が両方消える
            _board.Value = Display(dish: Dish("dish.mapo_tofu.cooking", smoking: true));
            yield return null;
            Assert.That(ContentRenderer(View("pot")).enabled, Is.True);
            Assert.That(Children("pot.overlay"), Is.EqualTo(1));
            _board.Value = Display(dish: null);
            yield return null;
            Assert.That(ContentRenderer(View("pot")).enabled, Is.False, "空の鍋に中身を描かない");
            Assert.That(ContentRenderer(View("pot")).sprite, Is.Null);
            Assert.That(Children("pot.overlay"), Is.EqualTo(0), "空の鍋に煙を残さない");
        }

        [UnityTest, Description("W14-06")]
        public IEnumerator W14_06_鍋と料理と炎のスロットIDで画像を受け取って表示し_作り直しても共有の画像を破棄しない()
        {
            _board.Value = Display(dish: Dish("dish.fried_rice.cooking", smoking: false));

            Assert.That(_sprites.Requested, Is.SupersetOf(new[] { "kitchen.pot", "dish.fried_rice.cooking", "kitchen.fire.1" }));
            Assert.That(Art(View("pot")).sprite, Is.SameAs(_sprites.Get("kitchen.pot")));
            Assert.That(ContentRenderer(View("pot")).sprite, Is.SameAs(_sprites.Get("dish.fried_rice.cooking")));
            Assert.That(Art(View("fire")).sprite, Is.SameAs(_sprites.Get("kitchen.fire.1")));

            var oldPot = View("pot");
            _presenter.Rebuild();
            yield return null;

            Assert.That(oldPot == null, Is.True, "作り直すと古い鍋の View は破棄される");
            Assert.That(_sprites.All.All(sprite => sprite != null), Is.True, "共有の画像は破棄しない");
            Assert.That(Art(View("pot")).sprite, Is.SameAs(_sprites.Get("kitchen.pot")));
        }

        [Test]
        public void 弱体中の炎は縮小して色と絵を重ね_解除すると元に戻る()
        {
            _board.Value = Display();
            var normalScale = Art(View("fire")).transform.localScale.x;
            var normalColor = Art(View("fire")).color;
            Assert.That(_presenter.Keys, Has.No.Member("fire.overlay"));

            _board.Value = Display(chilled: true);

            Assert.That(Art(View("fire")).transform.localScale.x, Is.EqualTo(normalScale * ChillFlameScale).Within(Tolerance));
            Assert.That(Art(View("fire")).color, Is.EqualTo(new Color(0f, 0.5f, 1f, 1f)).Using(ColorComparer));
            Assert.That(View("fire.overlay").SlotId, Is.EqualTo("effect.chill"));

            _board.Value = Display();
            Assert.That(Art(View("fire")).transform.localScale.x, Is.EqualTo(normalScale).Within(Tolerance));
            Assert.That(Art(View("fire")).color, Is.EqualTo(normalColor).Using(ColorComparer));
            Assert.That(_presenter.Keys, Has.No.Member("fire.overlay"));
        }

        [Test]
        public void 予告は不透明度を下げて描き_落下物は高さの分だけ上に描く()
        {
            var warning = new BoardItem(new Vec2(3, 3), GameSlotIds.WarningBand, opacity: 0.5f);
            var falling = new BoardItem(new Vec2(3, 3), GameSlotIds.Ice, elevation: 1.5f);

            _board.Value = Display(hazards: new[] { new HazardDisplay(9, HazardKinds.Ice, warning, falling) });

            Assert.That(Art(View("hazard.9")).color.a, Is.EqualTo(0.5f).Within(Tolerance));
            var foot = View("hazard.9.falling").transform.position;
            Assert.That(Art(View("hazard.9.falling")).transform.position.y, Is.GreaterThan(foot.y + 1f), "高さ 1.5 の分だけ上");
            Assert.That(SortingOrder("hazard.9.falling"), Is.GreaterThan(SortingOrder("hazard.9")), "高い方が手前");
        }

        [UnityTest, Description("W14-02")]
        public IEnumerator W54_氷と油の予告を同時に出すとそれぞれの絵になる()
        {
            var ice = new HazardDisplay(1, HazardKinds.Ice, new BoardItem(new Vec2(4, 3), GameSlotIds.WarningBand, opacity: 0.5f));
            var oil = new HazardDisplay(2, HazardKinds.Oil, new BoardItem(new Vec2(5, 4), GameSlotIds.Warning, opacity: 0.5f));
            _board.Value = Display(hazards: new[] { ice, oil });
            yield return null;

            Assert.That(HazardKeys(), Is.EquivalentTo(new[] { "hazard.1", "hazard.2" }));
            var band = View("hazard.1");
            Assert.That(band.SlotId, Is.EqualTo("hazard.warning.band"));
            Assert.That(Art(band).sprite, Is.SameAs(_sprites.Get("hazard.warning.band")));
            Assert.That(View("hazard.2").SlotId, Is.EqualTo("hazard.warning"));
            Assert.That(Art(View("hazard.2")).sprite, Is.SameAs(_sprites.Get("hazard.warning")));

            _board.Value = Display(hazards: new[] { ice });
            yield return null;
            Assert.That(HazardKeys(), Is.EquivalentTo(new[] { "hazard.1" }));
            Assert.That(View("hazard.1"), Is.SameAs(band), "氷の予告は同じ View のまま残る");
            Assert.That(Art(band).sprite, Is.SameAs(_sprites.Get("hazard.warning.band")));
        }

        [Test, Description("W14-06")]
        public void W54_落下中の氷と油の影は種類ごとの判定の輪郭で描く()
        {
            _presenter.Dispose();
            _presenter = new BoardPresenter(_handler, _game, _view, Catalog(fallShadow: true), _sprites,
                Shapes(ice: HitShape.Ellipse(new Vec2(3, 1)), oil: HitShape.Ellipse(new Vec2(1, 1))));
            _presenter.Initialize();
            _board.Value = Display(hazards: new[]
            {
                new HazardDisplay(1, HazardKinds.Ice, new BoardItem(new Vec2(4, 3), GameSlotIds.WarningBand),
                    new BoardItem(new Vec2(4, 3), GameSlotIds.Ice)),
                new HazardDisplay(2, HazardKinds.Oil, new BoardItem(new Vec2(8, 3), GameSlotIds.Warning),
                    new BoardItem(new Vec2(8, 3), GameSlotIds.Oil)),
            });

            var projection = Projection();
            foreach (var (key, x, halfWidth) in new[] { ("hazard.1.falling", 4f, 1.5f), ("hazard.2.falling", 8f, 0.5f) })
            {
                var shadow = Shadow(View(key));
                Assert.That(shadow.enabled, Is.True, key);
                var expected = projection.ToWorld(new Vector2(x + halfWidth, 3f)).x
                    - projection.ToWorld(new Vector2(x - halfWidth, 3f)).x;
                Assert.That(shadow.bounds.size.x, Is.EqualTo(expected).Within(0.02f), key);
            }
        }

        [UnityTest, Description("W14-02")]
        public IEnumerator W52_虫は予告から出現まで同じViewで_出現すると不透明に戻る()
        {
            _board.Value = Display(hazards: new[]
            {
                new HazardDisplay(5, HazardKinds.Bug, new BoardItem(new Vec2(3, 3), GameSlotIds.Bug, opacity: 0.5f)),
            });
            yield return null;
            var view = View("hazard.5");
            Assert.That(Art(view).color.a, Is.EqualTo(0.5f).Within(Tolerance));

            _board.Value = Display(hazards: new[] { Bug(5, 3, 3) });
            yield return null;
            Assert.That(View("hazard.5"), Is.SameAs(view));
            Assert.That(Art(view).color.a, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(HazardKeys(), Is.EquivalentTo(new[] { "hazard.5" }));
        }

        [Test]
        public void 影は影を落とすスロットにだけ_判定の輪郭を囲む大きさで描き_高いほど薄くする()
        {
            _board.Value = Display(hazards: new[] { Bug(1, 6, 1) });

            var potShadow = Shadow(View("pot"));
            Assert.That(potShadow.enabled, Is.True);
            Assert.That(potShadow.sortingLayerName, Is.EqualTo(SortingLayers.Field));
            Assert.That(potShadow.color.a, Is.EqualTo(ShadowOpacity * (1f - 0.5f / ShadowFadeElevation)).Within(Tolerance),
                "鍋の高さ 0.5 の分だけ薄い");
            Assert.That(Shadow(View("hazard.1")).color.a, Is.EqualTo(ShadowOpacity).Within(Tolerance));
            Assert.That(Shadow(View("fire")).enabled, Is.False, "炎は影を落とさない");

            // 鍋の判定は幅 2・奥行き 1 の楕円。手前の辺の近く（奥行き 2）では、投影した幅は 2 ユニット分になる
            var projection = Projection();
            var expectedWidth = projection.ToWorld(new Vector2(PotAt.X + 1f, PotAt.Z)).x
                - projection.ToWorld(new Vector2(PotAt.X - 1f, PotAt.Z)).x;
            Assert.That(potShadow.bounds.size.x, Is.EqualTo(expectedWidth).Within(0.02f));
        }

        [Test]
        public void 判定の輪郭を持つスロットでも_影を落とさないスロットには影を描かない()
        {
            // 落下する氷は shadow=false だが、判定の輪郭（_shapes.Ice）は null ではない。
            // 影を落とすかはスロットの shadow で決まり、輪郭の有無だけでは決まらない
            var warning = new BoardItem(new Vec2(3, 3), GameSlotIds.WarningBand);
            var falling = new BoardItem(new Vec2(3, 3), GameSlotIds.Ice, elevation: 1.5f);

            _board.Value = Display(hazards: new[] { new HazardDisplay(9, HazardKinds.Ice, warning, falling) });

            Assert.That(Shadow(View("pot")).enabled, Is.True, "影を落とすスロット（鍋）には影を描く");
            Assert.That(Shadow(View("hazard.9.falling")).enabled, Is.False, "影を落とさないスロット（氷）には、判定の輪郭があっても影を描かない");
        }

        [UnityTest]
        public IEnumerator 判定の輪郭が地平線を越えるか地平線の近くまではみ出す位置では影を消し_戻ると再び描く()
        {
            // 奥ほど狭い台形の盤面（調理台の絵は 14×9 ユニットに収まる）。奥行き 3 の箱の手前の辺は、
            // 足元 z=0.5 でちょうど地平線（射影の分母が 0）に、z=0.45・0.4 では地平線の向こうに出る。
            // z=0.6 では地平線の手前だが、影は約 23×102 ユニットになり調理台の絵より大きい
            UseTrapezoidStage(HitShape.Box(new Vec2(2, 3)));
            yield return null;

            var bug = View("hazard.1");
            Assert.That(Shadow(bug).enabled, Is.True, "通常の位置では影を描く");
            AssertFinite(Shadow(bug).transform);

            foreach (var z in new[] { 0.6f, 0.5f, 0.45f, 0.4f })
            {
                _board.Value = Display(hazards: new[] { Bug(1, 6, z) });
                yield return null;
                Assert.That(View("hazard.1"), Is.SameAs(bug));
                Assert.That(Shadow(bug).enabled, Is.False, $"足元 z={z}: 投影できない輪郭では影を出さない");
                AssertFinite(bug.transform);
                AssertFinite(Shadow(bug).transform);

                _board.Value = Display(hazards: new[] { Bug(1, 6, 3) });
                yield return null;
                Assert.That(Shadow(bug).enabled, Is.True, $"足元 z={z} から通常の位置に戻ると再び描く");
                AssertFinite(Shadow(bug).transform);
            }
        }

        [UnityTest]
        public IEnumerator 判定の輪郭が地平線を大きく越えて裏返った影が小さく収まる位置でも影を消し_戻ると再び描く()
        {
            // 同じ台形の盤面で奥行き 6 の箱を足元 z=0 に置くと、手前の辺は地平線を大きく越え（射影の分母が最小 -2）、
            // 裏返った影は約 1.2×7.9 ユニットと調理台の絵（14×9）より小さく、非有限の検査でも大きさの上限でも消えない。
            // 輪郭の点が地平線の手前に無いことを調べる判定（CanProject）だけが、この影を消す。
            // 通常の位置は (6, 4)。影は約 1.2×3.9 ユニットで、上限（14×9）から十分に離れている
            // （(6, 3) では輪郭が奥行きいっぱいに広がり、影の高さがちょうど上限の 9 になる）
            UseTrapezoidStage(HitShape.Box(new Vec2(2, 6)));
            _board.Value = Display(hazards: new[] { Bug(1, 6, 4) });
            yield return null;

            var bug = View("hazard.1");
            Assert.That(Shadow(bug).enabled, Is.True, "通常の位置では影を描く");

            _board.Value = Display(hazards: new[] { Bug(1, 6, 0) });
            yield return null;
            Assert.That(View("hazard.1"), Is.SameAs(bug));
            Assert.That(Shadow(bug).enabled, Is.False, "地平線の向こうで裏返った輪郭では影を出さない");
            AssertFinite(bug.transform);
            AssertFinite(Shadow(bug).transform);

            _board.Value = Display(hazards: new[] { Bug(1, 6, 4) });
            yield return null;
            Assert.That(Shadow(bug).enabled, Is.True, "通常の位置に戻ると再び描く");
            AssertFinite(Shadow(bug).transform);
        }

        [UnityTest]
        public IEnumerator Disposeした後は表示一覧が届いても_Viewを作らず管理もしない_2回呼んでも例外にならない()
        {
            _board.Value = Display(hazards: new[] { Bug(1, 2, 2) });
            Assert.That(HazardKeys(), Is.EquivalentTo(new[] { "hazard.1" }));

            _presenter.Dispose();
            _board.Value = Display(hazards: new[] { Bug(1, 2, 2), Bug(2, 4, 4) });
            yield return null;

            Assert.That(_view.transform.childCount, Is.EqualTo(0), "購読を解除しているので、子の View を作らない");
            Assert.That(_presenter.Keys, Is.Empty, "管理する View も無い");
            Assert.That(() => _presenter.Dispose(), Throws.Nothing);
        }

        [UnityTest]
        public IEnumerator Initializeを2回呼んでからDisposeしても前の購読は残らず_表示一覧が届いてもViewを作らない()
        {
            _presenter.Initialize();
            _presenter.Dispose();
            _board.Value = Display(hazards: new[] { Bug(1, 2, 2), Bug(2, 4, 4) });
            yield return null;

            Assert.That(_view.transform.childCount, Is.EqualTo(0), "前の購読も解除しているので、子の View を作らない");
            Assert.That(_presenter.Keys, Is.Empty, "管理する View も無い");
        }

        [UnityTest]
        public IEnumerator Disposeした後にRebuildを呼んでも_Viewを作らず管理もしない()
        {
            _board.Value = Display(hazards: new[] { Bug(1, 2, 2) });
            Assert.That(HazardKeys(), Is.EquivalentTo(new[] { "hazard.1" }));

            _presenter.Dispose();
            yield return null;
            _presenter.Rebuild();
            yield return null;

            Assert.That(_view.transform.childCount, Is.EqualTo(0), "Dispose で最新の一覧も手放すので、作り直す View が無い");
            Assert.That(_presenter.Keys, Is.Empty, "管理する View も無い");
        }

        [Test]
        public void 指定口にも光る線を生成しない()
        {
            var ports = new[]
            {
                new PortDisplay(new Vec2(0, 5), false), new PortDisplay(new Vec2(0, 1), true),
                new PortDisplay(new Vec2(12, 5), true), new PortDisplay(new Vec2(12, 1), false),
            };
            _board.Value = Display(ports: ports);

            Assert.That(_presenter.Keys.Where(k => k.StartsWith("port.", StringComparison.Ordinal) && k.EndsWith(".highlight", StringComparison.Ordinal)),
                Is.Empty);
            Assert.That(_sprites.Requested, Does.Not.Contain(GameSlotIds.PortHighlight));
            Assert.That(View("port.0").SlotId, Is.EqualTo("field.port"));
        }

        [Test, Description("W48")]
        public void 指定口の矢印は指定口にだけ出て_左の口と右の口で別の絵を使う()
        {
            var ports = new[]
            {
                new PortDisplay(new Vec2(0, 5), false), new PortDisplay(new Vec2(0, 1), true),
                new PortDisplay(new Vec2(12, 5), true), new PortDisplay(new Vec2(12, 1), false),
            };
            _board.Value = Display(ports: ports);

            Assert.That(Markers(), Is.EquivalentTo(new[] { "port.1.marker", "port.2.marker" }));
            Assert.That(View("port.1.marker").SlotId, Is.EqualTo("field.port_marker_left"), "左の受け取り口");
            Assert.That(View("port.2.marker").SlotId, Is.EqualTo("field.port_marker"), "右の納品口");
            Assert.That(Art(View("port.1.marker")).sprite, Is.SameAs(_sprites.Get("field.port_marker_left")));
            Assert.That(Art(View("port.2.marker")).sprite, Is.SameAs(_sprites.Get("field.port_marker")));
            Assert.That(Art(View("port.2.marker")).sortingOrder, Is.GreaterThan(Art(View("port.2")).sortingOrder),
                "▼は箱の手前");

            // 指定が移れば、元の口の▼は消え、新しい口に出る
            _board.Value = Display(ports: new[]
            {
                new PortDisplay(new Vec2(0, 5), true), new PortDisplay(new Vec2(0, 1), false),
                new PortDisplay(new Vec2(12, 5), false), new PortDisplay(new Vec2(12, 1), false),
            });
            Assert.That(Markers(), Is.EquivalentTo(new[] { "port.0.marker" }));

            _board.Value = Display(ports: ports.Select(port => new PortDisplay(port.Position, false)));
            Assert.That(Markers(), Is.Empty, "指定が無ければ▼は出ない");
        }

        // KURABE.md 5章のパンチ（28.8px 上・1.28倍 → 0.126秒で 9.6px 下・横0.92縦1.04 → 0.324秒で元）。
        // 軸（▼の枠の下の中央）は、拡大しても動かず、上下にだけ動く。箱は動かない
        [TestCase(false)]
        [TestCase(true)]
        [Description("W48")]
        public void 矢印は始まり_0_126秒_0_324秒で軸を動かさずに拡大し_上下に動く(bool left)
        {
            var at = left ? new Vec2(0, 3) : new Vec2(12, 3);
            _board.Value = Display(ports: new[] { new PortDisplay(at, true) });

            AssertMarker(at, left, 28.8f, 1.28f, 1.28f, "始まり");
            AssertArt("port.0", at, PortPivot, mirrored: left, upright: true);

            _presenter.Advance(0.126f);
            AssertMarker(at, left, -9.6f, 0.92f, 1.04f, "0.126 秒");
            AssertArt("port.0", at, PortPivot, mirrored: left, upright: true);

            _presenter.Advance(0.198f);
            AssertMarker(at, left, 0f, 1f, 1f, "0.324 秒");
            AssertArt("port.0", at, PortPivot, mirrored: left, upright: true);
        }

        // 営業中は鍋などが動くたびに一覧が届く。そのたびに動きが始まりへ戻ると、▼が跳ねた姿勢で固まって見える
        [Test, Description("W48")]
        public void 矢印の動きは_同じ口を指定したまま盤面の一覧が届いても始まりに戻らない()
        {
            var at = new Vec2(12, 3);
            var ports = new[] { new PortDisplay(at, true) };
            _board.Value = Display(ports: ports);
            _presenter.Advance(0.126f);

            for (var i = 1; i <= 3; i++)
            {
                _board.Value = Display(ports: ports, fire: new Vec2(FireAt.X + i, FireAt.Z));
                AssertMarker(at, false, -9.6f, 0.92f, 1.04f, $"{i} 回目の一覧の後");
            }
        }

        [Test]
        public void 完成時に静止中の納品先はすぐ跳ねて再通知で繰り返さない()
        {
            var at = new Vec2(12, 3);
            var ready = new[] { new PortDisplay(at, true, completedDish: true) };
            _board.Value = Display(ports: new[] { new PortDisplay(at, true) });
            _presenter.Advance(0.5f);
            AssertMarker(at, false, 0f, 1f, 1f, "調理中");
            _board.Value = Display(ports: ready);
            AssertMarker(at, false, 28.8f, 1.28f, 1.28f, "完成");
            _presenter.Advance(0.5f);
            _board.Value = Display(ports: ready);
            AssertMarker(at, false, 0f, 1f, 1f, "完成後");
        }

        [Test]
        public void 納品先が跳ねている途中で完成しても姿勢が飛ばない()
        {
            var at = new Vec2(12, 3);
            _board.Value = Display(ports: new[] { new PortDisplay(at, true) });
            _presenter.Advance(0.126f);
            _board.Value = Display(ports: new[] { new PortDisplay(at, true, completedDish: true) });
            AssertMarker(at, false, -9.6f, 0.92f, 1.04f, "途中で完成");
        }

        // 仕様書9章: 完成した瞬間に、納品口の▼を一度だけ跳ねさせる。納品せずに待っても、周期でくり返さない。
        // 完成したときの▼が、止まっている・跳ね始め・沈んだ後のどこにあっても、完成後の沈み込みは1回にする
        [TestCase(0.5f, TestName = "完成後の納品先は一度だけ跳ねる_静止中に完成")]
        [TestCase(0.06f, TestName = "完成後の納品先は一度だけ跳ねる_跳ね始めに完成")]
        [TestCase(0.2f, TestName = "完成後の納品先は一度だけ跳ねる_沈んだ後に完成")]
        public void 完成後の納品先は一度だけ跳ねる(float before)
        {
            const float step = 0.01f;
            var at = new Vec2(12, 3);
            var ready = new[] { new PortDisplay(at, true, completedDish: true) };
            _board.Value = Display(ports: new[] { new PortDisplay(at, true) });
            _presenter.Advance(before);
            _board.Value = Display(ports: ready);

            // 元の位置より下にいる間を1回の沈み込みと数える
            var rest = RestAxisY(at);
            var dips = 0;
            var below = AxisY() < rest - 0.01f;
            for (var elapsed = 0f; elapsed < PortMarkerMotion.Period; elapsed += step)
            {
                _presenter.Advance(step);
                _board.Value = Display(ports: ready); // 営業中は同じ状態が何度も届く
                var now = AxisY() < rest - 0.01f;
                if (now && !below) dips++;
                below = now;
            }
            Assert.That(dips, Is.EqualTo(1), "完成後の沈み込み");

            for (var elapsed = 0f; elapsed < 2.5f * PortMarkerMotion.Period; elapsed += step)
            {
                _presenter.Advance(step);
                _board.Value = Display(ports: ready);
                AssertMarker(at, false, 0f, 1f, 1f, $"1周期を過ぎてさらに {elapsed} 秒");
            }

            // 次の皿の▼は、また周期で跳ねる
            _board.Value = Display(ports: new[] { new PortDisplay(at, true) });
            var moved = false;
            for (var elapsed = 0f; elapsed < PortMarkerMotion.Period; elapsed += step)
            {
                _presenter.Advance(step);
                moved |= Mathf.Abs(AxisY() - rest) > 0.01f;
            }
            Assert.That(moved, Is.True, "完成前の▼は周期で動く");
        }

        static readonly Vector2 RightMarkerAxis = new Vector2(218f / 350f - 0.5f, 0.5f - 156f / 384f);

        float AxisY() => Art(View("port.0.marker")).transform.TransformPoint(RightMarkerAxis).y;

        // 止まっている▼の、拡大の軸の高さ（右の口）
        float RestAxisY(Vec2 at)
        {
            var logical = new Vector2(at.X, at.Z);
            var depth = Projection().Distortion(GameSlotIds.PortMarker, logical).M11;
            return Projection().ToWorld(logical).y
                + depth * (MarkerScale * (RightMarkerAxis.y + 0.5f - PortPivot.Y) + MarkerElevation);
        }

        // 製品の一時停止は Core の状態（Paused）で表され、timeScale は 1 のまま
        [UnityTest, Description("W48")]
        public IEnumerator 矢印の動きは一時停止中は進まず_再開すると続きから進む()
        {
            var at = new Vec2(12, 3);
            _board.Value = Display(ports: new[] { new PortDisplay(at, true) });
            var timeScale = Time.timeScale;
            try
            {
                Time.timeScale = 1f;
                _presenter.Advance(0.126f); // 最も沈んだ姿勢で止める
                _game.Value = GameStatus.Paused;
                for (var waited = 0f; waited < 0.3f; waited += Time.deltaTime)
                {
                    yield return null;
                    _presenter.Tick();
                    AssertMarker(at, false, -9.6f, 0.92f, 1.04f, "一時停止中");
                }

                _game.Value = GameStatus.Running;
                for (var elapsed = 0.126f; elapsed < 0.324f;)
                {
                    yield return null;
                    _presenter.Tick();
                    elapsed += Time.deltaTime;
                    var pose = PortMarkerMotion.Evaluate(elapsed);
                    AssertMarker(at, false, pose.LiftPx, pose.ScaleX, pose.ScaleY, $"再開して {elapsed} 秒");
                }

                // 拡大縮小される時間で数えるので、営業中でも timeScale 0 の間は進まない
                _presenter.Rebuild(); // 始まりの姿勢に戻す
                Time.timeScale = 0f;
                for (var i = 0; i < 5; i++)
                {
                    yield return null;
                    _presenter.Tick();
                }
                AssertMarker(at, false, 28.8f, 1.28f, 1.28f, "timeScale 0");
            }
            finally
            {
                Time.timeScale = timeScale;
            }
        }

        // port.0 の▼（100×100 px、1ユニット四方の絵）が、元の位置から lift px 上で、軸を中心に横 scaleX・縦 scaleY 倍になっていること
        void AssertMarker(Vec2 at, bool left, float lift, float scaleX, float scaleY, string label)
        {
            // 左の絵は軸が (132, 156)、右の絵は (218, 156)（350×384 px の絵の左上から）
            var axis = new Vector2((left ? 132f : 218f) / 350f, 1f - 156f / 384f);
            var pivot = left ? MirroredPortPivot : PortPivot;
            var logical = new Vector2(at.X, at.Z);
            var depth = Projection().Distortion(left ? GameSlotIds.PortMarkerLeft : GameSlotIds.PortMarker, logical).M11;
            var art = Art(View("port.0.marker")).transform;

            // 軸の位置 = 足元 + 奥行きの拡大 ×（スロットの倍率 ×（接地点から軸までのずれ + 上へのずれ）+ 高さ）
            var expectedAxis = Projection().ToWorld(logical)
                + depth * (MarkerScale * (axis - new Vector2(pivot.X, pivot.Y) + new Vector2(0f, lift / 100f))
                    + new Vector2(0f, MarkerElevation));
            var actualAxis = art.TransformPoint(axis - new Vector2(0.5f, 0.5f)); // 取り込みの接地点は中央
            Assert.That(Vector2.Distance(actualAxis, expectedAxis), Is.LessThan(1e-3f), $"{label} の軸の位置");

            // 傾かず、裏返らず、横と縦の大きさだけが変わる
            Vector2 right = art.TransformVector(Vector3.right), up = art.TransformVector(Vector3.up);
            Assert.That(right.x, Is.EqualTo(depth * MarkerScale * scaleX).Within(1e-3f), $"{label} の横の大きさ");
            Assert.That(up.y, Is.EqualTo(depth * MarkerScale * scaleY).Within(1e-3f), $"{label} の縦の大きさ");
            Assert.That(right.y, Is.EqualTo(0f).Within(1e-4f), $"{label} 横軸は水平");
            Assert.That(up.x, Is.EqualTo(0f).Within(1e-4f), $"{label} 縦軸は垂直");
        }

        [Test, Description("W48")]
        public void 左の受け取り口の箱だけが接地点を軸に左右反転する()
        {
            var positions = new[]
            {
                new Vec2(0, 5), new Vec2(0, 3), new Vec2(0, 1), new Vec2(12, 5), new Vec2(12, 3), new Vec2(12, 1)
            };
            var fire = new Vec2(3, 3); // 既定の位置は盤面の中央で、左半分に入らない
            _board.Value = Display(ports: positions.Select(position => new PortDisplay(position, true)),
                hazards: new[] { Bug(1, 0.5f, 3) }, fire: fire);

            _presenter.Advance(0.5f); // ▼のパンチが終わった元の姿勢にする
            for (var i = 0; i < positions.Length; i++)
            {
                AssertArt($"port.{i}", positions[i], PortPivot, mirrored: i < 3, upright: true);
                // ▼だけの絵は、左の口にも左向きの別の絵を使うので、裏返さない
                AssertArt($"port.{i}.marker", positions[i], i < 3 ? MirroredPortPivot : PortPivot, mirrored: false,
                    elevation: MarkerElevation, upright: true, slotScale: MarkerScale);
            }
            // 鍋・火・虫は、左半分にあっても反転せず、今までどおり位置に応じて歪む
            AssertArt("pot", PotAt, DefaultPivot, mirrored: false, elevation: 0.5f);
            AssertArt("fire", fire, DefaultPivot, mirrored: false);
            AssertArt("hazard.1", new Vec2(0.5f, 3), DefaultPivot, mirrored: false);
        }

        [Test, Description("W80-01")]
        public void W80_01_左の口は左用の箱の絵を裏返さずに使い_右の口は今の絵を使う()
        {
            UsePresenter(Catalog(portLeft: Slot(pivot: MirroredPortPivot, image: "field/belt_box_left.png")));
            _board.Value = Display(ports: SixPorts.Select(position => new PortDisplay(position, false)));

            for (var i = 0; i < SixPorts.Length; i++)
            {
                var slotId = i < 3 ? GameSlotIds.PortLeft : GameSlotIds.Port;
                Assert.That(View($"port.{i}").SlotId, Is.EqualTo(slotId), $"口{i} のスロット");
                Assert.That(Art(View($"port.{i}")).sprite, Is.SameAs(_sprites.Get(slotId)), $"口{i} の絵");
                // 左用の絵は初めから左向きで、接地点の左右も逆。どちらも裏返さず、傾けず、奥行きの倍率だけをかける
                AssertArt($"port.{i}", SixPorts[i], i < 3 ? MirroredPortPivot : PortPivot, mirrored: false, upright: true);
            }
        }

        // 左用の箱の項目が無い、または image が null のときは、今までどおり右の絵を左右反転して左にも使う
        [TestCase(false, TestName = "W80_02_左用の箱の項目か絵が無ければ今の絵を左右反転して使う(項目なし)")]
        [TestCase(true, TestName = "W80_02_左用の箱の項目か絵が無ければ今の絵を左右反転して使う(imageがnull)")]
        [Description("W80-02")]
        public void W80_02_左用の箱の項目か絵が無ければ今の絵を左右反転して使う(bool entryWithNullImage)
        {
            UsePresenter(Catalog(portLeft: entryWithNullImage ? Slot(pivot: MirroredPortPivot) : null));
            var left = new Vec2(0, 3);
            var right = new Vec2(12, 3);
            _board.Value = Display(ports: new[] { new PortDisplay(left, false), new PortDisplay(right, false) });

            Assert.That(View("port.0").SlotId, Is.EqualTo(GameSlotIds.Port));
            Assert.That(View("port.1").SlotId, Is.EqualTo(GameSlotIds.Port));
            Assert.That(_sprites.Requested, Does.Not.Contain(GameSlotIds.PortLeft), "ダミーの四角を左に出さない");
            AssertArt("port.0", left, PortPivot, mirrored: true, upright: true);
            AssertArt("port.1", right, PortPivot, mirrored: false, upright: true);
        }

        [Test, Description("W80-04")]
        public void W80_04_ベルトは口ごとに1本ずつ_奥行きで歪まず_太さだけ箱の口に合わせて出る()
        {
            UsePresenter(Catalog(belts: true), GameSlotIds.LeftBelt, GameSlotIds.RightBelt);
            _board.Value = Display(ports: SixPorts.Select(position => new PortDisplay(position, false)));

            AssertBelts();
            // シーンのベルト2つは、その側にベルトがある印としてだけ使い、絵を持たない
            foreach (var fixedView in _view.FixedViews)
            {
                var visual = fixedView.transform.Find(EntityView.VisualName);
                Assert.That(visual == null || visual.Find(EntityView.ArtName).GetComponent<SpriteRenderer>().sprite == null,
                    Is.True, fixedView.SlotId + " は絵を出さない");
            }

            var first = View("belt.0");
            _board.Value = Display(ports: SixPorts.Select(position => new PortDisplay(position, true)));
            AssertBelts();
            Assert.That(View("belt.0"), Is.SameAs(first), "再通知で作り直さない");
        }

        void AssertBelts()
        {
            Assert.That(_presenter.Keys.Where(key => key.StartsWith("belt.", StringComparison.Ordinal)),
                Is.EquivalentTo(Enumerable.Range(0, 6).Select(i => $"belt.{i}")));
            for (var i = 0; i < SixPorts.Length; i++)
            {
                var left = i < 3;
                var view = View($"belt.{i}");
                var pivot = left ? LeftBeltPivot : RightBeltPivot;
                Assert.That(view.SlotId, Is.EqualTo(left ? GameSlotIds.LeftBelt : GameSlotIds.RightBelt), $"ベルト{i}");
                var logical = new Vector2(SixPorts[i].X, SixPorts[i].Z);
                var foot = Projection().ToWorld(logical);

                // 太さは、つながる箱の口の幅に合わせる（W86）。期待値は、絵の画素から測った値（上の端・下の端）で独立に求める。
                // 箱は左右の大きさの比だけを縦横同じにかけて描く。このテストの箱は、倍率 1・接地点の高さ PortPivot.Y
                const float boxImageHeight = 470f, faceTop = 198f, faceBottom = 399f; // 箱の絵（566×470px）の、ベルト側の縦の辺
                const float beltTop = 49f, beltBottom = 283f, beltHeight = 327f; // ベルトの絵（1135×327px）の、全体の上下
                var boxDraw = Projection().Distortion(GameSlotIds.Port, logical).M11;
                var face = (faceBottom - faceTop) / 100f * boxDraw;
                var squash = face / ((beltBottom - beltTop) / 100f * BeltScale);
                var faceCenter = (boxImageHeight * (1f - PortPivot.Y) - (faceTop + faceBottom) / 2f) / 100f * boxDraw;
                var tread = beltHeight * (1f - pivot.Y);
                var lift = faceCenter + ((beltTop + beltBottom) / 2f - tread) / 100f * BeltScale * squash;

                var art = Art(view).transform;
                var pivotPoint = art.TransformPoint(new Vector2(pivot.X, pivot.Y) - new Vector2(0.5f, 0.5f)); // 取り込みの接地点は中央
                Assert.That(Vector2.Distance(pivotPoint, foot + Vector2.up * lift), Is.LessThan(1e-3f),
                    $"ベルト{i} の接地点は口の足元から箱の口の中心の高さへ持ち上げた位置");
                // 回転もせん断もなく、横はスロットの倍率のまま、縦だけが口ごとに縮む
                Vector2 right = art.TransformVector(Vector3.right), up = art.TransformVector(Vector3.up);
                Assert.That(right.x, Is.EqualTo(BeltScale).Within(1e-3f), $"ベルト{i} の横の大きさ");
                Assert.That(up.y, Is.EqualTo(BeltScale * squash).Within(1e-3f), $"ベルト{i} の縦の大きさ");
                Assert.That(right.y, Is.EqualTo(0f).Within(1e-4f), $"ベルト{i} 横軸は水平");
                Assert.That(up.x, Is.EqualTo(0f).Within(1e-4f), $"ベルト{i} 縦軸は垂直");
                Assert.That(SortingOrder($"belt.{i}"), Is.EqualTo(BeltOrder), $"ベルト{i} の重なり順");
            }
        }

        [Test, Description("W80-05")]
        public void W80_05_シーンにその側のベルトが無ければ口ごとのベルトも出さない()
        {
            IEnumerable<string> Belts() => _presenter.Keys.Where(key => key.StartsWith("belt.", StringComparison.Ordinal));
            var ports = SixPorts.Select(position => new PortDisplay(position, false));

            // ベルトの固定の絵も、ベルトのスロットも持たない盤面
            _board.Value = Display(ports: ports);
            Assert.That(Belts(), Is.Empty);

            // 左のベルトだけがある盤面
            UsePresenter(Catalog(belts: true), GameSlotIds.LeftBelt);
            _board.Value = Display(ports: ports);
            Assert.That(Belts(), Is.EquivalentTo(new[] { "belt.0", "belt.1", "belt.2" }));
        }

        // 100×100 px（1×1 ユニット）の絵の接地点と四隅が、足元を基準に「裏返し → 歪み M」をかけた位置にあること。
        // 接地点は中央から外してあるので、画像の中心を軸に反転したときは足元からずれて落ちる。
        // upright の絵（受け渡し口の箱と▼）は、傾きもせん断もかけず、左右の大きさの比だけを縦横同じにかける
        void AssertArt(string key, Vec2 at, Vector2F pivot, bool mirrored, float elevation = 0f, bool upright = false,
            float slotScale = 1f)
        {
            var projection = Projection();
            var logical = new Vector2(at.X, at.Z);
            var foot = projection.ToWorld(logical);
            var distortion = projection.Distortion(logical);
            if (upright)
            {
                // 作画の基準位置での 1 ユニットの幅との比（画面上の長さ）
                var width = (projection.ToWorld(logical + Vector2.right) - foot).magnitude;
                var anchor = projection.ToWorld(projection.ArtAnchor);
                var anchorWidth = (projection.ToWorld(projection.ArtAnchor + Vector2.right) - anchor).magnitude;
                var scale = width / anchorWidth;
                distortion = new Linear2(scale, 0f, 0f, scale);
            }
            var art = Art(View(key)).transform;
            Assert.That(Vector2.Distance(View(key).transform.position, foot), Is.LessThan(Tolerance), key + " の足元");
            foreach (var point in new[]
            {
                new Vector2(pivot.X, pivot.Y), Vector2.zero, Vector2.right, Vector2.one, Vector2.up
            })
            {
                var fromPivot = new Vector2(point.x - pivot.X, point.y - pivot.Y) * slotScale + new Vector2(0f, elevation);
                var expected = foot + distortion.Apply(new Vector2(mirrored ? -fromPivot.x : fromPivot.x, fromPivot.y));
                var actual = art.TransformPoint(point - new Vector2(0.5f, 0.5f)); // 取り込みの接地点は中央
                Assert.That(Vector2.Distance(actual, expected), Is.LessThan(1e-3f), $"{key} の絵の {point}");
            }
        }

        [UnityTest]
        public IEnumerator 食材は受け取り口の位置に出て_無くなると消える()
        {
            var port = new Vec2(0, 5);
            _board.Value = Display(ingredients: new BoardItem(port, IngredientsSlot));
            yield return null;

            var ingredients = View("ingredients");
            Assert.That(ingredients.SlotId, Is.EqualTo(IngredientsSlot));
            Assert.That(Art(ingredients).sprite, Is.SameAs(_sprites.Get(IngredientsSlot)));
            Assert.That(Vector2.Distance(ingredients.transform.position, Projection().ToWorld(new Vector2(port.X, port.Z))),
                Is.LessThan(Tolerance), "受け取り口の足元に出る");

            _board.Value = Display();
            yield return null;
            Assert.That(_presenter.Keys, Has.No.Member("ingredients"));
            Assert.That(ingredients == null, Is.True, "食材が無くなると View は破棄される");
            Assert.That(Children("ingredients"), Is.EqualTo(0));
        }

        [Test]
        public void スロットの倍率と接地点と位置ごとの歪みを画像に渡す()
        {
            // 奥の隅に、倍率 1.5・中央でない pivot (0.25, 0.1) のスロットを置く。
            // 取り込みの接地点は (0.5, 0.5)、画像は 1×1 ユニット。足元からの画像のずれは (0.25, 0.4) × 1.5
            var logical = new Vector2(1f, 5f);
            _board.Value = Display(ingredients: new BoardItem(new Vec2(logical.x, logical.y), IngredientsSlot));

            var distortion = Projection().Distortion(logical);
            Assert.That(Mathf.Abs(distortion.M00 - 1f) + Mathf.Abs(distortion.M01) + Mathf.Abs(distortion.M10) + Mathf.Abs(distortion.M11 - 1f),
                Is.GreaterThan(0.1f), "奥の隅では歪みが恒等でない");

            var view = View("ingredients");
            var art = Art(view);
            Assert.That(art.transform.localScale.x, Is.EqualTo(IngredientsScale).Within(Tolerance));
            Assert.That(art.transform.localScale.y, Is.EqualTo(IngredientsScale).Within(Tolerance));

            var expected = distortion.Apply(new Vector2(0.25f, 0.4f) * IngredientsScale);
            var actual = (Vector2)(art.transform.position - view.transform.position);
            Assert.That(Vector2.Distance(actual, expected), Is.LessThan(Tolerance),
                $"足元から画像までの位置が M × ずれ と合う。期待 {expected}、実際 {actual}");
        }

        // W64：stage.distortionPct は画像の歪みだけを変える。足元・影の位置と大きさと濃さ（12.3・12.5）は変えない
        [Test]
        public void W64_歪みの強さは絵だけに効き影と足元は変わらない()
        {
            var logical = new Vector2(1f, 5f);
            _board.Value = Display(hazards: new[] { Bug(1, logical.x, logical.y) });
            var fullFoot = Snapshot("hazard.1");
            var fullPot = Snapshot("pot");
            var fullCenter = (Vector2)Art(View("hazard.1")).transform.position;

            _presenter.Dispose();
            Object.Destroy(_view.gameObject);
            _view = new GameObject("BoardView").AddComponent<BoardView>();
            var catalog = Catalog(distortionStrength: 0.5f);
            _presenter = new BoardPresenter(_handler, _game, _view, catalog, _sprites, Shapes());
            _presenter.Initialize();

            Assert.That(Snapshot("hazard.1"), Is.EqualTo(fullFoot), "虫の足元と影");
            Assert.That(Snapshot("pot"), Is.EqualTo(fullPot), "鍋の足元と影");
            // 虫の絵の中心は、足元から接地点 (0.5, 0) と中心 (0.5, 0.5) の差 (0, 0.5) だけ、強さ 0.5 の歪みで動いた所にある
            var half = new StageProjection(catalog.Stage);
            var foot = (Vector2)View("hazard.1").transform.position;
            var expected = foot + half.Distortion(logical).Apply(new Vector2(0f, 0.5f));
            var center = (Vector2)Art(View("hazard.1")).transform.position;
            Assert.That(Vector2.Distance(center, expected), Is.LessThan(Tolerance));
            Assert.That(Vector2.Distance(center, fullCenter), Is.GreaterThan(0.01f), "強さ 1 のときから絵だけが動く");
        }

        (Vector3 Foot, Bounds Shadow, float Alpha) Snapshot(string key)
        {
            var view = View(key);
            return (view.transform.position, Shadow(view).bounds, Shadow(view).color.a);
        }

        [UnityTest]
        public IEnumerator 地平線の手前でも投影結果が非有限なら影を消す()
        {
            // 有限のずれを拡大して float の範囲を超えさせる。全頂点が同じ無限大だと
            // 幅は NaN になり、投影可能性と影の大きさの上限だけでは検出できない。
            var shape = HitShape.Box(new Vec2(1, 0.25f), new Vec2(float.MaxValue, -0.5f));
            var projection = UseTrapezoidStage(shape);
            var logical = new Vector2(6, 0);
            var foot = projection.ToWorld(logical);
            foreach (var point in shape.Outline())
            {
                var offset = new Vector2(point.X, point.Z);
                Assert.That(projection.CanProject(logical + offset), Is.True);
                Assert.That(float.IsInfinity(projection.LocalToWorld(offset, foot, false).x), Is.True);
            }

            _board.Value = Display(hazards: new[] { Bug(1, logical.x, logical.y) });
            yield return null;
            var bug = View("hazard.1");
            Assert.That(Shadow(bug).enabled, Is.False);
            AssertFinite(bug.transform);
            AssertFinite(Shadow(bug).transform);
        }

        // カタログと固定の絵を差し替えた Presenter にする。fixedSlots は、シーンに置いた固定の絵のスロット
        void UsePresenter(PresentationCatalog catalog, params string[] fixedSlots)
        {
            _presenter.Dispose();
            Object.Destroy(_view.gameObject);
            _view = new GameObject("BoardView").AddComponent<BoardView>();
            foreach (var slotId in fixedSlots)
            {
                var fixedView = _view.CreateEntity("Fixed." + slotId);
                fixedView.SlotId = slotId;
                ((List<EntityView>)_view.FixedViews).Add(fixedView);
            }
            _presenter = new BoardPresenter(_handler, _game, _view, catalog, _sprites, Shapes());
            _presenter.Initialize();
        }

        // 奥ほど狭い台形の盤面（調理台の絵は 14×9 ユニット）で、虫の判定を bug にした Presenter に差し替える。
        // 足元 (6, 3) の虫を1体置いた一覧から始める
        StageProjection UseTrapezoidStage(HitShape bug)
        {
            _presenter.Dispose();
            Object.Destroy(_view.gameObject);
            var corners = new[] { new Vector2F(0, 0), new Vector2F(14, 0), new Vector2F(8, 9), new Vector2F(6, 9) };
            _board.Value = Display(hazards: new[] { Bug(1, 6, 3) });
            _view = new GameObject("BoardView").AddComponent<BoardView>();
            var catalog = Catalog(corners);
            _presenter = new BoardPresenter(_handler, _game, _view, catalog, _sprites, Shapes(bug: bug));
            _presenter.Initialize();
            return new StageProjection(catalog.Stage);
        }

        EntityView View(string key)
        {
            Assert.That(_presenter.TryGetView(key, out var view), Is.True, key);
            return view;
        }

        IEnumerable<string> Markers() => _presenter.Keys.Where(k => k.EndsWith(".marker", StringComparison.Ordinal));

        IEnumerable<string> HazardKeys() => _presenter.Keys.Where(k => k.StartsWith("hazard.", StringComparison.Ordinal));

        // 名前が prefix で始まる、まだ破棄されていない子の数
        int Children(string prefix)
        {
            return _view.transform.Cast<Transform>().Count(child => child.name.StartsWith(prefix, StringComparison.Ordinal));
        }

        int SortingOrder(string key) => Art(View(key)).sortingOrder;

        static void AssertFinite(Transform t)
        {
            foreach (var v in new[] { t.position, t.localPosition, t.localScale })
            {
                Assert.That(float.IsNaN(v.x) || float.IsInfinity(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.y)
                    || float.IsNaN(v.z) || float.IsInfinity(v.z), Is.False, t.name + " に非有限値: " + v);
            }
        }

        static SpriteRenderer Art(EntityView view)
        {
            return view.transform.Find(EntityView.VisualName).Find(EntityView.ArtName).GetComponent<SpriteRenderer>();
        }

        static SpriteRenderer ContentRenderer(EntityView view)
        {
            return Art(view).transform.Find(EntityView.ContentName).GetComponent<SpriteRenderer>();
        }

        static SpriteRenderer Shadow(EntityView view)
        {
            return view.transform.Find(EntityView.ShadowName).GetComponent<SpriteRenderer>();
        }

        static StageProjection Projection() => new StageProjection(Catalog().Stage);

        static readonly IEqualityComparer<Color> ColorComparer = new ColorEquality();

        static BoardDisplay Display(
            BoardItem? dish = null,
            bool chilled = false,
            BoardItem? ingredients = null,
            IEnumerable<PortDisplay> ports = null,
            IEnumerable<HazardDisplay> hazards = null,
            Vec2? fire = null)
        {
            return new BoardDisplay(
                new BoardItem(PotAt, GameSlotIds.Pot),
                dish,
                new BoardItem(fire ?? FireAt, GameSlotIds.Fire(1), chilled ? GameSlotIds.Chill : null),
                chilled,
                ingredients,
                ports ?? Array.Empty<PortDisplay>(),
                hazards ?? Array.Empty<HazardDisplay>());
        }

        static BoardItem Dish(string slotId, bool smoking)
        {
            return new BoardItem(PotAt, slotId, smoking ? GameSlotIds.Smoke : null);
        }

        static HazardDisplay Bug(int id, float x, float z) => new HazardDisplay(id, HazardKinds.Bug, new BoardItem(new Vec2(x, z), GameSlotIds.Bug));

        // portLeft は左用の箱のスロット（null なら項目が無い）。belts はベルト2スロットを入れるか
        static PresentationCatalog Catalog(Vector2F[] corners = null, bool fallShadow = false,
            float distortionStrength = 1f, SlotVisual portLeft = null, bool belts = false)
        {
            corners = corners ?? new[] { new Vector2F(-8, -4), new Vector2F(8, -4), new Vector2F(5.6f, 0.4f), new Vector2F(-5.6f, 0.4f) };
            var slots = new Dictionary<string, SlotVisual>
            {
                [GameSlotIds.Pot] = Slot(shadow: true, elevation: 0.5f),
                [GameSlotIds.Fire(1)] = Slot(),
                [GameSlotIds.Chill] = Slot(),
                [GameSlotIds.Smoke] = Slot(),
                ["dish.fried_rice.cooking"] = Slot(),
                ["dish.fried_rice.done"] = Slot(),
                ["dish.mapo_tofu.cooking"] = Slot(),
                [GameSlotIds.Port] = Slot(pivot: PortPivot),
                [GameSlotIds.PortHighlight] = Slot(order: 1, pivot: PortPivot),
                [GameSlotIds.PortMarker] = Slot(order: 2, pivot: PortPivot, elevation: MarkerElevation, scale: MarkerScale),
                [GameSlotIds.PortMarkerLeft] = Slot(order: 2, pivot: MirroredPortPivot, elevation: MarkerElevation, scale: MarkerScale),
                [GameSlotIds.Bug] = Slot(shadow: true),
                [GameSlotIds.Ice] = Slot(shadow: fallShadow),
                [GameSlotIds.Oil] = Slot(shadow: fallShadow),
                [GameSlotIds.Warning] = Slot(),
                [GameSlotIds.WarningBand] = Slot(),
                [IngredientsSlot] = Slot(scale: IngredientsScale, pivot: new Vector2F(0.25f, 0.1f)),
            };
            if (portLeft != null)
            {
                slots[GameSlotIds.PortLeft] = portLeft;
            }
            if (belts)
            {
                slots[GameSlotIds.LeftBelt] = Slot(order: BeltOrder, pivot: LeftBeltPivot, scale: BeltScale);
                slots[GameSlotIds.RightBelt] = Slot(order: BeltOrder, pivot: RightBeltPivot, scale: BeltScale);
            }
            var empty = new Dictionary<string, string>();
            return new PresentationCatalog(
                new StageVisualRule(new GameRules(1, "none", 12, 6), corners[0], corners[1],
                    corners[2], corners[3], new Vec2(6, 3), ShadowOpacity, ShadowFadeElevation,
                    distortionStrength),
                new PresentationRules(0.9f, 0.7f, 0.8f, ChillFlameScale, "#0080FF", 0.5f, 0.5f, 3f),
                slots, empty, empty, new Dictionary<string, IReadOnlyList<string>>());
        }

        static SlotVisual Slot(bool shadow = false, float elevation = 0f, int order = 0, Vector2F? pivot = null,
            float scale = 1f, string image = null)
        {
            return new SlotVisual(image, scale, pivot ?? DefaultPivot, order, elevation, shadow, 100, 100);
        }

        static HitShapeSet Shapes(HitShape bug = null, HitShape ice = null, HitShape oil = null)
        {
            return new HitShapeSet(
                HitShape.Ellipse(new Vec2(2, 1)),
                HitShape.Circle(0.4f),
                bug ?? HitShape.Circle(0.3f),
                ice ?? HitShape.Circle(0.5f),
                oil ?? HitShape.Circle(0.5f),
                HitShape.Box(new Vec2(0.6f, 0.6f)));
        }

        sealed class StubHandler : IBoardHandler
        {
            public StubHandler(ReactiveProperty<BoardDisplay> board) => Board = board;

            public ReadOnlyReactiveProperty<BoardDisplay> Board { get; }
        }

        // 営業の状態の代役。最初は営業中
        sealed class StubStatus : IGameStatusReader, IDisposable
        {
            readonly ReactiveProperty<GameStatus> _status = new ReactiveProperty<GameStatus>(GameStatus.Running);

            public GameStatus Value
            {
                set => _status.Value = value;
            }

            public ReadOnlyReactiveProperty<GameStatus> Status => _status;

            public void Dispose() => _status.Dispose();
        }

        // ISpriteResolver の代役。スロットごとに1枚作って使い回し、要求されたスロットを記録する
        sealed class StubSprites : ISpriteResolver, IDisposable
        {
            readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();

            public List<string> Requested { get; } = new List<string>();

            public IEnumerable<Sprite> All => _sprites.Values;

            public Sprite GetSprite(string slotId)
            {
                Requested.Add(slotId);
                return Get(slotId);
            }

            public Sprite Get(string slotId)
            {
                if (!_sprites.TryGetValue(slotId, out var sprite))
                {
                    var texture = new Texture2D(100, 100);
                    sprite = Sprite.Create(texture, new Rect(0, 0, 100, 100), new Vector2(0.5f, 0.5f), 100f);
                    sprite.name = slotId;
                    _sprites.Add(slotId, sprite);
                }
                return sprite;
            }

            public void Dispose()
            {
                foreach (var sprite in _sprites.Values)
                {
                    Object.Destroy(sprite.texture);
                    Object.Destroy(sprite);
                }
                _sprites.Clear();
            }
        }

        sealed class ColorEquality : IEqualityComparer<Color>
        {
            public bool Equals(Color a, Color b)
            {
                return Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f
                    && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;
            }

            public int GetHashCode(Color color) => 0;
        }
    }
}
