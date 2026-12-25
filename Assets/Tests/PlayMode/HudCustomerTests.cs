#if UNITY_EDITOR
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
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using HeatLevel = Hackathon26Win07.Game.Core.HeatLevel;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W66：客の上半身（仕様書 12.1）と、納品の着地に合わせた顔の変わり方（仕様書 12.2）。
    // 本物の HudHandler・HudUseCase・HudPresenter と Hud.prefab を組み、Core と同じ順（World の後に事象）で流す。
    public sealed class HudCustomerTests
    {
        const int Seed = 7;
        static readonly string[] TwoCustomers = { "c1", "c2" };

        FakeGameOutput _output;
        HudHandler _handler;
        StubSprites _images;
        HudView _hud;
        HudPresenter _presenter;
        Camera _camera;
        RenderTexture _screen;
        // 円の分母（料理ごとの制限時間）を出す制作データの代役（W100）
        readonly FakeRules _rules = new FakeRules();
        // 本番の登録（HudViewRegistration）を通す試験だけが使う（W100-06）
        LifetimeScope _scope;
        PauseMenuView _menu;

        [SetUp]
        public void SetUp()
        {
            _images = new StubSprites();
            _output = new FakeGameOutput(Waiting(1));
            Open(TwoCustomers);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scope != null)
            {
                _scope.Dispose();
                Object.Destroy(_scope.gameObject);
            }
            if (_menu != null)
            {
                Object.Destroy(_menu.gameObject);
            }
            Close();
            _output.Dispose();
            _images.Dispose();
            if (_camera != null)
            {
                // 描画先を付けたままのカメラを破棄する前に、先に外す（付いたまま Release すると別のエラーが出るおそれがある）
                _camera.targetTexture = null;
                Object.Destroy(_camera.gameObject);
            }
            if (_screen != null)
            {
                _screen.Release();
                Object.Destroy(_screen);
            }
        }

        // HUD を開く。営業の途中からなら、いまの公開状態で始まる。withRules が偽なら、制作データの無い組み立てにする
        void Open(string[] customers, bool withRules = true)
        {
            _handler = new HudHandler(_output,
                new HudUseCase(HudPresenterTests.Catalog(), new CustomerSequence(customers, Seed)),
                new FakeGameControl(), new FakeSettingsScreen());
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _presenter = new HudPresenter(_handler, _hud, HudViewCheckScope.Speech(_output.Events), _images,
                new PauseMenuTexts(), new ReactionSlots(HudPresenterTests.Rules()), HudPresenterTests.Catalog(),
                rules: withRules ? _rules : null);
            _presenter.Initialize();
        }

        void Close()
        {
            _presenter.Dispose();
            Object.Destroy(_hud.gameObject);
            _handler.Dispose();
        }

        [Test, Description("W66-30")]
        public void W66_30_注文を待つ間はふだんの顔の客が出ている()
        {
            AssertFace(GameSlotIds.CustomerCalm(Customer(1)), "1人目を待つ間");
            Assert.That(_hud.Reaction.activeSelf, Is.False);

            _output.SetWorld(Waiting(2));
            Assert.That(Customer(2), Is.Not.EqualTo(Customer(1)), "前提：続けて同じ客は来ない");
            AssertFace(GameSlotIds.CustomerCalm(Customer(2)), "2人目を待つ間");

            // 営業が終わって客がいなくなっても、最後の客を残す
            _output.SetWorld(World(default, remainingTicks: 0));
            AssertFace(GameSlotIds.CustomerCalm(Customer(2)), "営業終了");
        }

        [TestCase(ReactionIds.Success, 1f, 0, "happy", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(大満足)")]
        [TestCase(ReactionIds.Success, 0.75f, 0, "calm", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(満足)")]
        [TestCase(ReactionIds.Success, 0.2f, 0, "meh", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(微妙)")]
        [TestCase(ReactionIds.Angry, 0f, 0, "angry", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(失敗)")]
        [TestCase(ReactionIds.Angry, 1f, 1, "angry", TestName = "W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(虫の混入)")]
        [Description("W66-31")]
        public void W66_31_反応の段で客の顔が変わり次の注文でふだんに戻る(string reactionId, float quality, int bugs, string face)
        {
            _output.SetWorld(Reacting(1, reactionId, quality, bugs));
            if (quality > 0f) _output.Publish(new DeliverySucceeded(8, 100, quality));
            else _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            _hud.Advance(DeliveryTiming.ReactionStart + 0.01f);

            AssertFace($"customer.{Customer(1)}.{face}", "着地の後");

            _output.SetWorld(Waiting(2));
            AssertFace(GameSlotIds.CustomerCalm(Customer(2)), "次の注文");
        }

        [Test, Description("W66-32")]
        public void W66_32_納品の顔は吹き出しと同時に変わる()
        {
            var calm = GameSlotIds.CustomerCalm(Customer(1));
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            AssertFace(calm, "納品の直後");

            _hud.Advance(DeliveryTiming.ReactionStart - 0.01f);
            // 着地を待つ間の再通知でも、先に顔を変えない
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f, ticks: 59));
            AssertFace(calm, "吹き出しの直前");
            Assert.That(BalloonScale(), Is.EqualTo(0f).Within(1e-4f), "吹き出しの直前は、まだ広がっていない");

            _hud.Advance(0.03f);
            AssertFace(GameSlotIds.CustomerHappy(Customer(1)), "吹き出しが始まった後");
            Assert.That(BalloonScale(), Is.GreaterThan(0f), "吹き出しも広がり始める");
        }

        [Test, Description("W66-32")]
        public void W66_32_残り時間0の納品では待たずに顔が変わる()
        {
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f, remainingTicks: 0));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            AssertFace(GameSlotIds.CustomerHappy(Customer(1)), "納品の直後");
        }

        [Test, Description("W66-33")]
        public void W66_33_失敗の顔は待たずに変わる()
        {
            _output.SetWorld(Reacting(1, ReactionIds.Angry, 0f));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            AssertFace(GameSlotIds.CustomerAngry(Customer(1)), "失敗の直後");
        }

        [Test, Description("W66-34")]
        public void W66_34_停止中と途中からの表示で客と顔が変わらない()
        {
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            _hud.Advance(0.2f);

            _output.SetStatus(GameStatus.Paused);
            _hud.Advance(1f);
            AssertFace(GameSlotIds.CustomerCalm(Customer(1)), "着地を待つ間に停止している");

            _output.SetStatus(GameStatus.Running);
            AssertFace(GameSlotIds.CustomerCalm(Customer(1)), "再開した直後");
            _hud.Advance(DeliveryTiming.ReactionStart - 0.2f + 0.01f);
            AssertFace(GameSlotIds.CustomerHappy(Customer(1)), "再開して吹き出しが始まった後");

            // 2人目の反応の途中で HUD を作り直す。納品の事象は届き直さない
            _output.SetWorld(Reacting(2, ReactionIds.Success, 0.2f, ticks: 30));
            Close();
            Open(TwoCustomers);
            AssertFace(GameSlotIds.CustomerMeh(Customer(2)), "反応の途中から表示した直後");
        }

        [Test, Description("W66-35")]
        public void W66_35_客の一覧が空なら客を出さない()
        {
            Close();
            Open(Array.Empty<string>());
            Assert.That(Body.enabled, Is.False, "待つ間");

            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            Assert.That(Body.enabled, Is.False, "反応中");
            Assert.That(_hud.Reaction.activeSelf, Is.True, "吹き出しは出る");
        }

        // 絵の透明な余白を除いた「見える範囲」で測る。キラキラ（Sparkle0〜2）は吹き出しの縁の外に出る飾りなので測らない
        [UnityTest, Description("W66-36")]
        public IEnumerator W66_36_客と吹き出しが重ならず画面に収まりしっぽが客の側にある()
        {
            _screen = new RenderTexture(3840, 2160, 0);
            _camera = new GameObject("W66_36.Camera", typeof(Camera)).GetComponent<Camera>();
            // 描画しないカメラで測る。有効なままだと yield return null の間に実際に描画し、-nographics では描画先を作れず
            // RenderTexture.Create failed になる。Canvas の大きさと配置の計算には、描画は要らない（GameSceneTests.LoadGameAt と同じ）
            _camera.enabled = false;
            _camera.targetTexture = _screen;
            Close();
            var customers = UseShippedArt();
            Open(customers);
            _hud.Canvas.worldCamera = _camera;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var canvas = (RectTransform)_hud.transform;
            Assert.That(canvas.rect.width, Is.EqualTo(3840f).Within(1f));
            Assert.That(canvas.rect.height, Is.EqualTo(2160f).Within(1f));

            var cases = new (string label, string reactionId, float quality, int bugs)[]
            {
                ("大満足", ReactionIds.Success, 1f, 0), ("満足", ReactionIds.Success, 0.75f, 0),
                ("微妙", ReactionIds.Success, 0.2f, 0), ("怒り", ReactionIds.Angry, 0f, 0), ("虫", ReactionIds.Angry, 1f, 1),
            };
            var bug = _hud.Reaction
                .GetComponentsInChildren<Image>(true).Single(image => image.name == "MixedBug");
            var balloon = _hud.transform.Find("CustomerPanel/Reaction/Balloon").GetComponent<Image>();
            var problems = new List<string>();
            // 一覧の客それぞれについて、最初に来る番号を求める
            var sequence = new CustomerSequence(customers, Seed);
            var numbers = customers.Select(id => Enumerable.Range(1, 100).First(n => sequence.For(n.ToString()) == id)).ToArray();
            foreach (var number in numbers)
            {
                foreach (var (name, reactionId, quality, bugs) in cases)
                {
                    var label = $"{sequence.For(number.ToString())} の{name}";
                    _output.SetWorld(Waiting(number));
                    var customer = VisibleRect(Body);
                    _output.SetWorld(Reacting(number, reactionId, quality, bugs));
                    customer = Union(customer, VisibleRect(Body));

                    Rect? speech = null;
                    for (var step = 0; step <= 70; step++)
                    {
                        foreach (var image in new[] { balloon, _hud.ReactionImage, bug })
                        {
                            if (!image.enabled) continue;
                            var area = VisibleRect(image);
                            speech = speech.HasValue ? Union(speech.Value, area) : area;
                        }
                        _hud.Advance(0.01f);
                    }
                    Assert.That(bug.enabled, Is.EqualTo(bugs > 0), label + "：前提の虫の絵");

                    if (speech.Value.Overlaps(customer)) problems.Add($"{label}: 客 {customer} と吹き出し {speech} が重なる");
                    if (!Contains(canvas.rect, customer)) problems.Add($"{label}: 客 {customer} が画面 {canvas.rect} の外に出る");
                    if (customer.xMin <= VisibleRect(balloon).center.x)
                        problems.Add($"{label}: 客 {customer} が、しっぽのある吹き出しの右側にいない {VisibleRect(balloon)}");
                }
            }
            Assert.That(problems, Is.Empty);
        }

        // ---- W89（#218）：客の枠と、皿の残り時間の円と数字（仕様書 12.1） ----

        RectTransform Frame => (RectTransform)_hud.CustomerFrameImage.transform;
        RectTransform Clip => (RectTransform)Frame.Find("Clip");
        Image Ring => _hud.DishTimerRing;
        // 枠の外形（影を除く）と枠線の太さ。Canvas の 3840×2160 で、1920×1080 の 2 倍
        const float FrameShadow = 16f;
        const float FrameBorder = 12f;
        // 客の絵の切り抜きの幅（W94 でも変えない）
        const float ClipWidth = 244f;

        [Test, Description("W89-01")]
        public void W89_01_枠は面と枠線と影の色と太さと向きが決まっている()
        {
            var image = _hud.CustomerFrameImage;
            Assert.That(image.type, Is.EqualTo(Image.Type.Sliced), "角丸の枠");
            Assert.That(image.raycastTarget, Is.False, "押せない部品");
            Assert.That(image.color, Is.EqualTo(Color.white), "絵を色で染めない");
            var sprite = image.sprite;
            Assert.That(sprite != null, Is.True);
            Assert.That(sprite.border, Is.EqualTo(new Vector4(48f, 48f, 48f, 48f)));
            var texture = sprite.texture;
            Assert.That(texture.width, Is.EqualTo(104));
            // 左上が原点（y は下向き）で、枠の本体は 88 四方、影はそれを右下へ 16 ずらした形
            Color At(int x, int y) => texture.GetPixel(x, texture.height - 1 - y);
            string Hex(int x, int y) => ColorUtility.ToHtmlStringRGB(At(x, y));

            Assert.That(Hex(44, 44), Is.EqualTo("FFFDFA"), "面");
            Assert.That(Hex(12, 44), Is.EqualTo("FFFDFA"), "枠線の内側の最初の画素は面");
            Assert.That(Hex(11, 44), Is.EqualTo("3A22A6"), "枠線は外形から 12（1920 の基準で 6px）の太さ");
            Assert.That(Hex(0, 44), Is.EqualTo("3A22A6"));
            Assert.That(Hex(44, 11), Is.EqualTo("3A22A6"), "上の枠線");

            Assert.That(Hex(96, 44), Is.EqualTo("3A22A6"), "右に影");
            Assert.That(At(96, 44).a, Is.EqualTo(1f));
            Assert.That(Hex(44, 96), Is.EqualTo("3A22A6"), "下に影");
            Assert.That(At(44, 96).a, Is.EqualTo(1f));
            Assert.That(At(96, 4).a, Is.EqualTo(0f), "右上には影が出ない");
            Assert.That(At(4, 96).a, Is.EqualTo(0f), "左下には影が出ない");
            Assert.That(At(2, 2).a, Is.LessThan(0.5f), "角は丸い");
        }

        [Test, Description("W89-02")]
        public void W89_02_客の絵は枠の内側の切り抜きの中にあり下端が内側の縁にそろう()
        {
            var frame = Frame;
            var clip = Clip;
            var body = Body.rectTransform;
            var mask = clip.GetComponent<RectMask2D>();
            Assert.That(mask != null && mask.isActiveAndEnabled, Is.True, "枠の内側を切り抜く");
            Assert.That(body.IsChildOf(clip), Is.True, "客の絵は切り抜きの中");
            Assert.That(body.parent, Is.SameAs(clip));

            // 切り抜きは、枠の内側の右寄せ（W94：左の余りに円が入る）。上と右と下は、枠の外形（影を除く）から枠線の太さだけ内側
            Assert.That(clip.sizeDelta.x, Is.EqualTo(ClipWidth).Within(0.01f), "客の絵の切り抜きの幅は変えない");
            Assert.That(clip.anchoredPosition.x + clip.sizeDelta.x, Is.EqualTo(frame.sizeDelta.x - FrameShadow - FrameBorder).Within(0.01f), "右の縁");
            Assert.That(clip.anchoredPosition.y, Is.EqualTo(-FrameBorder), "上の縁");
            Assert.That(clip.sizeDelta.y, Is.EqualTo(frame.sizeDelta.y - FrameShadow - 2f * FrameBorder).Within(0.01f), "下の縁");

            // 絵の下端が、切り抜きの下端（枠の内側の縁）にそろう。左上基準の四角で、下端 = 位置 - 高さ
            Assert.That(body.anchorMin, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(body.pivot, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(body.localScale, Is.EqualTo(Vector3.one));
            Assert.That(body.anchoredPosition.y - body.sizeDelta.y, Is.EqualTo(-clip.sizeDelta.y).Within(0.01f), "下端の一致");

            // 枠は今の客欄より大きくしない。吹き出しと札は切り抜きの外で、吹き出しは枠より手前
            var panel = (RectTransform)Frame.parent;
            Assert.That(panel.name, Is.EqualTo("CustomerPanel"));
            Assert.That(frame.sizeDelta.x, Is.LessThanOrEqualTo(panel.sizeDelta.x));
            Assert.That(frame.sizeDelta.y, Is.LessThanOrEqualTo(panel.sizeDelta.y));
            Assert.That(_hud.Reaction.transform.IsChildOf(clip), Is.False, "吹き出しは切り抜きの中に無い（枠からはみ出してよい）");
            Assert.That(_hud.Reaction.transform.IsChildOf(frame), Is.False, "吹き出しは枠の子でもない");
            Assert.That(_hud.Reaction.transform.GetSiblingIndex(), Is.GreaterThan(frame.GetSiblingIndex()), "吹き出しは枠の手前");
            Assert.That(_hud.DishTimer.transform.IsChildOf(frame), Is.True);
            Assert.That(_hud.DishTimer.transform.IsChildOf(clip), Is.False, "円と数字は切り抜きの外");
            // 今のパネルの絵と二重に出ない
            Assert.That(panel.GetComponent<Image>().enabled, Is.False);
        }

        [Test, Description("W89-03")]
        public void W89_03_どの客のどの顔でも下端がそろい枠の内側に収まる()
        {
            Close();
            var customers = UseShippedArt();
            Open(customers);
            var clip = Clip;
            var body = Body.rectTransform;
            var problems = new List<string>();
            foreach (var id in customers)
            {
                foreach (var slot in new[] { GameSlotIds.CustomerCalm(id), GameSlotIds.CustomerHappy(id), GameSlotIds.CustomerMeh(id), GameSlotIds.CustomerAngry(id) })
                {
                    var fraction = VisibleFraction(_images.GetSprite(slot));
                    if (fraction.yMin != 0f) problems.Add($"{slot}: 絵の下端に見える画素が無い（胴体の切れ目ではない）");
                    // 切り抜きの左上を原点に、y は下向き（負）。絵の見える範囲
                    var left = body.anchoredPosition.x + fraction.xMin * body.sizeDelta.x;
                    var right = body.anchoredPosition.x + fraction.xMax * body.sizeDelta.x;
                    var top = body.anchoredPosition.y - (1f - fraction.yMax) * body.sizeDelta.y;
                    var bottom = body.anchoredPosition.y - (1f - fraction.yMin) * body.sizeDelta.y;
                    if (Mathf.Abs(bottom + clip.sizeDelta.y) > 0.01f) problems.Add($"{slot}: 下端 {bottom} が内側の縁 {-clip.sizeDelta.y} とずれる");
                    if (left < 0f || right > clip.sizeDelta.x || top > 0f)
                        problems.Add($"{slot}: 見える範囲 x {left}〜{right}・上 {top} が切り抜き {clip.sizeDelta} からはみ出して切られる");
                }
            }
            Assert.That(problems, Is.Empty);
        }

        [Test, Description("W89-04")]
        public void W89_04_円は上から時計回りに減り_受け取り直後は1で半分の時間で約半分で切れる直前は0に近い()
        {
            Assert.That(Ring.type, Is.EqualTo(Image.Type.Filled));
            Assert.That(Ring.fillMethod, Is.EqualTo(Image.FillMethod.Radial360));
            Assert.That(Ring.fillOrigin, Is.EqualTo((int)Image.Origin360.Top), "上から");
            // 減った所が上から時計回りに広がるよう、残りは上から反時計回りに伸びる（Unity の fillClockwise は偽）
            Assert.That(Ring.fillClockwise, Is.False);

            _output.SetWorld(Received(1, 1800));
            Assert.That(Ring.fillAmount, Is.EqualTo(1f).Within(1e-5f), "受け取り直後");
            _output.SetWorld(Received(1, 1799));
            Assert.That(Ring.fillAmount, Is.EqualTo(1799f / 1800f).Within(1e-5f), "次の Tick");
            _output.SetWorld(Received(1, 900));
            Assert.That(Ring.fillAmount, Is.EqualTo(0.5f).Within(0.01f), "半分の時間");
            _output.SetWorld(Received(1, 1));
            Assert.That(Ring.fillAmount, Is.InRange(0f, 0.01f), "時間切れの直前");
            _output.SetWorld(Received(1, 0));
            Assert.That(Ring.fillAmount, Is.EqualTo(0f));
        }

        [Test, Description("W89-05")]
        public void W89_05_受け取る前は円だけ満タンで数字は出さず_受け取ると数字が出る()
        {
            // 1人目を待つ間（注文なし・鍋は皿を受け取っていない）
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True, "円は出ている");
            Assert.That(Ring.fillAmount, Is.EqualTo(1f));
            Assert.That(_hud.DishTimerText.gameObject.activeSelf, Is.False, "数字は出さない");

            // 注文はあるが、まだ受け取っていない
            _output.SetWorld(World(new CustomerState("1", null, 0, null), dishTicks: 1200));
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True);
            Assert.That(Ring.fillAmount, Is.EqualTo(1f));
            Assert.That(_hud.DishTimerText.gameObject.activeSelf, Is.False);

            _output.SetWorld(Received(1, 1200));
            Assert.That(_hud.DishTimerText.gameObject.activeSelf, Is.True);
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("20"));
            Assert.That(_hud.DishTimerText.font.name, Is.EqualTo("HudNumber SDF"), "共通フォント");
        }

        [TestCase(1800, "30")]
        [TestCase(1741, "30")]
        [TestCase(661, "12")]
        [TestCase(601, "11")]
        [TestCase(600, "10")]
        [TestCase(599, "10")]
        [TestCase(61, "2")]
        [TestCase(60, "1")]
        [TestCase(1, "1")]
        [TestCase(0, "0")]
        [Description("W89-06")]
        public void W89_06_数字は注文カードの秒と同じ値で端数は切り上げる(long ticks, string seconds)
        {
            _output.SetWorld(Received(1, 1800));
            _output.SetWorld(Received(1, ticks));
            Assert.That(_hud.DishTimerText.text, Is.EqualTo(seconds));
            Assert.That(_hud.DishRemainingText.text, Is.EqualTo(seconds), "注文カードの秒と同じ");
        }

        [Test, Description("W89-07")]
        public void W89_07_残り10秒以下は円と数字が赤になり次の皿で元の色に戻る()
        {
            var red = new Color32(0xE8, 0x41, 0x2B, 0xFF);
            _output.SetWorld(Received(1, 1800));
            var ringColor = Ring.color;
            var textColor = _hud.DishTimerText.color;
            Assert.That((Color32)ringColor, Is.Not.EqualTo(red));
            Assert.That((Color32)textColor, Is.Not.EqualTo(red));

            _output.SetWorld(Received(1, 660));
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("11"));
            Assert.That(Ring.color, Is.EqualTo(ringColor), "11秒はまだ元の色");
            Assert.That(_hud.DishTimerText.color, Is.EqualTo(textColor));

            _output.SetWorld(Received(1, 600));
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("10"));
            Assert.That((Color32)Ring.color, Is.EqualTo(red), "10秒で円が赤");
            Assert.That((Color32)_hud.DishTimerText.color, Is.EqualTo(red), "10秒で数字が赤");

            _output.SetWorld(Received(1, 1));
            Assert.That((Color32)Ring.color, Is.EqualTo(red), "1秒でも赤");

            // 反応を挟んで次の皿
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            _output.SetWorld(Waiting(2));
            _output.SetWorld(Received(2, 1800));
            Assert.That(Ring.color, Is.EqualTo(ringColor), "次の皿では円が元の色");
            Assert.That(_hud.DishTimerText.color, Is.EqualTo(textColor), "次の皿では数字が元の色");
            Assert.That(Ring.fillAmount, Is.EqualTo(1f).Within(1e-5f), "次の皿は満タンから");
        }

        [Test, Description("W89-08")]
        public void W89_08_客の反応が出ると円と数字が消え_次の注文まで戻らない()
        {
            _output.SetWorld(Received(1, 900));
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True);

            _output.SetWorld(Reacting(1, ReactionIds.Angry, 1f, bugs: 1, remainingTicks: 0));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "虫の混入の反応中");

            // 反応が終わっても、次の注文が来るまで戻さない（W94。W89 では満タンで戻した）
            _output.SetWorld(NoOrder(1));
            Assert.That(_hud.Reaction.activeSelf, Is.False, "前提：反応は終わっている");
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "反応が終わって次の注文まで");

            _output.SetWorld(Waiting(2));
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True, "次の注文");
            Assert.That(Ring.fillAmount, Is.EqualTo(1f));
            Assert.That(_hud.DishTimerText.gameObject.activeSelf, Is.False);
        }

        [Test, Description("W89-09")]
        public void W89_09_一時停止の間は円も数字も動かない()
        {
            _output.SetWorld(Received(1, 900));
            var fill = Ring.fillAmount;
            var text = _hud.DishTimerText.text;

            _output.SetStatus(GameStatus.Paused);
            _hud.Advance(5f);
            Assert.That(Ring.fillAmount, Is.EqualTo(fill), "値は Core の残り時間だけで決まる");
            Assert.That(_hud.DishTimerText.text, Is.EqualTo(text));
        }

        [Test, Description("W89-10")]
        public void W89_10_客の一覧が空なら空の枠も円も出さない()
        {
            Close();
            Open(Array.Empty<string>());
            Assert.That(_hud.CustomerFrameImage.gameObject.activeInHierarchy, Is.False, "待つ間の枠");
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.False, "待つ間の円");

            _output.SetWorld(Received(1, 900));
            Assert.That(_hud.CustomerFrameImage.gameObject.activeInHierarchy, Is.False, "皿を受け取った後の枠");
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.False, "皿を受け取った後の円");
            Assert.That(_hud.DishTimerText.gameObject.activeInHierarchy, Is.False);

            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            Assert.That(_hud.CustomerFrameImage.gameObject.activeInHierarchy, Is.False, "反応中の枠");
            Assert.That(_hud.Reaction.activeSelf, Is.True, "吹き出しは出る");
        }

        [UnityTest, Description("W89-11")]
        public IEnumerator W89_11_実行時に作った枠と円の絵はHUDを壊すと破棄される()
        {
            var sprites = new[] { _hud.CustomerFrameImage.sprite, _hud.DishTimerDisc.sprite, Ring.sprite };
            var textures = sprites.Select(sprite => sprite.texture).ToArray();
            Assert.That(sprites.All(sprite => sprite != null), Is.True);
            Assert.That(sprites.Distinct().Count(), Is.EqualTo(3));

            Close();
            // 壊すのは描画フレームの終わりで、OnDestroy の中で出した破棄の依頼はその次に終わる
            yield return null;
            yield return null;
            Assert.That(sprites.Where(sprite => sprite != null).Count(), Is.Zero, "Sprite");
            Assert.That(textures.Where(texture => texture != null).Count(), Is.Zero, "Texture2D");
            // TearDown が Close をもう一度呼ぶので、開き直しておく
            Open(TwoCustomers);
        }

        // ---- W94（#218）：客カードを横に広げ、残り時間の円を客の左隣に大きく出す ----

        // Canvas（3840×2160）の座標での、部品の四角
        Rect CanvasRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 a = _hud.transform.InverseTransformPoint(corners[0]);
            Vector2 b = _hud.transform.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        [UnityTest, Description("W94-01")]
        public IEnumerator W94_01_円は枠の内側の縁の中で客の左隣にあり_枠の隅に小さな円は無い()
        {
            yield return PrepareCanvas();
            var frame = CanvasRect(Frame);
            // 枠の外形（影を除く）から枠線の太さだけ内側
            var inner = Rect.MinMaxRect(frame.xMin + FrameBorder, frame.yMin + FrameShadow + FrameBorder,
                frame.xMax - FrameShadow - FrameBorder, frame.yMax - FrameBorder);
            var circle = CanvasRect((RectTransform)_hud.DishTimer.transform);
            var clip = CanvasRect(Clip);

            Assert.That(Contains(inner, circle), Is.True, $"円 {circle} が枠の内側の縁 {inner} の中に収まる");
            Assert.That(circle.xMax, Is.LessThan(clip.xMin), "円の右端が客の切り抜きの左端より左");
            Assert.That(circle.center.y, Is.EqualTo(inner.center.y).Within(0.5f), "上下の中央");
            // 円が絵（客）に重ならない。枠の隅（右上）にも居ない
            Assert.That(circle.Overlaps(clip), Is.False);
            Assert.That(circle.center.x, Is.LessThan(inner.center.x), "枠の左半分にある");
            Assert.That(Frame.sizeDelta.x, Is.GreaterThan(ClipWidth + FrameShadow + 2f * FrameBorder), "枠は客の絵より横に広い");
        }

        [Test, Description("W94-02")]
        public void W94_02_円の直径は客の絵の切り抜きの幅以上で高さ以下()
        {
            var size = ((RectTransform)_hud.DishTimer.transform).sizeDelta;
            var clip = Clip.sizeDelta;
            Assert.That(size.x, Is.EqualTo(size.y), "正円");
            Assert.That(size.x, Is.GreaterThanOrEqualTo(clip.x), "切り抜きの幅以上");
            Assert.That(size.x, Is.LessThanOrEqualTo(clip.y), "切り抜きの高さ以下");
            // 絵も同じ大きさ（拡大して粗くしない）
            Assert.That(_hud.DishTimerDisc.sprite.rect.width, Is.EqualTo(size.x));
            Assert.That(Ring.sprite.rect.width, Is.EqualTo(size.x));
        }

        [Test, Description("W94-03")]
        public void W94_03_本番で一番長い制限時間の秒数でも数字が輪の内側に収まり円の中央にある()
        {
            var data = ContentData.Read(file => Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            var longest = new GameContent(data, "normal").GetRules().Dishes.Values.Max(dish => dish.TimeLimitTicks);
            _output.SetWorld(Received(1, longest));
            var text = _hud.DishTimerText;
            Assert.That(text.text, Is.EqualTo(((longest + GameRules.TicksPerSecond - 1) / GameRules.TicksPerSecond).ToString()));
            Assert.That(text.gameObject.activeInHierarchy, Is.True);
            Assert.That(text.horizontalAlignment, Is.EqualTo(TMPro.HorizontalAlignmentOptions.Center));
            Assert.That(text.verticalAlignment, Is.EqualTo(TMPro.VerticalAlignmentOptions.Middle));
            Assert.That(text.font.name, Is.EqualTo("HudNumber SDF"));

            // 輪の内側の半径は、輪の絵から測る（円の中心から右へ、輪が濃くなる最初の画素）
            var ring = Ring.sprite.texture;
            var row = ring.height / 2;
            var innerRadius = 0f;
            for (var x = ring.width / 2; x < ring.width; x++)
            {
                if (ring.GetPixel(x, row).a <= 0.5f) continue;
                innerRadius = x - ring.width / 2f;
                break;
            }
            Assert.That(innerRadius, Is.GreaterThan(0f), "輪が見つかる");

            text.ForceMeshUpdate();
            var bounds = text.textBounds;
            var rect = text.rectTransform;
            Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one));
            // 文字の四隅のうち、中心から一番遠い所が輪の内側に入る
            var far = new Vector2(Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x)),
                Mathf.Max(Mathf.Abs(bounds.min.y), Mathf.Abs(bounds.max.y))).magnitude;
            Assert.That(far, Is.LessThan(innerRadius), $"文字の範囲 {bounds} が輪の内側（半径 {innerRadius}）に収まる");
            Assert.That(bounds.center.x, Is.EqualTo(0f).Within(8f), "左右の中央");
            Assert.That(bounds.center.y, Is.EqualTo(0f).Within(20f), "上下の中央");
            Assert.That(bounds.size.y, Is.GreaterThan(innerRadius * 0.4f), "大きめに出す");
        }

        [Test, Description("W94-04")]
        public void W94_04_納品では吹き出しが出るまで円と数字が残り_出た瞬間に消え_次の注文で満タンで出る()
        {
            _output.SetWorld(Received(1, 1800));
            _output.SetWorld(Received(1, 900));
            Assert.That(Ring.fillAmount, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("15"));

            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            Assert.That(_hud.DishTimer.activeSelf, Is.True, "納品の直後（吹き出しの前）は残る");
            Assert.That(Ring.fillAmount, Is.EqualTo(0.5f).Within(0.01f), "止めて残す");
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("15"));

            _hud.Advance(DeliveryTiming.ReactionStart - 0.01f);
            Assert.That(_hud.DishTimer.activeSelf, Is.True, "吹き出しの直前");
            Assert.That(BalloonScale(), Is.EqualTo(0f).Within(1e-4f));
            // 着地を待つ間の再通知でも消さない
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f, ticks: 59));
            Assert.That(_hud.DishTimer.activeSelf, Is.True, "再通知の後も残る");

            _hud.Advance(0.02f);
            Assert.That(BalloonScale(), Is.GreaterThan(0f), "吹き出しが出た");
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "吹き出しが出たのと同じフレームで消える");

            _hud.Advance(10f);
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "反応の間は消えたまま");
            _output.SetWorld(NoOrder(1));
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "反応が終わって次の注文まで消えたまま");

            _output.SetWorld(Waiting(2));
            Assert.That(_hud.DishTimer.activeSelf, Is.True, "次の客");
            Assert.That(Ring.fillAmount, Is.EqualTo(1f));
            Assert.That(_hud.DishTimerText.gameObject.activeSelf, Is.False, "数字なし");
        }

        [Test, Description("W94-05")]
        public void W94_05_待ちの無い反応では吹き出しと同時にすぐ消える()
        {
            _output.SetWorld(Received(1, 900));
            _output.SetWorld(Reacting(1, ReactionIds.Angry, 0f));
            _output.Publish(new DishFailed(8, "rice", default, DishFailureReason.Burn));
            Assert.That(_hud.Reaction.activeSelf, Is.True);
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "失敗");

            // 営業終了の納品も待たない
            Close();
            Open(TwoCustomers);
            _output.SetWorld(Received(1, 900));
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f, remainingTicks: 0));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "営業終了の納品");
        }

        [Test, Description("W94-06")]
        public void W94_06_客の一覧が1人だけで同じ客が続いても次の注文で満タンから出し直す()
        {
            Close();
            var one = new[] { "c1" };
            Open(one);
            Assert.That(new CustomerSequence(one, Seed).For("1"), Is.EqualTo(new CustomerSequence(one, Seed).For("2")), "前提：同じ客が続く");
            _output.SetWorld(Received(1, 1800));
            _output.SetWorld(Received(1, 900));
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f, remainingTicks: 0));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            Assert.That(_hud.DishTimer.activeSelf, Is.False);

            _output.SetWorld(Waiting(2));
            Assert.That(_hud.DishTimer.activeSelf, Is.True);
            Assert.That(Ring.fillAmount, Is.EqualTo(1f));
            Assert.That(_hud.DishTimerText.gameObject.activeSelf, Is.False);
            // 次の皿は制限時間の違う料理にする（W100：分母は料理ごとの制限時間。受け取った Tick の残りは制限時間と同じ）
            _output.SetWorld(Received(2, 1200, dishId: "tofu"));
            Assert.That(Ring.fillAmount, Is.EqualTo(1f).Within(1e-5f), "次の皿は、その料理の制限時間で満タン");
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("20"));
        }

        [Test, Description("W94-07")]
        public void W94_07_一時停止と途中からの表示でも円の出し入れが食い違わない()
        {
            _output.SetWorld(Received(1, 900));
            _output.SetWorld(Reacting(1, ReactionIds.Success, 1f));
            _output.Publish(new DeliverySucceeded(8, 100, 1f));
            _hud.Advance(0.2f);

            _output.SetStatus(GameStatus.Paused);
            _hud.Advance(5f);
            Assert.That(_hud.DishTimer.activeSelf, Is.True, "着地を待つ間に停止している");

            _output.SetStatus(GameStatus.Running);
            Assert.That(_hud.DishTimer.activeSelf, Is.True, "再開した直後");
            _hud.Advance(DeliveryTiming.ReactionStart);
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "再開して吹き出しが出た後");

            // 反応の途中で HUD を作り直す。納品の事象は届き直さない
            Close();
            Open(TwoCustomers);
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "反応の途中から表示した直後");
            _output.SetWorld(NoOrder(1));
            Assert.That(_hud.DishTimer.activeSelf, Is.False, "反応が終わって次の注文まで");
            _output.SetWorld(Waiting(2));
            Assert.That(_hud.DishTimer.activeSelf, Is.True, "次の注文");
        }

        // ---- W100（#218、事後審査 M13）：円の分母は制作データの料理の制限時間。最新の WorldState だけで同じ割合に戻る ----

        [Test, Description("W100-01")]
        public void W100_01_営業の途中でHUDを作り直しても円の割合は制限時間を分母にして戻る()
        {
            _output.SetWorld(Received(1, 1800));
            _output.SetWorld(Received(1, 600));
            Assert.That(Ring.fillAmount, Is.EqualTo(1f / 3f).Within(1e-5f), "作り直す前");

            // World は Received(1, 600) のまま作り直す
            Close();
            Open(TwoCustomers);
            Assert.That(Ring.fillAmount, Is.EqualTo(1f / 3f).Within(1e-5f), "作り直した直後も、残り÷制限時間");
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("10"), "秒の数字と食い違わない");
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True);
        }

        [Test, Description("W100-02")]
        public void W100_02_円の分母は料理ごとの制限時間で最初に見えた値ではない()
        {
            // 制限 1200 の tofu を、最初から残り 600 で見せる
            _output.SetWorld(Received(1, 600, dishId: "tofu"));
            Assert.That(Ring.fillAmount, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("10"));
            _output.SetWorld(Received(1, 300, dishId: "tofu"));
            Assert.That(Ring.fillAmount, Is.EqualTo(0.25f).Within(1e-5f));
        }

        [Test, Description("W100-03")]
        public void W100_03_制作データが無いか料理が見つからなければ残りがある間は満タンで時間切れで0になる()
        {
            Close();
            Open(TwoCustomers, withRules: false);
            Assert.DoesNotThrow(() => _output.SetWorld(Received(1, 600)));
            Assert.That(Ring.fillAmount, Is.EqualTo(1f), "制作データが無い");
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("10"));
            _output.SetWorld(Received(1, 0));
            Assert.That(Ring.fillAmount, Is.EqualTo(0f), "時間切れ");

            Close();
            Open(TwoCustomers);
            Assert.DoesNotThrow(() => _output.SetWorld(Received(1, 600, dishId: "unknown")));
            Assert.That(Ring.fillAmount, Is.EqualTo(1f), "未登録の料理");
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("10"));
        }

        // Prefab の CustomerFrame は m_IsActive: 0 で、円（DishTimer）はその子。activeSelf だけでは画面に出ているか分からない
        [Test, Description("W100-04")]
        public void W100_04_客がいるとき枠と円と数字が画面に出ている()
        {
            Assert.That(_hud.CustomerFrameImage.gameObject.activeInHierarchy, Is.True, "待つ間の枠");
            Assert.That(_hud.CustomerFrameImage.enabled, Is.True, "待つ間の枠の絵");
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True, "待つ間の円");

            _output.SetWorld(Received(1, 900));
            Assert.That(_hud.CustomerFrameImage.gameObject.activeInHierarchy, Is.True, "受け取った後の枠");
            Assert.That(_hud.CustomerFrameImage.enabled, Is.True);
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True, "受け取った後の円");
            Assert.That(Ring.gameObject.activeInHierarchy, Is.True, "受け取った後の輪");
            Assert.That(_hud.DishTimerText.gameObject.activeInHierarchy, Is.True, "受け取った後の数字");

            Close();
            Open(TwoCustomers);
            Assert.That(_hud.CustomerFrameImage.gameObject.activeInHierarchy, Is.True, "作り直した直後の枠");
            Assert.That(_hud.DishTimer.activeInHierarchy, Is.True, "作り直した直後の円");
            Assert.That(Ring.gameObject.activeInHierarchy, Is.True, "作り直した直後の輪");
            Assert.That(_hud.DishTimerText.gameObject.activeInHierarchy, Is.True, "作り直した直後の数字");
        }

        // 本番の Game Scope と同じ登録（HudViewRegistration のファクトリ）を通しても、制作データの制限時間が円の分母に届く。
        // W100-01〜04 は HudPresenter を直接 new するので、ファクトリの ResolveOrDefault<IGameRulesProvider>() を null に替えたり
        // 書き忘れたりしても落ちない。その穴をこの試験で埋める（事後審査 M13 の再審査 B1）
        [UnityTest, Description("W100-06")]
        public IEnumerator W100_06_本番の登録を通しても円の分母に料理の制限時間が届く()
        {
            // SetUp で直接組んだ HUD を片付け、シーンから消えるのを待つ（RegisterComponentInHierarchy が古い HUD を拾わないように）
            Close();
            yield return null;

            _handler = new HudHandler(_output,
                new HudUseCase(HudPresenterTests.Catalog(), new CustomerSequence(TwoCustomers, Seed)),
                new FakeGameControl(), new FakeSettingsScreen());
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _menu = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
            _scope = LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance<IHudHandler>(_handler);
                builder.RegisterInstance<IUiTextReader>(new PauseMenuTexts());
                builder.RegisterInstance<ISpriteResolver>(_images);
                builder.RegisterInstance<IAudioPlayer>(new RecordingSePlayer());
                builder.RegisterInstance(HudPresenterTests.Catalog());
                // 本番では Root の RegisterContent が GameContent を IGameRulesProvider として登録する
                builder.RegisterInstance<IGameRulesProvider>(_rules);
                builder.RegisterHudView(HudViewCheckScope.Speech(_output.Events));
            });
            yield return null;
            _presenter = _scope.Container.Resolve<HudPresenter>();

            _output.SetWorld(Received(1, 1800));
            Assert.That(Ring.fillAmount, Is.EqualTo(1f).Within(1e-5f), "受け取った Tick は満タン");
            _output.SetWorld(Received(1, 600));
            // 分母が届いていなければ（rules が null）、残りがある間は満タンの 1 のままになる
            Assert.That(Ring.fillAmount, Is.EqualTo(1f / 3f).Within(1e-5f), "残り 600 ÷ 制限 1800");
            Assert.That(_hud.DishTimerText.text, Is.EqualTo("10"));
            _output.SetWorld(Received(1, 600, dishId: "tofu"));
            Assert.That(Ring.fillAmount, Is.EqualTo(0.5f).Within(1e-5f), "料理ごとの制限時間（tofu は 1200）");
        }

        // 3840×2160 の画面に HUD を組み、Canvas の大きさと配置が決まるまで待つ（W66_36 と同じ形。描画しないカメラで測る）
        IEnumerator PrepareCanvas()
        {
            _screen = new RenderTexture(3840, 2160, 0);
            _camera = new GameObject("W94.Camera", typeof(Camera)).GetComponent<Camera>();
            // 有効なままだと yield return null の間に実際に描画し、-nographics では描画先を作れず RenderTexture.Create failed になる
            _camera.enabled = false;
            _camera.targetTexture = _screen;
            _hud.Canvas.worldCamera = _camera;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        // customerNumber 番目の客の注文があり、反応はなく、鍋は皿を受け取っていない
        static WorldState NoOrder(int customerNumber) =>
            new WorldState(GameStatus.Running, new GameStatistics(100, 0, 0, null, 0), 6000,
                new PotState(new Vec2(6, 3), false, 25f), default, default, new CustomerState(customerNumber.ToString(), null, 0, null),
                Array.Empty<HazardState>());

        // 本番の制作データが割り当てている絵を使う。本番の客の一覧を返す
        string[] UseShippedArt()
        {
            var data = ContentData.Read(file => Resources.Load<TextAsset>(Path.GetFileNameWithoutExtension(file)).bytes);
            var catalog = new GameContent(data, "normal").Catalog;
            var slots = catalog.Slots;
            var ids = catalog.Customers.SelectMany(id => new[]
            {
                GameSlotIds.CustomerCalm(id), GameSlotIds.CustomerHappy(id), GameSlotIds.CustomerMeh(id), GameSlotIds.CustomerAngry(id)
            }).Concat(new[]
            {
                GameSlotIds.Balloon, GameSlotIds.Bug, GameSlotIds.ReactionGreat, GameSlotIds.ReactionGood,
                GameSlotIds.ReactionMeh, GameSlotIds.ReactionAngry
            });
            foreach (var id in ids)
            {
                var sprite = Resources.Load<Sprite>("art/" + Path.ChangeExtension(slots[id].Image, null));
                Assert.That(sprite != null, Is.True, id);
                _images.Use(id, sprite);
            }
            return catalog.Customers.ToArray();
        }

        Image Body => _hud.CustomerBodyImage;

        float BalloonScale() => _hud.Reaction.transform.localScale.x;

        static string Customer(int number) => new CustomerSequence(TwoCustomers, Seed).For(number.ToString());

        void AssertFace(string slotId, string when)
        {
            Assert.That(Body.isActiveAndEnabled, Is.True, when + "：客が出ている");
            Assert.That(Body.sprite, Is.SameAs(_images.GetSprite(slotId)), $"{when}：{slotId} の絵（実際は {Body.sprite.name}）");
        }

        // 絵ごとに1回だけ求める（絵に対する、見える画素の範囲の割合。左下が原点）
        readonly Dictionary<Sprite, Rect> _visibleFractions = new Dictionary<Sprite, Rect>();

        // 取り込んだ絵は読み取り不可なので、PNG のファイルを読んで測る。アルファが 0.05 以下の画素は余白とする
        Rect VisibleFraction(Sprite sprite)
        {
            if (_visibleFractions.TryGetValue(sprite, out var cached)) return cached;
            var file = Path.Combine(Directory.GetParent(Application.dataPath).FullName, AssetDatabase.GetAssetPath(sprite));
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(texture.LoadImage(File.ReadAllBytes(file)), Is.True, file);
                var pixels = texture.GetPixels32();
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                for (var y = 0; y < texture.height; y++)
                    for (var x = 0; x < texture.width; x++)
                    {
                        if (pixels[y * texture.width + x].a / 255f <= 0.05f) continue;
                        minX = Mathf.Min(minX, x);
                        maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                Assert.That(maxX, Is.GreaterThanOrEqualTo(0), file + " に見える画素がある");
                var fraction = Rect.MinMaxRect(minX / (float)texture.width, minY / (float)texture.height,
                    (maxX + 1) / (float)texture.width, (maxY + 1) / (float)texture.height);
                _visibleFractions.Add(sprite, fraction);
                return fraction;
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        // 絵の見える範囲を、HUD の座標（3840×2160）で返す
        Rect VisibleRect(Image image)
        {
            var rect = image.rectTransform;
            var local = rect.rect;
            var size = image.sprite.rect.size;
            if (image.preserveAspect)
            {
                // Image と同じく、絵の縦横比を保って四角の中に収め、余りは pivot で分ける
                var fitted = size * Mathf.Min(local.width / size.x, local.height / size.y);
                local = new Rect(local.position + Vector2.Scale(local.size - fitted, rect.pivot), fitted);
            }
            var fraction = VisibleFraction(image.sprite);
            var visible = new Rect(local.position + Vector2.Scale(fraction.position, local.size), Vector2.Scale(fraction.size, local.size));
            Vector2 a = _hud.transform.InverseTransformPoint(rect.TransformPoint(visible.min));
            Vector2 b = _hud.transform.InverseTransformPoint(rect.TransformPoint(visible.max));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
            Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        static bool Contains(Rect outer, Rect inner)
        {
            const float tolerance = 0.5f; // 座標の変換の丸め
            return inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance &&
                   inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;
        }

        // customerNumber 番目の客が注文を待っている
        static WorldState Waiting(int customerNumber) => World(new CustomerState(customerNumber.ToString(), null, 0, null));

        static WorldState Reacting(int customerNumber, string reactionId, float quality, int bugs = 0, long ticks = 60,
            long remainingTicks = 6000) =>
            World(new CustomerState(customerNumber.ToString(), reactionId, ticks, quality), bugs, remainingTicks);

        // received が真なら、鍋が皿を受け取っている（皿の残り時間 dishTicks を出す）
        static WorldState World(CustomerState customer, int bugs = 0, long remainingTicks = 6000, bool received = false,
            long dishTicks = 1800, string dishId = "rice")
        {
            var steps = new[] { new StepState("fry", HeatLevel.High, 0f) };
            var order = new OrderState(dishId, "fry", 0f, 120f, 160f, dishTicks, 0, 1, true, 0m, bugs, 0f, 0, steps, false);
            return new WorldState(GameStatus.Running, new GameStatistics(100, 0, 0, null, 0), remainingTicks,
                new PotState(new Vec2(6, 3), received, 25f), default, order, customer, Array.Empty<HazardState>());
        }

        // customerNumber 番目の客の皿を受け取った後。皿の残り時間は dishTicks
        static WorldState Received(int customerNumber, long dishTicks, string dishId = "rice") =>
            World(new CustomerState(customerNumber.ToString(), null, 0, null), received: true, dishTicks: dishTicks,
                dishId: dishId);

        // 制作データの代役。料理の制限時間は rice が 1800 Tick（30 秒）、tofu が 1200 Tick（20 秒）。毎回同じものを返す
        sealed class FakeRules : IGameRulesProvider
        {
            readonly GameRules _rules = new GameRules(6000, "normal", 12f, 6f, 0f, 0f, 0f, 0f, 0f,
                new[] { Dish("rice", 1800), Dish("tofu", 1200) }, Array.Empty<FlameStageRule>(), 0, 0f, 0f, 0m, 0, default);

            public GameRules GetRules() => _rules;

            static DishRule Dish(string id, long timeLimitTicks) =>
                new DishRule(id, 100, timeLimitTicks, new[] { new StepRule("fry", 60, 120f, 160f) });
        }

        // IGameOutput の代役。Core と同じく、World を先に替え、その後で事象を流す
        sealed class FakeGameOutput : IGameOutput, IDisposable
        {
            readonly ReactiveProperty<WorldState> _world;
            readonly ReactiveProperty<GameStatus> _status = new ReactiveProperty<GameStatus>(GameStatus.Running);
            readonly Subject<GameEvent> _events = new Subject<GameEvent>();

            public FakeGameOutput(WorldState initial) => _world = new ReactiveProperty<WorldState>(initial);

            public ReadOnlyReactiveProperty<WorldState> World => _world;
            public ReadOnlyReactiveProperty<GameStatus> Status => _status;
            public Observable<GameEvent> Events => _events;

            public void SetWorld(WorldState world) => _world.Value = world;
            public void SetStatus(GameStatus status) => _status.Value = status;
            public void Publish(GameEvent gameEvent) => _events.OnNext(gameEvent);

            public void Dispose()
            {
                _events.Dispose();
                _world.Dispose();
                _status.Dispose();
            }
        }

        sealed class FakeGameControl : IGameControl
        {
            public void Request(ControlRequest request) { }
            public void Exit() { }
        }

        sealed class FakeSettingsScreen : ISettingsScreen
        {
            readonly ReactiveProperty<bool> _isOpen = new ReactiveProperty<bool>(false);
            public void Open() => _isOpen.Value = true;
            public ReadOnlyReactiveProperty<bool> IsOpen => _isOpen;
        }
    }
}
#endif
