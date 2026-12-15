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

        static readonly Vec2 PotAt = new Vec2(4, 2);
        static readonly Vec2 FireAt = new Vec2(6, 3);
        static readonly Vector2F DefaultPivot = new Vector2F(0.5f, 0f);

        // 左右対称でない接地点。反転の軸が画像の中心か接地点かを区別できる
        static readonly Vector2F PortPivot = new Vector2F(0.3f, 0.1f);

        // 左の口用の▼の絵は初めから左向きに描いてあるので、接地点も左右が逆になる
        static readonly Vector2F MirroredPortPivot = new Vector2F(0.7f, 0.1f);

        ReactiveProperty<BoardDisplay> _board;
        StubHandler _handler;
        StubSprites _sprites;
        BoardView _view;
        BoardPresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _board = new ReactiveProperty<BoardDisplay>(Display());
            _handler = new StubHandler(_board);
            _sprites = new StubSprites();
            _view = new GameObject("BoardView").AddComponent<BoardView>();
            _presenter = new BoardPresenter(_handler, _view, Catalog(), _sprites, Shapes());
            _presenter.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            _presenter.Dispose();
            Object.Destroy(_view.gameObject);
            _sprites.Dispose();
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
            var warning = new BoardItem(new Vec2(3, 3), GameSlotIds.Warning, opacity: 0.5f);
            var falling = new BoardItem(new Vec2(3, 3), GameSlotIds.Ice, elevation: 1.5f);

            _board.Value = Display(hazards: new[] { new HazardDisplay(9, HazardKinds.Ice, warning, falling) });

            Assert.That(Art(View("hazard.9")).color.a, Is.EqualTo(0.5f).Within(Tolerance));
            var foot = View("hazard.9.falling").transform.position;
            Assert.That(Art(View("hazard.9.falling")).transform.position.y, Is.GreaterThan(foot.y + 1f), "高さ 1.5 の分だけ上");
            Assert.That(SortingOrder("hazard.9.falling"), Is.GreaterThan(SortingOrder("hazard.9")), "高い方が手前");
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
        public void 指定口の強調は強調する口にだけ重ねる()
        {
            var ports = new[]
            {
                new PortDisplay(new Vec2(0, 5), false), new PortDisplay(new Vec2(0, 1), true),
                new PortDisplay(new Vec2(12, 5), true), new PortDisplay(new Vec2(12, 1), false),
            };
            _board.Value = Display(ports: ports);

            Assert.That(_presenter.Keys.Where(k => k.StartsWith("port.", StringComparison.Ordinal) && k.EndsWith(".highlight", StringComparison.Ordinal)),
                Is.EquivalentTo(new[] { "port.1.highlight", "port.2.highlight" }));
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
            Assert.That(Art(View("port.2.marker")).sortingOrder, Is.GreaterThan(Art(View("port.2.highlight")).sortingOrder),
                "▼は強調の手前");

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

        // 100×100 px の絵（1ユニット四方）に、KURABE.md 5章のパンチ（28.8px 上・1.28倍 → 0.126秒で 9.6px 下・横0.92縦1.04 → 0.324秒で元）をかける。
        // 軸（▼の枠の下の中央）は、拡大しても動かず、上下にだけ動く
        [TestCase(false)]
        [TestCase(true)]
        [Description("W48")]
        public void 矢印は始まり_0_126秒_0_324秒で軸を動かさずに拡大し_上下に動く(bool left)
        {
            var at = left ? new Vec2(0, 3) : new Vec2(12, 3);
            _board.Value = Display(ports: new[] { new PortDisplay(at, true) });
            var key = "port.0.marker";
            // 左の絵は軸が (132, 156)、右の絵は (218, 156)（350×384 px の絵の左上から）
            var axis = new Vector2((left ? 132f : 218f) / 350f, 1f - 156f / 384f);
            var pivot = left ? MirroredPortPivot : PortPivot;

            // 絵の大きさ 1 ユニット = 100px、スロットの scale は 1
            var steps = new[]
            {
                (seconds: 0f, lift: 28.8f, sx: 1.28f, sy: 1.28f),
                (seconds: 0.126f, lift: -9.6f, sx: 0.92f, sy: 1.04f),
                (seconds: 0.198f, lift: 0f, sx: 1f, sy: 1f), // 累計 0.324 秒
            };
            foreach (var step in steps)
            {
                _presenter.Advance(step.seconds);
                var depth = Projection().Distortion(left ? GameSlotIds.PortMarkerLeft : GameSlotIds.PortMarker,
                    new Vector2(at.X, at.Z)).M11;
                var foot = Projection().ToWorld(new Vector2(at.X, at.Z));
                var art = Art(View(key)).transform;

                // 軸の位置 = 足元 + 奥行きの拡大 ×（接地点から軸までのずれ）+ 上へのずれ
                var expectedAxis = foot + depth * (axis - new Vector2(pivot.X, pivot.Y))
                    + new Vector2(0f, depth * step.lift / 100f);
                var actualAxis = art.TransformPoint(axis - new Vector2(0.5f, 0.5f)); // 取り込みの接地点は中央
                Assert.That(Vector2.Distance(actualAxis, expectedAxis), Is.LessThan(1e-3f), $"{step.seconds} 秒の軸の位置");

                var width = Vector2.Distance(art.TransformPoint(new Vector2(0.5f, 0f)), art.TransformPoint(new Vector2(-0.5f, 0f)));
                var height = Vector2.Distance(art.TransformPoint(new Vector2(0f, 0.5f)), art.TransformPoint(new Vector2(0f, -0.5f)));
                Assert.That(width, Is.EqualTo(depth * step.sx).Within(1e-3f), $"{step.seconds} 秒の横の大きさ");
                Assert.That(height, Is.EqualTo(depth * step.sy).Within(1e-3f), $"{step.seconds} 秒の縦の大きさ");
                // 横幅が縦より小さくなる姿勢でも、傾かない
                Vector2 right = art.TransformVector(Vector3.right), up = art.TransformVector(Vector3.up);
                Assert.That(right.y, Is.EqualTo(0f).Within(1e-4f), $"{step.seconds} 秒 横軸は水平");
                Assert.That(up.x, Is.EqualTo(0f).Within(1e-4f), $"{step.seconds} 秒 縦軸は垂直");
                Assert.That(right.x, Is.Positive, $"{step.seconds} 秒 左右に裏返らない");
            }
        }

        [UnityTest, Description("W48")]
        public IEnumerator 矢印の動きは一時停止中は進まず_再開すると進む()
        {
            _board.Value = Display(ports: new[] { new PortDisplay(new Vec2(12, 3), true) });
            var art = Art(View("port.0.marker")).transform;
            var axis = new Vector2(218f / 350f, 1f - 156f / 384f) - new Vector2(0.5f, 0.5f);
            var start = art.TransformPoint(axis);
            var scale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                for (var i = 0; i < 5; i++)
                {
                    yield return null;
                    _presenter.Tick();
                }
                Assert.That(Vector2.Distance(art.TransformPoint(axis), start), Is.LessThan(1e-5f), "止まっている間は始まりの姿勢のまま");
                Assert.That(art.lossyScale.x, Is.EqualTo(Projection().Distortion(GameSlotIds.PortMarker, new Vector2(12, 3)).M11 * 1.28f).Within(1e-3f));

                // 再開すると 0.126 秒を過ぎるまで進める。始まりの 28.8px 上より下がる
                Time.timeScale = 1f;
                var elapsed = 0f;
                while (elapsed < 0.15f)
                {
                    yield return null;
                    _presenter.Tick();
                    elapsed += Time.deltaTime;
                }
                Assert.That(start.y - art.TransformPoint(axis).y, Is.GreaterThan(0.05f), "動き出して始まりより下がる");
            }
            finally
            {
                Time.timeScale = scale;
            }
        }

        [Test, Description("W48")]
        public void 左の受け取り口の絵と強調だけが接地点を軸に左右反転する()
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
                foreach (var key in new[] { $"port.{i}", $"port.{i}.highlight" })
                {
                    AssertArt(key, positions[i], PortPivot, mirrored: i < 3, upright: true);
                }
                // ▼だけの絵は、左の口にも左向きの別の絵を使うので、裏返さない
                AssertArt($"port.{i}.marker", positions[i], i < 3 ? MirroredPortPivot : PortPivot, mirrored: false, upright: true);
            }
            // 鍋・火・虫は、左半分にあっても反転せず、今までどおり位置に応じて歪む
            AssertArt("pot", PotAt, DefaultPivot, mirrored: false, elevation: 0.5f);
            AssertArt("fire", fire, DefaultPivot, mirrored: false);
            AssertArt("hazard.1", new Vec2(0.5f, 3), DefaultPivot, mirrored: false);
        }

        // 100×100 px（1×1 ユニット）の絵の接地点と四隅が、足元を基準に「裏返し → 歪み M」をかけた位置にあること。
        // 接地点は中央から外してあるので、画像の中心を軸に反転したときは足元からずれて落ちる。
        // upright の絵（受け渡し口の箱と強調）は、傾きもせん断もかけず、左右の大きさの比だけを縦横同じにかける
        void AssertArt(string key, Vec2 at, Vector2F pivot, bool mirrored, float elevation = 0f, bool upright = false)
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
                var fromPivot = new Vector2(point.x - pivot.X, point.y - pivot.Y + elevation);
                var expected = foot + distortion.Apply(new Vector2(mirrored ? -fromPivot.x : fromPivot.x, fromPivot.y));
                var actual = art.TransformPoint(point - new Vector2(0.5f, 0.5f)); // 取り込みの接地点は中央
                Assert.That(Vector2.Distance(actual, expected), Is.LessThan(1e-3f), $"{key} の絵の {point}");
            }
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
            _presenter = new BoardPresenter(_handler, _view, catalog, _sprites, Shapes(bug: bug));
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
            IEnumerable<PortDisplay> ports = null,
            IEnumerable<HazardDisplay> hazards = null,
            Vec2? fire = null)
        {
            return new BoardDisplay(
                new BoardItem(PotAt, GameSlotIds.Pot),
                dish,
                new BoardItem(fire ?? FireAt, GameSlotIds.Fire(1), chilled ? GameSlotIds.Chill : null),
                chilled,
                null,
                ports ?? Array.Empty<PortDisplay>(),
                hazards ?? Array.Empty<HazardDisplay>());
        }

        static BoardItem Dish(string slotId, bool smoking)
        {
            return new BoardItem(PotAt, slotId, smoking ? GameSlotIds.Smoke : null);
        }

        static HazardDisplay Bug(int id, float x, float z) => new HazardDisplay(id, HazardKinds.Bug, new BoardItem(new Vec2(x, z), GameSlotIds.Bug));

        static PresentationCatalog Catalog(Vector2F[] corners = null)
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
                [GameSlotIds.PortMarker] = Slot(order: 2, pivot: PortPivot),
                [GameSlotIds.PortMarkerLeft] = Slot(order: 2, pivot: MirroredPortPivot),
                [GameSlotIds.Bug] = Slot(shadow: true),
                [GameSlotIds.Ice] = Slot(),
                [GameSlotIds.Warning] = Slot(),
            };
            var empty = new Dictionary<string, string>();
            return new PresentationCatalog(
                new StageVisualRule(new GameRules(1, "none", 12, 6), corners[0], corners[1],
                    corners[2], corners[3], new Vec2(6, 3), ShadowOpacity, ShadowFadeElevation),
                new PresentationRules(0.9f, 0.7f, 0.8f, ChillFlameScale, "#0080FF", 0.5f, 0.5f, 3f),
                slots, empty, empty, new Dictionary<string, IReadOnlyList<string>>());
        }

        static SlotVisual Slot(bool shadow = false, float elevation = 0f, int order = 0, Vector2F? pivot = null)
        {
            return new SlotVisual(null, 1f, pivot ?? DefaultPivot, order, elevation, shadow, 100, 100);
        }

        static HitShapeSet Shapes(HitShape bug = null)
        {
            return new HitShapeSet(
                HitShape.Ellipse(new Vec2(2, 1)),
                HitShape.Circle(0.4f),
                bug ?? HitShape.Circle(0.3f),
                HitShape.Circle(0.5f),
                HitShape.Box(new Vec2(0.6f, 0.6f)));
        }

        sealed class StubHandler : IBoardHandler
        {
            public StubHandler(ReactiveProperty<BoardDisplay> board) => Board = board;

            public ReadOnlyReactiveProperty<BoardDisplay> Board { get; }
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
