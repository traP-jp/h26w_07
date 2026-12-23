#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure.Content;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using HeatLevel = Hackathon26Win07.Game.Core.HeatLevel;

namespace Hackathon26Win07.Tests.PlayMode
{
    // W48：HUD と停止メニューの絵の受け渡しと、バー・つまみ・工程の行の形。View は実 Prefab から作る。
    public sealed class HudArtTests
    {
        const float Tolerance = 1e-4f;

        HudPresenterTests.StubHudHandler _handler;
        StubSprites _images;
        HudView _hud;
        PauseMenuView _menu;
        HudPresenter _hudPresenter;
        PauseMenuPresenter _menuPresenter;

        [SetUp]
        public void SetUp()
        {
            _handler = new HudPresenterTests.StubHudHandler(HudPresenterTests.Display());
            _images = new StubSprites();
            // 中身と帯は、スロットの画像そのもの（帯は9スライスの上下の端も）が読めたときだけ出るので、本番の絵を渡す
            _images.Use(GameSlotIds.ThermometerLiquid, LoadArt(HudPresenterTests.LiquidImage));
            _images.Use(GameSlotIds.ThermometerMark, LoadArt(HudPresenterTests.MarkImage));
            // しまを流すには、中身の絵（しまの周期を切り出せる大きさ）が要る
            _images.Use(GameSlotIds.GaugeFill, LoadArt(GaugeFillImage));
            _hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            _menu = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
            _hudPresenter = CreateHudPresenter(HudPresenterTests.Catalog());
            _menuPresenter = new PauseMenuPresenter(_handler, _menu, new PauseMenuTexts(), _images, new RecordingSePlayer());
            _hudPresenter.Initialize();
            _menuPresenter.Initialize();
        }

        HudPresenter CreateHudPresenter(PresentationCatalog catalog, ISpriteResolver images = null) => new HudPresenter(
            _handler, _hud, HudViewCheckScope.Speech(_handler.Events), images ?? _images, new PauseMenuTexts(),
            new ReactionSlots(HudPresenterTests.Rules()), catalog);

        // 画像の有無は起動時に決まるので、Presenter を作り直して見る
        void Restart(PresentationCatalog catalog, ISpriteResolver images = null)
        {
            _hudPresenter.Dispose();
            _hudPresenter = CreateHudPresenter(catalog, images);
            _hudPresenter.Initialize();
            Canvas.ForceUpdateCanvases();
        }

        static Sprite LoadArt(string image)
        {
            var sprite = Resources.Load<Sprite>("art/" + System.IO.Path.ChangeExtension(image, null));
            Assert.That(sprite != null, Is.True, image);
            return sprite;
        }

        [TearDown]
        public void TearDown()
        {
            _hudPresenter.Dispose();
            _menuPresenter.Dispose();
            Object.Destroy(_hud.gameObject);
            Object.Destroy(_menu.gameObject);
            _handler.Dispose();
            _images.Dispose();
        }

        const string GaugeFillImage = "ui/gauge_fill_kurabe_mock.png";
        const string Large = "MenuCard/Rows/Row0/Large";
        const string Small = "MenuCard/Rows/Row1/Small";
        const string LargeGauge = Large + "/BarArea/Bar";
        const string SmallGauge = Small + "/BarArea/Bar";
        const string GaugeContent = "/FillArea/Mask/Content";
        const string Fill = "Thermometer/Scale/TemperatureFill";
        const string Band = "Thermometer/Scale/TargetBand";

        [TestCase(GameSlotIds.PanelScore, "ScorePanel")]
        [TestCase(GameSlotIds.LabelTime, "ScorePanel/TimeLabel")]
        [TestCase(GameSlotIds.LabelScore, "ScorePanel/ScoreLabel")]
        [TestCase(GameSlotIds.Thermometer, "Thermometer")]
        [TestCase(GameSlotIds.ThermometerBracket, Band + "/Bracket")]
        [TestCase(GameSlotIds.ThermometerLiquid, Fill + "/Liquid")]
        [TestCase(GameSlotIds.ThermometerMark, Band + "/Mark")]
        [TestCase(GameSlotIds.BalloonWide, "Face/SpeechBubble")]
        [TestCase(GameSlotIds.Knob, "PowerGauge/Base")]
        [TestCase(GameSlotIds.KnobLit, "PowerGauge/Lit")]
        [TestCase(GameSlotIds.KnobGripSide, "PowerGauge/GripSide")]
        [TestCase(GameSlotIds.KnobGrip, "PowerGauge/Grip")]
        [TestCase(GameSlotIds.Chill, "PowerGauge/WeakenedMark/ChillIcon")]
        [TestCase(GameSlotIds.MenuCard, "MenuCard")]
        [TestCase(GameSlotIds.StepRow, Large)]
        [TestCase(GameSlotIds.GaugeFrame, LargeGauge + "/Frame")]
        [TestCase(GameSlotIds.GaugeFill, LargeGauge + GaugeContent + "/Fill")]
        [TestCase(GameSlotIds.GaugeFillDone, LargeGauge + GaugeContent + "/FillDone")]
        [TestCase(GameSlotIds.Smoke, LargeGauge + "/Smoke")]
        [TestCase(GameSlotIds.StepRowDone, Small)]
        [TestCase(GameSlotIds.GaugeSmallFrame, SmallGauge + "/Frame")]
        [TestCase(GameSlotIds.GaugeSmallFillDone, SmallGauge + GaugeContent + "/Fill")]
        [TestCase(GameSlotIds.GaugeSmallFillDone, SmallGauge + GaugeContent + "/FillDone")]
        [TestCase(GameSlotIds.Check, Small + "/Check")]
        [TestCase(GameSlotIds.Star, Small + "/Check/Star")]
        [TestCase(GameSlotIds.PanelCustomer, "CustomerPanel")]
        [TestCase(GameSlotIds.Balloon, "CustomerPanel/Reaction/Balloon")]
        public void W48_HUDの絵はスロットごとに決まった場所へ入る(string slotId, string path)
        {
            // 行は型から複製されるので、2行のカードを出してから見る
            Show(Row(0.5f, true), Row(0f, false));
            var target = _hud.transform.Find(path);
            Assert.That(target != null, Is.True, path);
            var image = target.GetComponent<Image>();
            Assert.That(image.sprite, Is.SameAs(_images.GetSprite(slotId)), path);
            Assert.That(image.color, Is.EqualTo(Color.white), "絵を色で染めない");
        }

        [Test]
        public void 高温でも液面の手前に適温帯と現在温度の線が残る()
        {
            _handler.HudValue.Value = HudPresenterTests.Display(temperature: 180f, band: true, bandMin: 70f, bandMax: 90f);
            var band = _hud.TargetBand;
            var marker = _hud.TemperatureMarker;
            Assert.That(band.GetSiblingIndex(), Is.GreaterThan(Part(Fill).GetSiblingIndex()));
            Assert.That(marker.GetSiblingIndex(), Is.GreaterThan(band.GetSiblingIndex()));
            Assert.That(marker.rect.width, Is.GreaterThan(band.rect.width));
        }

        [Test]
        public void W48_完成の光はバーの枠と同じ絵を使う()
        {
            // 光は色を付けて使うので、色が白の条件とは分けて絵だけを見る
            Show(DishCookState.Completed, Row(1f, true));
            var glow = _hud.transform.Find(LargeGauge + "/Glow").GetComponent<Image>();
            Assert.That(glow.gameObject.activeInHierarchy, Is.True);
            Assert.That(glow.sprite, Is.SameAs(_images.GetSprite(GameSlotIds.GaugeFrame)));
        }

        // ---- 停止メニュー（W74・W84、#218）：Figma「停止メニュー v3」（pause-v3） ----
        // Figma と dump は 1920×1080。Canvas は 3840×2160 なので、長さと文字の大きさはすべて2倍

        const int ButtonWidth = 1184;
        const int ButtonShadowRoom = 20;
        static readonly Color32 PauseInk = new Color32(0x3A, 0x22, 0xA6, 255);

        // 停止メニューの絵は、画像ファイルを使わず View が実行時に作る。読むのは、作られた絵の画素だけ
        sealed class Raster
        {
            readonly Color32[] _pixels;
            public int Width { get; }
            public int Height { get; }

            public Raster(Sprite sprite)
            {
                Assert.That(sprite != null, Is.True, "絵がある");
                var texture = sprite.texture;
                Width = texture.width;
                Height = texture.height;
                _pixels = texture.GetPixels32();
            }

            // 上の端から数えた行
            public Color32 At(int x, int rowFromTop) => _pixels[(Height - 1 - rowFromTop) * Width + x];
        }

        static void AssertColor(Color32 actual, Color32 expected, string label, int tolerance = 2)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(tolerance), label + " R");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(tolerance), label + " G");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(tolerance), label + " B");
        }

        static Color32 Hex(string rgb) => new Color32(
            System.Convert.ToByte(rgb.Substring(0, 2), 16), System.Convert.ToByte(rgb.Substring(2, 2), 16),
            System.Convert.ToByte(rgb.Substring(4, 2), 16), 255);

        static Color32 Mix(Color32 from, Color32 to, float t) => new Color32(
            (byte)Mathf.RoundToInt(Mathf.Lerp(from.r, to.r, t)), (byte)Mathf.RoundToInt(Mathf.Lerp(from.g, to.g, t)),
            (byte)Mathf.RoundToInt(Mathf.Lerp(from.b, to.b, t)), 255);

        [Test, Category("W84")]
        public void W84_停止メニューの暗幕とパネルと帯とボタンの大きさと位置はFigma_v3の値の2倍()
        {
            var dim = _menu.transform.Find("Panel").GetComponent<Image>();
            Assert.That(dim.color, Is.EqualTo(new Color(0f, 0f, 0f, 0.6f)), "暗幕は黒 60%");
            Assert.That(dim.raycastTarget, Is.True, "後ろの画面を押させない");

            // パネル (425,231) 1070×651。中心は画面の中心より 16.5 下（Canvas では 33 下）
            var box = (RectTransform)_menu.transform.Find("Panel/Box");
            Assert.That(box.anchorMin, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(box.anchorMax, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(box.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(box.sizeDelta, Is.EqualTo(new Vector2(2140f, 1302f)));
            Assert.That(box.anchoredPosition, Is.EqualTo(new Vector2(0f, -33f)));
            Assert.That(box.GetComponent<Graphic>() == null, Is.True, "面は枠の絵（Frame）が持つ");

            // 見出しの帯 (431,237) 1058×116。パネルの枠の内側（枠 6 の内側）にぴったり入る
            var band = (RectTransform)box.Find("Header");
            Assert.That(band != null, Is.True, "見出しの帯がある");
            Assert.That(band.anchorMin, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(band.anchorMax, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(band.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(band.sizeDelta, Is.EqualTo(new Vector2(2116f, 232f)));
            Assert.That(band.anchoredPosition, Is.EqualTo(new Vector2(0f, 523f)));
            Assert.That(FigmaRect(box, band).left, Is.EqualTo(431f).Within(0.01f), "帯");
            Assert.That(FigmaRect(box, band).top, Is.EqualTo(237f).Within(0.01f), "帯");

            // ボタン x664、y409/559/708、592×106・592×105・592×107（高さの端数は dump のまま）
            var expected = new[]
            {
                (button: _menu.SettingsButton, top: 409f, height: 212f),
                (button: _menu.ExitButton, top: 559f, height: 210f),
                (button: _menu.ResumeButton, top: 708f, height: 214f)
            };
            foreach (var (button, top, height) in expected)
            {
                var rect = (RectTransform)button.transform;
                Assert.That(rect.parent, Is.SameAs(box), button.name);
                Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0.5f, 0.5f)), button.name);
                Assert.That(rect.anchorMax, Is.EqualTo(new Vector2(0.5f, 0.5f)), button.name);
                Assert.That(rect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), button.name);
                Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(ButtonWidth, height)), button.name);
                var figma = FigmaRect(box, rect);
                Assert.That(figma.left, Is.EqualTo(664f).Within(0.01f), button.name);
                Assert.That(figma.top, Is.EqualTo(top).Within(0.01f), button.name);
            }
        }

        // 箱（Box）の中の部品を、画面の左上を原点にした Figma の座標（1920×1080）へ戻して、図の値と見比べる
        static (float left, float top) FigmaRect(RectTransform box, RectTransform part)
        {
            float left = (3840f / 2f + box.anchoredPosition.x + part.anchoredPosition.x - part.sizeDelta.x / 2f) / 2f;
            float top = (2160f / 2f - (box.anchoredPosition.y + part.anchoredPosition.y + part.sizeDelta.y / 2f)) / 2f;
            return (left, top);
        }

        [Test, Category("W84")]
        public void W84_停止メニューには見出しの帯があり_上から設定_タイトルへ戻る_再開の順に並ぶ()
        {
            var box = _menu.transform.Find("Panel/Box");
            Assert.That(Enumerable.Range(0, box.childCount).Select(i => box.GetChild(i).name),
                Is.EqualTo(new[] { "Frame", "Header", "SettingsButton", "ExitButton", "ResumeButton" }),
                "枠の絵・見出しの帯・ボタン3つ。見た目の並びと子の順が同じ");
            Assert.That(_menu.GetComponentsInChildren<TMP_Text>(true), Has.Length.EqualTo(4), "文字は見出しとボタン3つ");

            float Y(Button button) => ((RectTransform)button.transform).anchoredPosition.y;
            Assert.That(Y(_menu.SettingsButton), Is.GreaterThan(Y(_menu.ExitButton)));
            Assert.That(Y(_menu.ExitButton), Is.GreaterThan(Y(_menu.ResumeButton)));
            Assert.That(_menu.SettingsButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("設定"));
            Assert.That(_menu.ExitButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("タイトルへ戻る"));
            Assert.That(_menu.ResumeButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("再開"));
        }

        [Test, Category("W84")]
        public void W84_見出しの帯は紫で上の角だけ丸く_白い見出しが中央に出て_入力は受け取らない()
        {
            var band = _menu.transform.Find("Panel/Box/Header");
            var image = band.GetComponent<Image>();
            Assert.That(image.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(image.raycastTarget, Is.False, "帯は入力を受け取らない");
            Assert.That(image.color, Is.EqualTo(Color.white), "絵を色で染めない");

            // 絵は #6564BD。上の左右の角だけ半径 44 で丸く、下の角は四角
            Assert.That(image.sprite.border, Is.EqualTo(new Vector4(44f, 44f, 44f, 44f)));
            var raster = new Raster(image.sprite);
            AssertColor(raster.At(raster.Width / 2, raster.Height / 2), Hex("6564BD"), "帯の面");
            Assert.That(raster.At(raster.Width / 2, raster.Height / 2).a, Is.EqualTo(255));
            Assert.That(raster.At(0, 0).a, Is.Zero, "左上の角は丸く欠ける");
            Assert.That(raster.At(raster.Width - 1, 0).a, Is.Zero, "右上の角は丸く欠ける");
            Assert.That(raster.At(0, raster.Height - 1).a, Is.EqualTo(255), "左下の角は四角");
            Assert.That(raster.At(raster.Width - 1, raster.Height - 1).a, Is.EqualTo(255), "右下の角は四角");
            AssertColor(raster.At(raster.Width - 1, raster.Height - 1), Hex("6564BD"), "下の角も同じ色");

            // 見出しは帯の真ん中。白、Pop SDF、縁取りなし、自動縮小なし。文言は ui.pause から来る
            var label = band.GetComponentInChildren<TMP_Text>();
            Assert.That(label.text, Is.EqualTo("ゲームを中断中"));
            Assert.That(label.raycastTarget, Is.False, "見出しの文字は入力を受け取らない");
            Assert.That(label.font.name, Is.EqualTo("Pop SDF"));
            Assert.That(label.fontSize, Is.EqualTo(80f));
            Assert.That(label.characterSpacing, Is.EqualTo(12f));
            Assert.That(label.enableAutoSizing, Is.False);
            Assert.That(ColorUtility.ToHtmlStringRGB(label.color), Is.EqualTo("FFFFFF"));
            Assert.That(label.horizontalAlignment, Is.EqualTo(HorizontalAlignmentOptions.Center));
            Assert.That(label.verticalAlignment, Is.EqualTo(VerticalAlignmentOptions.Middle));
            var outlineWidth = Shader.PropertyToID("_OutlineWidth");
            Assert.That(label.fontSharedMaterial.GetFloat(outlineWidth), Is.Zero, "見出しに縁取りは付けない");
            // 描いた幅は、Figma の文字の横幅（約 314）の2倍に近い。非表示の文字はメッシュを作らないので、開いてから測る
            _menu.SetVisible(true);
            Canvas.ForceUpdateCanvases();
            label.ForceMeshUpdate();
            Assert.That(label.textInfo.lineCount, Is.EqualTo(1));
            Assert.That(label.textBounds.size.x, Is.EqualTo(628f).Within(80f));
            Assert.That(label.textBounds.size.x, Is.LessThan(image.rectTransform.rect.width));
        }

        // 見出しの文言は契約の定数 ui.pause で読む。ほかの文言を取り違えない
        sealed class RecordingTexts : IUiTextReader
        {
            public readonly List<string> Keys = new List<string>();

            public string GetText(string key)
            {
                Keys.Add(key);
                return key;
            }
        }

        [Test, Category("W84")]
        public void W84_見出しの文言はGameUiTextKeysのPauseで読む()
        {
            var texts = new RecordingTexts();
            var view = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
            var presenter = new PauseMenuPresenter(_handler, view, texts, _images, new RecordingSePlayer());
            try
            {
                presenter.Initialize();
                Assert.That(texts.Keys, Is.EquivalentTo(new[]
                {
                    GameUiTextKeys.Pause, GameUiTextKeys.Resume, CommonUiTextKeys.Settings, GameUiTextKeys.ReturnToTitle
                }));
                var band = view.transform.Find("Panel/Box/Header").GetComponentInChildren<TMP_Text>();
                Assert.That(band.text, Is.EqualTo(GameUiTextKeys.Pause));
                Assert.That(view.ResumeButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(GameUiTextKeys.Resume));
                Assert.That(view.SettingsButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(CommonUiTextKeys.Settings));
                Assert.That(view.ExitButton.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(GameUiTextKeys.ReturnToTitle));
            }
            finally
            {
                presenter.Dispose();
                Object.Destroy(view.gameObject);
            }
        }

        [Test, Category("W74")]
        public void W74_パネルの絵は白い面と枠と右下の影を持ち_9分割で伸びる()
        {
            var frame = (RectTransform)_menu.transform.Find("Panel/Box/Frame");
            var image = frame.GetComponent<Image>();
            Assert.That(image.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(image.raycastTarget, Is.False, "影と枠は入力を受け取らない");
            Assert.That(image.color, Is.EqualTo(Color.white));
            // 影（右・下へ 10 → 20）の分だけ、箱の右と下へはみ出す
            Assert.That(frame.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(frame.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(frame.offsetMin, Is.EqualTo(new Vector2(0f, -20f)));
            Assert.That(frame.offsetMax, Is.EqualTo(new Vector2(20f, 0f)));

            // 角丸 28 → 56 と影 20 が、角の切り分けの中に収まる（影の角が伸びる部分にかからない）
            Assert.That(image.sprite.border, Is.EqualTo(new Vector4(76f, 76f, 76f, 76f)));
            Assert.That(image.sprite.pixelsPerUnit, Is.EqualTo(100f), "Canvas の 100 と同じなので1画素が1");
            var raster = new Raster(image.sprite);
            Assert.That((raster.Width, raster.Height), Is.EqualTo((160, 160)));
            // パネルは左上の 140×140。外の角は丸く欠ける
            Assert.That(raster.At(0, 0).a, Is.Zero, "左上の角");
            Assert.That(raster.At(139, 0).a, Is.Zero, "右上の角");
            Assert.That(raster.At(0, 139).a, Is.Zero, "左下の角");
            AssertColor(raster.At(80, 5), PauseInk, "上の枠");
            AssertColor(raster.At(135, 80), PauseInk, "右の枠");
            AssertColor(raster.At(80, 60), Hex("FFFFFF"), "面は白");
            Assert.That(raster.At(80, 60).a, Is.EqualTo(255));
            // 影は右下へ 20 ずれた同じ形。枠と同じ色で、ぼかさない
            AssertColor(raster.At(150, 100), PauseInk, "右の影");
            Assert.That(raster.At(150, 100).a, Is.EqualTo(255));
            AssertColor(raster.At(80, 150), PauseInk, "下の影");
            Assert.That(raster.At(80, 150).a, Is.EqualTo(255));
            Assert.That(raster.At(150, 10).a, Is.Zero, "影は上へははみ出さない");
            Assert.That(raster.At(5, 150).a, Is.Zero, "影は左へははみ出さない");
        }

        // 横のグラデーションと斜めの縞は9分割で伸ばすと崩れるので、ボタンの絵は実際の大きさで作る。
        // 値は Figma v3 の2倍。枠は 14（Figma の 7）。影は右下へ (shadow, shadow)。絵は右と下へ 20 ずつの置き場を含む
        [TestCase(Look.Normal, "FFCA96", "F99BB3", 0.14f, 16)]
        [TestCase(Look.Selected, "FFD8A8", "FF9EB8", 0.20f, 20)]
        [TestCase(Look.Pressed, "F0B57D", "E8829C", 0.14f, 4)]
        public void W84_ボタンの絵は状態ごとに面_縞_枠_影が替わる(Look look, string left, string right, float stripe, int shadow)
        {
            foreach (var button in new[] { _menu.ResumeButton, _menu.SettingsButton, _menu.ExitButton })
            {
                int height = Mathf.RoundToInt(((RectTransform)button.transform).rect.height);
                var raster = new Raster(SpriteOf(button, look));
                var label = $"{button.name} {look}";
                Assert.That((raster.Width, raster.Height), Is.EqualTo((ButtonWidth + ButtonShadowRoom, height + ButtonShadowRoom)), label);

                // 面は左から右へ横のグラデーション（本体の幅 1184 で計算する）。縦の中心の行で、縞の間の画素（x=97）を見る
                int middle = height / 2;
                Color32 FaceAt(float x) => Mix(Hex(left), Hex(right), (x + 0.5f) / ButtonWidth);
                AssertColor(raster.At(97, middle), FaceAt(97), label + " 面");
                Assert.That(raster.At(97, middle).a, Is.EqualTo(255), label);
                AssertColor(raster.At(ButtonWidth - 150, middle), FaceAt(ButtonWidth - 150), label + " 右寄りの面（本体の幅で計算）");

                // 縞：幅 52、間隔 96、角度 38°、長さ 560、11本。縞の中心は色が白へ寄り、縞の間は面のまま、12本目は無い。
                // 縞 0 は左の丸い端の外に出てしまうので、縦の中心の行で見える縞 1〜10 を見る
                for (var i = 1; i <= 10; i++)
                {
                    int x = StripeX(i, 26f);
                    AssertColor(raster.At(x, middle), Mix(FaceAt(x), Hex("FFFFFF"), stripe), $"{label} 縞 {i}");
                }
                for (var i = 1; i <= 9; i++)
                {
                    int x = StripeX(i, 52f + (96f * Mathf.Cos(StripeAngle) - 52f) / 2f);
                    AssertColor(raster.At(x, middle), FaceAt(x), $"{label} 縞 {i} と {i + 1} の間");
                }
                int twelfth = StripeX(11, 26f);
                AssertColor(raster.At(twelfth, middle), FaceAt(twelfth), label + " 12本目の縞は無い");

                // 枠は #3A22A6、内側へ 14
                AssertColor(raster.At(1, middle), PauseInk, label + " 枠（左端）");
                AssertColor(raster.At(11, middle), PauseInk, label + " 枠の内側の端");
                Assert.That(Distance(raster.At(18, middle), PauseInk), Is.GreaterThan(30), label + " 枠より内側は面");

                // 影は右下へ (shadow, shadow)。枠と同じ #3A22A6 で、ぼかさない
                int center = ButtonWidth / 2;
                AssertColor(raster.At(center, height + shadow / 2), PauseInk, label + " 下の影");
                Assert.That(raster.At(center, height + shadow / 2).a, Is.EqualTo(255), label + " 下の影");
                AssertColor(raster.At(ButtonWidth + shadow / 2, middle + shadow), PauseInk, label + " 右の影");
                Assert.That(raster.At(ButtonWidth + shadow / 2, middle + shadow).a, Is.EqualTo(255), label + " 右の影");
                // 影の長さが置き場いっぱい（20）のときは、影の外側の画素が絵の中に無い
                if (shadow + 2 < ButtonShadowRoom)
                {
                    Assert.That(raster.At(center, height + shadow + 2).a, Is.Zero, label + " 影の下");
                    Assert.That(raster.At(ButtonWidth + shadow + 2, middle + shadow).a, Is.Zero, label + " 影の右");
                }
                // 左と上には影が出ない：本体の外の、影より手前の画素は透明
                Assert.That(raster.At(5, height + shadow / 2).a, Is.Zero, label + " 影は左の丸みの外へ出ない");
                Assert.That(raster.At(ButtonWidth + shadow / 2, shadow / 2).a, Is.Zero, label + " 影は上へはみ出さない");
                Assert.That(raster.At(center, 0).a, Is.EqualTo(255), label + " 上の端は本体の枠");

                AssertCapsule(raster, height, label, shadow > 0);
            }
        }

        // 縞 i のなかの、ボタンの縦の中心の行にある点の x。across は縞の幅の向きの位置（0〜52）。
        // 縞は、原点（ボタンの左端から 128、縦の中心より 266 上）から i×96 右の角を軸に 38° 回してある（dump のとおり）。
        // 中心の行は、角から見て真下へ 266 なので、長さの向きの位置 along は (266 − across×sin) ÷ cos で決まる
        const float StripeAngle = 38f * Mathf.Deg2Rad;

        static int StripeX(int index, float across)
        {
            float along = (266f - across * Mathf.Sin(StripeAngle)) / Mathf.Cos(StripeAngle);
            float x = 128f + index * 96f + across * Mathf.Cos(StripeAngle) - along * Mathf.Sin(StripeAngle);
            return Mathf.FloorToInt(x);
        }

        [Test, Category("W84")]
        public void W84_無効のボタンは薄い紫の面と細い枠で_影も縞も無い()
        {
            foreach (var button in new[] { _menu.ResumeButton, _menu.SettingsButton, _menu.ExitButton })
            {
                int height = Mathf.RoundToInt(((RectTransform)button.transform).rect.height);
                var raster = new Raster(SpriteOf(button, Look.Disabled));
                var label = button.name;
                Assert.That((raster.Width, raster.Height), Is.EqualTo((ButtonWidth + ButtonShadowRoom, height + ButtonShadowRoom)), label);
                foreach (var x in new[] { 20, 70, 300, 600, 900, 1100 })
                    AssertColor(raster.At(x, height / 2), Hex("EAE7F4"), $"{label} 面 x={x}");
                Assert.That(StripeEdges(raster, height / 2), Is.Zero, label + " 縞なし");
                AssertColor(raster.At(1, height / 2), Hex("A19BC4"), label + " 枠");
                AssertColor(raster.At(7, height / 2), Hex("A19BC4"), label + " 枠（5 → 10 の内側）");
                AssertColor(raster.At(14, height / 2), Hex("EAE7F4"), label + " 枠の内側");
                for (var row = height; row < height + ButtonShadowRoom; row++)
                    Assert.That(raster.At(ButtonWidth / 2, row).a, Is.Zero, $"{label} 影なし 行 {row}");
                for (var x = ButtonWidth; x < ButtonWidth + ButtonShadowRoom; x++)
                    Assert.That(raster.At(x, height / 2 + 10).a, Is.Zero, $"{label} 影なし 列 {x}");
                AssertCapsule(raster, height, label, false);
            }
        }

        // 角の半径 = 高さ ÷ 2（両端が半円）。円の 45° の方向で、半径の外 2 は透明、内 2 は枠で埋まる
        // 影は右下へずれるので、右上の角の外側は影が近く、影があるときは「内」だけを見る
        static void AssertCapsule(Raster raster, int height, string label, bool hasShadow)
        {
            float r = height / 2f;
            foreach (var (distance, opaque) in new[] { (r + 2f, false), (r - 2f, true) })
            {
                float offset = distance * Mathf.Sqrt(0.5f);
                int x = Mathf.FloorToInt(r - offset);
                int row = Mathf.FloorToInt(r - offset);
                Assert.That(raster.At(x, row).a, opaque ? Is.EqualTo(255) : Is.Zero, $"{label} 左上の角 半径 {distance}");
                if (opaque || !hasShadow)
                    Assert.That(raster.At(ButtonWidth - 1 - x, row).a, opaque ? Is.EqualTo(255) : Is.Zero, $"{label} 右上の角 半径 {distance}");
            }
            Assert.That(raster.At(0, 0).a, Is.Zero, label + " 角は丸く欠ける");
        }

        static float Distance(Color32 a, Color32 b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        // 縞の境目の数。横のグラデーションは 1 画素に 0.1 も変わらないので、隣との差が 3 以上なら縞の端
        static int StripeEdges(Raster raster, int row)
        {
            int edges = 0;
            for (var x = 150; x < 1030; x++)
                if (Mathf.Abs(raster.At(x + 1, row).g - raster.At(x, row).g) >= 3) edges++;
            return edges;
        }

        public enum Look { Normal, Selected, Pressed, Disabled }

        // 見え方は uGUI の SpriteSwap に任せる。通常は Image の絵、ほかは SpriteState
        static Sprite SpriteOf(Button button, Look look)
        {
            var states = button.spriteState;
            switch (look)
            {
                case Look.Normal: return button.image.sprite;
                case Look.Selected:
                    Assert.That(states.selectedSprite, Is.SameAs(states.highlightedSprite), button.name + " 選択中とホバーは同じ絵");
                    return states.selectedSprite;
                case Look.Pressed: return states.pressedSprite;
                default: return states.disabledSprite;
            }
        }

        [Test, Category("W74")]
        public void W74_ボタンは4つの状態の絵を持ち_SpriteSwapで替わる()
        {
            foreach (var button in new[] { _menu.ResumeButton, _menu.SettingsButton, _menu.ExitButton })
            {
                Assert.That(button.transition, Is.EqualTo(Selectable.Transition.SpriteSwap), button.name);
                Assert.That(button.targetGraphic, Is.SameAs(button.image), button.name);
                Assert.That(button.image.name, Is.EqualTo("Art"), button.name);
                Assert.That(button.image.color, Is.EqualTo(Color.white), button.name + " 絵を色で染めない");
                var sprites = new[] { SpriteOf(button, Look.Normal), SpriteOf(button, Look.Selected), SpriteOf(button, Look.Pressed),
                    SpriteOf(button, Look.Disabled) };
                Assert.That(sprites, Has.All.Not.Null, button.name);
                Assert.That(sprites.Distinct().Count(), Is.EqualTo(4), button.name + " 4つの状態は別の絵");
                Assert.That(sprites.Select(sprite => sprite.pixelsPerUnit), Has.All.EqualTo(100f), button.name);
            }
        }

        [Test, Category("W84")]
        public void W84_当たり判定はカプセル本体だけで_帯_影_縞_文字は入力を受け取らない()
        {
            foreach (var button in new[] { _menu.ResumeButton, _menu.SettingsButton, _menu.ExitButton })
            {
                var hit = button.GetComponent<Image>();
                Assert.That(hit != null && hit.raycastTarget, Is.True, button.name + " 当たりは本体の透明な面");
                Assert.That(hit.color.a, Is.Zero, button.name);
                var rect = (RectTransform)button.transform;

                // 絵は本体より右と下へ影の分だけはみ出す。はみ出した所は当たりにならない
                var art = (RectTransform)button.image.transform;
                Assert.That(art.parent, Is.SameAs(rect), button.name);
                Assert.That(art.anchorMin, Is.EqualTo(Vector2.zero), button.name);
                Assert.That(art.anchorMax, Is.EqualTo(Vector2.one), button.name);
                Assert.That(art.offsetMin, Is.EqualTo(new Vector2(0f, -ButtonShadowRoom)), button.name);
                Assert.That(art.offsetMax, Is.EqualTo(new Vector2(ButtonShadowRoom, 0f)), button.name);
                Assert.That(button.image.raycastTarget, Is.False, button.name + " の絵");
                Assert.That(art.GetSiblingIndex(), Is.Zero, "絵は文字の下");

                var text = button.GetComponentInChildren<TMP_Text>();
                Assert.That(text.raycastTarget, Is.False, button.name + " の文字");
                // 文字はカプセルの中央に置く
                var textRect = text.rectTransform;
                Assert.That(textRect.anchorMin, Is.EqualTo(Vector2.zero));
                Assert.That(textRect.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(textRect.offsetMin, Is.EqualTo(Vector2.zero));
                Assert.That(textRect.offsetMax, Is.EqualTo(Vector2.zero));
            }
            Assert.That(_menu.transform.Find("Panel/Box/Frame").GetComponent<Graphic>().raycastTarget, Is.False);
            Assert.That(_menu.transform.Find("Panel/Box/Header").GetComponent<Graphic>().raycastTarget, Is.False, "見出しの帯");
            Assert.That(_menu.transform.Find("Panel/Box/Header").GetComponentInChildren<TMP_Text>().raycastTarget, Is.False, "見出しの文字");
            var raycasting = _menu.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.raycastTarget)
                .Select(graphic => graphic.name);
            Assert.That(raycasting, Is.EquivalentTo(new[] { "Panel", "ResumeButton", "SettingsButton", "ExitButton" }));
        }

        // 縁取りは、Canvas で外側へ 6。Pop SDF はサンプリング 60・余白 6 なので、TMP の値は 6÷72×60÷(2×6)≒0.417。
        // ただし太字の分（_WeightBold 0.75 ÷ 4 = 0.1875）と、字を太らせる分（同じ値）と合わせて 1 を超えると TMP が全体を縮めるので、
        // 切れない最大 (1 − 0.1875) ÷ 2 = 0.40625（Canvas で約 5.85）に抑える
        const float OutlineWidthLimit = 0.40625f;

        [UnityTest, Category("W84")]
        public IEnumerator W84_ボタンの文字はPop_SDFで色は3A22A6_FFFAF1の縁取りが付き_使えない間は薄くなる()
        {
            var outlineWidth = Shader.PropertyToID("_OutlineWidth");
            var faceDilate = Shader.PropertyToID("_FaceDilate");
            var outlineColor = Shader.PropertyToID("_OutlineColor");
            var faceColor = Shader.PropertyToID("_FaceColor");
            var underlayDilate = Shader.PropertyToID("_UnderlayDilate");
            var underlayColor = Shader.PropertyToID("_UnderlayColor");
            var buttons = new[] { _menu.SettingsButton, _menu.ExitButton, _menu.ResumeButton };
            var materials = new List<Material>();
            foreach (var button in buttons)
            {
                var text = button.GetComponentInChildren<TMP_Text>();
                Assert.That(text.font.name, Is.EqualTo("Pop SDF"), button.name);
                var material = text.fontSharedMaterial;
                materials.Add(material);
                Assert.That(AssetDatabase.Contains(material), Is.False, button.name + " 材質は実行時の複製で、共通フォントの材質ではない");
                Assert.That(material.IsKeywordEnabled("OUTLINE_ON"), Is.True, button.name);
                Assert.That(ColorUtility.ToHtmlStringRGB(material.GetColor(outlineColor)), Is.EqualTo("FFFAF1"), button.name + " 縁取りの色");
                Assert.That(material.GetFloat(outlineWidth), Is.EqualTo(OutlineWidthLimit).Within(1e-4f), button.name + " 縁取りの太さ");
                Assert.That(material.GetFloat(faceDilate), Is.EqualTo(material.GetFloat(outlineWidth)).Within(1e-6f),
                    button.name + " 字を同じだけ太らせて、縁取りを外側だけに出す（字の本体は細らない）");
                Assert.That(ColorUtility.ToHtmlStringRGB(material.GetColor(faceColor)), Is.EqualTo("FFFFFF"), button.name + " 字の色は文字の色で決める");
                // 影は付けない。共通の縁取りの材質と同じキーワードの組（OUTLINE_ON と UNDERLAY_ON）にして、影の色は透明
                Assert.That(material.IsKeywordEnabled("UNDERLAY_ON"), Is.True, button.name + " 書き出しで残るシェーダーの組み合わせにそろえる");
                Assert.That(material.GetColor(underlayColor).a, Is.Zero, button.name + " 影は透明");
                Assert.That(material.GetFloat(underlayDilate), Is.Zero, button.name + " 影");
                Assert.That(text.fontSize, Is.EqualTo(72f), button.name + " Figma の 36 の2倍");
                Assert.That(ColorUtility.ToHtmlStringRGB(text.color), Is.EqualTo("3A22A6"), button.name);
                Assert.That(text.GetComponents<Shadow>(), Is.Empty, button.name);

                // 共通フォントの材質（Font Asset のもの）は変わらない
                Assert.That(text.font.material.GetFloat(outlineWidth), Is.Zero, button.name + " 共通の材質に縁取りを足さない");
                Assert.That(text.font.material.IsKeywordEnabled("OUTLINE_ON"), Is.False, button.name);
            }
            Assert.That(materials.Distinct().Count(), Is.EqualTo(1), "3つのボタンの文字で1つの材質を共有する");

            // 見出しは縁取りなしの共通の材質のまま
            var heading = _menu.transform.Find("Panel/Box/Header").GetComponentInChildren<TMP_Text>();
            Assert.That(AssetDatabase.GetAssetPath(heading.fontSharedMaterial), Is.EqualTo("Assets/Fonts/Pop SDF.asset"));
            Assert.That(heading.fontSharedMaterial, Is.Not.SameAs(materials[0]));

            // 設定を開いている間はボタンが使えない。Figma の無効（文字 #918BB5）にそろえる
            _menu.SetVisible(true);
            _menu.SetInteractable(false);
            yield return null;
            foreach (var button in buttons)
                Assert.That(ColorUtility.ToHtmlStringRGB(button.GetComponentInChildren<TMP_Text>().color), Is.EqualTo("918BB5"),
                    button.name + " 使えない間の文字");
            _menu.SetInteractable(true);
            yield return null;
            foreach (var button in buttons)
                Assert.That(ColorUtility.ToHtmlStringRGB(button.GetComponentInChildren<TMP_Text>().color), Is.EqualTo("3A22A6"), button.name);
        }

        [UnityTest, Category("W84")]
        public IEnumerator W84_縁取りの文字は余白が材質に合い_字は切れずに1行で枠に収まる()
        {
            _menu.SetVisible(true);
            Canvas.ForceUpdateCanvases();
            foreach (var button in new[] { _menu.SettingsButton, _menu.ExitButton, _menu.ResumeButton })
            {
                var label = button.GetComponentInChildren<TMP_Text>();
                label.ForceMeshUpdate();
                yield return null;
                // 縁取りの分、メッシュの余白は共通の材質より広がる。文字が持つ余白（TMP の m_padding）も、材質に合わせて計算し直してある
                var field = typeof(TMP_Text).GetField("m_padding", BindingFlags.NonPublic | BindingFlags.Instance);
                if (field == null) Assert.Inconclusive("TMP_Text.m_padding が読めない（TMP の版が変わった）");
                var padding = (float)field.GetValue(label);
                var basePadding = ShaderUtilities.GetPadding(label.font.material, false, false);
                var outlinePadding = ShaderUtilities.GetPadding(label.fontSharedMaterial, false, false);
                Assert.That(outlinePadding, Is.GreaterThan(basePadding), button.name + " 縁取りの分だけ広い");
                Assert.That(padding, Is.EqualTo(outlinePadding).Within(1e-3f), button.name + " 文字の余白を材質に合わせて計算し直した");
                Assert.That(label.textInfo.lineCount, Is.EqualTo(1), button.name);
                Assert.That(label.textBounds.size.x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), button.name);
            }
        }

        [UnityTest, Category("W84")]
        public IEnumerator W84_作った絵と縁取りの材質は作り直すと消え_Viewの破棄でも消える_共有の絵は触らない()
        {
            var view = HudPresenterTests.Instantiate<PauseMenuView>(HudPresenterTests.PauseMenuPrefabPath);
            view.ShowArtwork();
            Material LabelMaterial() => view.ExitButton.GetComponentInChildren<TMP_Text>().fontSharedMaterial;
            Sprite[] Sprites() => new[]
                {
                    view.transform.Find("Panel/Box/Frame").GetComponent<Image>().sprite,
                    view.transform.Find("Panel/Box/Header").GetComponent<Image>().sprite
                }
                .Concat(new[] { view.ResumeButton, view.SettingsButton, view.ExitButton }.SelectMany(button => new[]
                {
                    button.image.sprite, button.spriteState.selectedSprite, button.spriteState.pressedSprite,
                    button.spriteState.disabledSprite
                })).ToArray();

            var first = Sprites();
            Assert.That(first, Has.All.Not.Null);
            Assert.That(first.Distinct().Count(), Is.EqualTo(first.Length), "1つずつ別の絵");
            var firstTextures = first.Select(sprite => sprite.texture).ToArray();
            var firstMaterial = LabelMaterial();
            Assert.That(firstMaterial != null && !AssetDatabase.Contains(firstMaterial), Is.True, "縁取りの材質は View が作った複製");

            view.ShowArtwork();
            yield return null;
            Assert.That(first.Select(sprite => sprite == null), Has.All.True, "作り直すと前の絵は消える");
            Assert.That(firstTextures.Select(texture => texture == null), Has.All.True, "絵の元の Texture も消える");
            Assert.That(firstMaterial == null, Is.True, "作り直すと前の縁取りの材質も消える");

            var second = Sprites();
            Assert.That(second, Has.All.Not.Null);
            var secondTextures = second.Select(sprite => sprite.texture).ToArray();
            var secondMaterial = LabelMaterial();
            Assert.That(secondMaterial != null && secondMaterial != firstMaterial, Is.True, "新しい材質に付け替わる");
            foreach (var button in new[] { view.SettingsButton, view.ExitButton, view.ResumeButton })
                Assert.That(button.GetComponentInChildren<TMP_Text>().fontSharedMaterial, Is.SameAs(secondMaterial), button.name);
            var shared = view.ExitButton.GetComponentInChildren<TMP_Text>().font.material;
            Object.Destroy(view.gameObject);
            yield return null;
            Assert.That(second.Select(sprite => sprite == null), Has.All.True, "View の破棄で絵が消える");
            Assert.That(secondTextures.Select(texture => texture == null), Has.All.True, "Texture も消える");
            Assert.That(secondMaterial == null, Is.True, "View の破棄で縁取りの材質も消える");
            Assert.That(shared != null, Is.True, "共通フォントの材質は消さない");
        }

        [TestCase(50f, 0.25f)]
        [TestCase(-30f, 0f)]
        [TestCase(999f, 1f)]
        public void W48_温度計の中身は目印と同じ高さまで上がり_端で止まる(float temperature, float expected)
        {
            // 目盛りは 0〜200
            _handler.HudValue.Value = HudPresenterTests.Display(temperature: temperature);

            var fill = (RectTransform)_hud.transform.Find("Thermometer/Scale/TemperatureFill");
            Assert.That(fill.anchorMin.y, Is.EqualTo(0f), "下の端は動かない");
            Assert.That(fill.anchorMax.y, Is.EqualTo(expected).Within(Tolerance));
            Assert.That(Corners(fill)[1].y, Is.EqualTo(_hud.TemperatureMarker.position.y).Within(0.01f));
        }

        // ---- 画像の無い任意の部品 ----

        // 画像の無いスロットは GetSprite がダミーの四角を返すので、部品のほうを隠す
        [TestCase(GameSlotIds.KnobGripSide, "PowerGauge/GripSide")]
        [TestCase(GameSlotIds.ThermometerBracket, Band + "/Bracket")]
        [TestCase(GameSlotIds.ThermometerLiquid, Fill + "/Liquid")]
        [TestCase(GameSlotIds.ThermometerMark, Band + "/Mark")]
        public void W48_画像の無い任意の部品は何も出さず_有れば出す(string slotId, string path)
        {
            var image = Part(path).GetComponent<Image>();
            foreach (var hasImage in new[] { true, false, true })
            {
                Restart(hasImage ? HudPresenterTests.Catalog() : HudPresenterTests.Catalog(slotId));
                Assert.That(image.enabled, Is.EqualTo(hasImage), $"{path}、画像あり {hasImage}");
                if (hasImage) Assert.That(image.sprite, Is.SameAs(_images.GetSprite(slotId)), path);
                else Assert.That(image.sprite == null, Is.True, path);
            }
        }

        [Test]
        public void W48_中身と帯の絵が無いときは単色で温度と適温の範囲を出す()
        {
            _handler.HudValue.Value = HudPresenterTests.Display(temperature: 50f, band: true, bandMin: 60f, bandMax: 120f);
            var plain = new[] { Fill + "/Left", Fill + "/Right", Band }.Select(path => Part(path).GetComponent<Image>()).ToArray();

            Restart(HudPresenterTests.Catalog(GameSlotIds.ThermometerLiquid, GameSlotIds.ThermometerMark));
            foreach (var image in plain)
            {
                Assert.That(image.enabled && image.gameObject.activeInHierarchy, Is.True, image.name);
                Assert.That(image.rectTransform.rect.width * image.rectTransform.rect.height, Is.Positive, image.name);
            }
            Assert.That(Corners(Part(Fill))[1].y, Is.EqualTo(_hud.TemperatureMarker.position.y).Within(0.01f));

            Restart(HudPresenterTests.Catalog());
            Assert.That(plain.Where(image => image.enabled).Select(image => image.name), Is.Empty, "絵と単色を重ねない");
        }

        // パスは書いてあるのにファイルが無いと、本番の GetSprite は不透明なダミーの四角を返す。
        // 中身と帯の絵は透明な余白を含む大きな枠に置くので、ダミーを出すと管や適温の範囲を覆う。単色の表示に戻す
        // 単色に戻すときは、スロット ID とパスを警告に出し、画像が足りないことに気付けるようにする
        [TestCase(HudPresenterTests.LiquidImage, HudPresenterTests.MarkImage, true, true, TestName = "W48_中身と帯の画像が読めれば絵を出す")]
        [TestCase("ui/UI_Thermometer_Liquid.png", "ui/UI_Thermometer_Mark.png", true, true, TestName = "W48_中身と帯の画像は大文字小文字が違っても読めれば絵を出す")]
        [TestCase("ui/missing_liquid.png", "ui/missing_mark.png", false, false, TestName = "W48_中身と帯の画像のファイルが無いときはダミーで覆わず単色に戻す")]
        [TestCase(HudPresenterTests.LiquidImage, HudPresenterTests.LiquidImage, true, false, TestName = "W48_帯の画像に9スライスの上下の端が無いときは単色に戻す")]
        public void W48_中身と帯は画像そのものが読めたときだけ出す(string liquidImage, string markImage, bool liquidShown, bool markShown)
        {
            if (!liquidShown) ExpectFallbackWarning(GameSlotIds.ThermometerLiquid, liquidImage, "ファイル名と合いません");
            if (!markShown)
                ExpectFallbackWarning(GameSlotIds.ThermometerMark, markImage, liquidShown ? "9スライス" : "ファイル名と合いません");

            // 本番の制作データと本番の ISpriteResolver（ファイルが無ければダミーを作る）で確かめる
            var production = new GameContent(ReadContent(), "normal").Catalog;
            var slots = production.Slots.ToDictionary(pair => pair.Key, pair => pair.Value);
            slots[GameSlotIds.ThermometerLiquid] = WithImage(slots[GameSlotIds.ThermometerLiquid], liquidImage);
            slots[GameSlotIds.ThermometerMark] = WithImage(slots[GameSlotIds.ThermometerMark], markImage);
            var catalog = new PresentationCatalog(production.Stage, production.Rules, slots, production.Names,
                production.UiTexts, production.Lines, production.BugBurnThreshold);
            using var scope = VContainer.Unity.LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance(catalog);
                builder.RegisterPresentationServices();
            });
            var images = scope.Container.Resolve<ISpriteResolver>();
            _handler.HudValue.Value = HudPresenterTests.Display(temperature: 50f, band: true, bandMin: 60f, bandMax: 120f);
            Restart(catalog, images);

            var liquid = Part(Fill + "/Liquid").GetComponent<Image>();
            var mark = Part(Band + "/Mark").GetComponent<Image>();
            Assert.That(liquid.enabled, Is.EqualTo(liquidShown), "中身の絵");
            Assert.That(mark.enabled, Is.EqualTo(markShown), "帯の絵");
            if (liquidShown) Assert.That(liquid.sprite, Is.SameAs(images.GetSprite(GameSlotIds.ThermometerLiquid)));
            else Assert.That(liquid.sprite == null, Is.True, "ダミーを入れたままにしない");
            if (markShown) Assert.That(mark.sprite, Is.SameAs(images.GetSprite(GameSlotIds.ThermometerMark)));
            else Assert.That(mark.sprite == null, Is.True, "ダミーを入れたままにしない");
            foreach (var path in new[] { Fill + "/Left", Fill + "/Right" })
                Assert.That(Part(path).GetComponent<Image>().enabled, Is.EqualTo(!liquidShown), path);
            Assert.That(Part(Band).GetComponent<Image>().enabled, Is.EqualTo(!markShown), "単色の帯");
            // どちらで出しても、温度と適温の範囲は読める
            Assert.That(Corners(Part(Fill))[1].y, Is.EqualTo(_hud.TemperatureMarker.position.y).Within(0.01f));
            Assert.That(Part(Band).rect.height, Is.Positive);
            LogAssert.NoUnexpectedReceived();
        }

        static void ExpectFallbackWarning(string slotId, string image, string reason) => LogAssert.Expect(LogType.Warning,
            new System.Text.RegularExpressions.Regex(System.Text.RegularExpressions.Regex.Escape(slotId) + ".*" +
                System.Text.RegularExpressions.Regex.Escape(image) + ".*単色.*" + reason));

        static SlotVisual WithImage(SlotVisual slot, string image) => new SlotVisual(image, slot.Scale, slot.Pivot,
            slot.Order, slot.Elevation, slot.Shadow, slot.DummyWidthPx, slot.DummyHeightPx);

        // ---- 温度計と顔 ----

        // 原画の px（左上が原点）。縮尺 s は部品の幅から求める
        const float CanvasWidth = 432f, CanvasHeight = 1198f, MarkTop = 199f, MarkBottomMargin = 806f, MarkLines = 27f;
        const float OutlineWidth = 471f, OutlineHeight = 1237f, BulbX = 228.5f, BulbY = 994f, BulbDiameter = 320f;

        [Test]
        public void W48_温度を変えても中身の絵は動かず_見える高さだけが変わる()
        {
            var fill = Part(Fill);
            var liquid = Part(Fill + "/Liquid");
            Assert.That(fill.GetComponent<RectMask2D>().isActiveAndEnabled, Is.True);
            Assert.That(liquid.rect.width / liquid.rect.height, Is.EqualTo(CanvasWidth / CanvasHeight).Within(0.1).Percent);
            Vector3[] expected = null;
            var tops = new List<float>();
            foreach (var temperature in new[] { 0f, 50f, 100f, 200f, 999f })
            {
                _handler.HudValue.Value = HudPresenterTests.Display(temperature: temperature);
                Canvas.ForceUpdateCanvases();
                var corners = Corners(liquid);
                expected ??= corners;
                for (var i = 0; i < 4; i++)
                    Assert.That(Vector3.Distance(corners[i], expected[i]), Is.LessThan(0.01f), $"{temperature}℃ で絵が動かない");
                tops.Add(Corners(fill)[1].y);
            }
            Assert.That(tops.Take(4), Is.Ordered.Ascending.And.Unique, "見える高さは温度で変わる");
        }

        [Test]
        public void W48_適温の帯の線は範囲の上下端に合い_どの工程でもつぶれない()
        {
            var content = new GameContent(ReadContent(), "normal");
            var min = content.Catalog.Rules.ThermometerMinTemp;
            var max = content.Catalog.Rules.ThermometerMaxTemp;
            var image = Part(Band + "/Mark").GetComponent<Image>();
            Assert.That(image.type, Is.EqualTo(Image.Type.Sliced));
            var mark = image.rectTransform;
            var localScale = mark.rect.width / CanvasWidth;
            float scale = LocalRect(mark, (RectTransform)_hud.transform).width / CanvasWidth;
            Assert.That(image.pixelsPerUnitMultiplier * localScale, Is.EqualTo(1f).Within(0.01f), "上下の線を幅と同じ縮尺で描く");

            var measured = 0;
            foreach (var dish in content.GetRules().Dishes.Values)
            foreach (var step in dish.Steps)
            {
                var label = $"{dish.Id}.{step.Id}";
                AssertBandEdges((step.MinTemperature - min) / (max - min), (step.MaxTemperature - min) / (max - min), label);
                Assert.That(image.enabled, Is.True, label + " は線のある絵で出す");
                Assert.That(LocalRect(Part(Band), (RectTransform)_hud.transform).height, Is.GreaterThanOrEqualTo(MarkLines * scale), label + " の線がつぶれない高さ");
                measured++;
            }
            Assert.That(measured, Is.Positive);
        }

        // 9スライスの上下の端（透明な余白と線）より帯が低いと、Unity は端を縮めて描き、線が範囲からずれる。
        // そのときは単色の帯（範囲そのものの大きさ）に切り替え、広がれば絵に戻す
        [TestCase(70f / 250f, 75f / 250f, false, TestName = "W48_狭い適温の帯_0から250の目盛りで70から75は単色で上下端を保つ")]
        [TestCase(0.3f, 0.3f, false, TestName = "W48_狭い適温の帯_幅0は単色で上下端を保つ")]
        [TestCase(0.3f, 0.35f, true, TestName = "W48_狭い適温の帯_端が収まる高さなら線のある絵で出す")]
        public void W48_狭い適温の帯も上下端が範囲に合う(float low, float high, bool markShown)
        {
            var mark = Part(Band + "/Mark").GetComponent<Image>();
            var plain = Part(Band).GetComponent<Image>();
            AssertBandEdges(low, high, "狭い帯");
            Assert.That(mark.enabled, Is.EqualTo(markShown), "線のある絵");
            Assert.That(plain.enabled, Is.EqualTo(!markShown), "単色の帯");

            AssertBandEdges(0.3f, 0.6f, "広げた帯");
            Assert.That(mark.enabled && !plain.enabled, Is.True, "広がれば絵に戻す");
        }

        // 境目は、9スライスの上下の端（端の px ÷ (pixelsPerUnit × pixelsPerUnitMultiplier)）が Mark に収まる帯の高さ。
        // Mark は帯より、上下の透明な余白の分（sizeDelta.y）だけ高い。境目のすぐ下は単色、すぐ上は線のある絵で出す
        [TestCase(-0.5f, false, TestName = "W48_狭い適温の帯_端が収まる境目のすぐ下は単色で出す")]
        [TestCase(0.5f, true, TestName = "W48_狭い適温の帯_端が収まる境目のすぐ上は線のある絵で出す")]
        public void W48_狭い適温の帯は端が収まる境目で絵に切り替わる(float offset, bool markShown)
        {
            var mark = Part(Band + "/Mark");
            var image = mark.GetComponent<Image>();
            var plain = Part(Band).GetComponent<Image>();
            var border = image.sprite.border;
            var threshold = (border.y + border.w) / (image.pixelsPerUnit * image.pixelsPerUnitMultiplier) - mark.sizeDelta.y;
            // (820 + 213) ÷ 1.3812 − 727.6
            Assert.That(threshold, Is.EqualTo(20.3f).Within(0.1f), "境目の帯の高さ");

            const float low = 0.3f;
            var high = low + (threshold + offset) / Part("Thermometer/Scale").rect.height;
            AssertBandEdges(low, high, "境目の近くの帯");
            Assert.That(Part(Band).rect.height, Is.EqualTo(threshold + offset).Within(0.01f), "帯の高さ");
            Assert.That(image.enabled, Is.EqualTo(markShown), "線のある絵");
            Assert.That(plain.enabled, Is.EqualTo(!markShown), "単色の帯");
        }

        // 目印は帯より手前で高さ10。0〜250 の目盛りの 70〜75℃（高さ約10）のまん中に今の温度があっても、
        // 帯の上下端まで見える所が残り、目印も管の両脇に残ること
        [Test]
        public void W48_狭い適温の帯と今の温度の目印が同時に見える()
        {
            _hud.ShowTemperature(72.5f / 250f, "73");
            AssertBandEdges(70f / 250f, 75f / 250f, "70〜75℃");
            var hud = (RectTransform)_hud.transform;
            var band = LocalRect(Part(Band), hud);
            var covers = _hud.TemperatureMarker.GetComponentsInChildren<Graphic>()
                .Where(graphic => graphic.isActiveAndEnabled).Select(graphic => LocalRect(graphic.rectTransform, hud)).ToArray();

            // 帯を縦の列に分け、目印が重ならない列（上下端まで見える列）の幅を足す
            const float step = 0.5f;
            float clear = 0f, left = 0f, right = 0f;
            for (var x = band.xMin + step / 2f; x < band.xMax; x += step)
            {
                var covered = covers.Any(cover => cover.xMin <= x && x <= cover.xMax && cover.yMax > band.yMin && cover.yMin < band.yMax);
                if (!covered) clear += step;
                else if (x < band.center.x) left += step;
                else right += step;
            }
            Assert.That(clear, Is.GreaterThanOrEqualTo(band.width * 0.35f), "帯の見えている幅");
            Assert.That(Mathf.Min(left, right), Is.GreaterThanOrEqualTo(band.width * 0.2f), "目印は両脇に残る");
            foreach (var cover in covers)
                Assert.That(cover.center.y, Is.EqualTo(LocalRect(_hud.TemperatureMarker, hud).center.y).Within(0.01f), "目印は今の温度の高さ");
        }

        // 見えている帯（絵か単色）の上下端が、0〜1 の範囲を管の目盛りに置いた位置に合うこと
        void AssertBandEdges(float low, float high, string label)
        {
            _hud.ShowTargetBand(low, high);
            Canvas.ForceUpdateCanvases();
            var hud = (RectTransform)_hud.transform;
            var scaleRect = LocalRect(Part("Thermometer/Scale"), hud);
            var bandRect = LocalRect(Part(Band), hud);
            Assert.That(bandRect.yMin, Is.EqualTo(scaleRect.yMin + low * scaleRect.height).Within(0.5f), label + " の範囲の下端");
            Assert.That(bandRect.yMax, Is.EqualTo(scaleRect.yMin + high * scaleRect.height).Within(0.5f), label + " の範囲の上端");

            var mark = Part(Band + "/Mark");
            var image = mark.GetComponent<Image>();
            var plain = Part(Band).GetComponent<Image>();
            Assert.That(image.enabled ^ plain.enabled, Is.True, label + " は絵か単色のどちらか一方で出す");
            if (!image.enabled) return; // 単色の帯は範囲そのものの大きさ

            // 端を縮めずに描ける高さで、線が範囲の上下端にある
            var border = image.sprite.border;
            var unitsPerPixel = 1f / (image.pixelsPerUnit * image.pixelsPerUnitMultiplier);
            Assert.That(mark.rect.height, Is.GreaterThanOrEqualTo((border.y + border.w) * unitsPerPixel - 0.01f), label + " の9スライスの端が収まる");
            var scale = LocalRect(mark, hud).width / CanvasWidth;
            var markRect = LocalRect(mark, hud);
            Assert.That(markRect.yMax - MarkTop * scale, Is.EqualTo(bandRect.yMax).Within(0.5f), label + " の上の線");
            Assert.That(markRect.yMin + MarkBottomMargin * scale, Is.EqualTo(bandRect.yMin).Within(0.5f), label + " の下の線");
        }

        [Test]
        public void W48_顔は液だまりの白い丸の中に収まる()
        {
            var thermometer = Part("Thermometer");
            var hud = (RectTransform)_hud.transform;
            var outline = LocalRect(thermometer, hud);
            var face = LocalRect((RectTransform)_hud.FaceImage.transform, hud);
            Assert.That(outline.width / outline.height, Is.EqualTo(OutlineWidth / OutlineHeight).Within(0.2).Percent);
            var scale = outline.width / OutlineWidth;
            var bulb = new Vector2(outline.xMin + BulbX * scale, outline.yMax - BulbY * scale);
            Assert.That(Vector2.Distance(face.center, bulb), Is.LessThan(1f));
            Assert.That(Mathf.Max(face.width, face.height), Is.LessThanOrEqualTo(BulbDiameter * scale));
            Assert.That(_hud.FaceImage.preserveAspect, Is.True);
        }

        [Test]
        public void W48_残り時間と得点の札はUI文言から出す()
        {
            Assert.That(_hud.TimeLabelText.text, Is.EqualTo("残り時間"));
            Assert.That(_hud.ScoreLabelText.text, Is.EqualTo("得点"));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPresenterTests.HudPrefabPath).GetComponent<HudView>();
            Assert.That(prefab.TimeLabelText.text, Is.Empty, "文言は Prefab に保存しない");
            Assert.That(prefab.ScoreLabelText.text, Is.Empty);
        }

        [TestCase(0f, -135f)]
        [TestCase(0.5f, 0f)]
        [TestCase(1f, 135f)]
        public void W48_握りは0で左下_半分で真上_1で右下を向き_2枚が同じ角度で回る(float power, float expected)
        {
            _handler.HudValue.Value = HudPresenterTests.Display(setPower: power, effectivePower: 0.3f);

            Assert.That(_hud.Knob.GripAngle, Is.EqualTo(expected).Within(0.01f));
            var grip = (RectTransform)_hud.Knob.transform.Find("Grip");
            var side = (RectTransform)_hud.Knob.transform.Find("GripSide");
            foreach (var part in new[] { grip, side })
                Assert.That(Mathf.DeltaAngle(part.localEulerAngles.z, -expected), Is.EqualTo(0f).Within(0.01f), part.name + " は時計回り");
            // 側面は、握りの厚みの分だけ下にずれた軸で回る
            var center = ((RectTransform)_hud.Knob.transform).rect.center;
            Assert.That((Vector2)grip.localPosition - center, Is.EqualTo(Vector2.zero).Using(Near));
            Assert.That((Vector2)side.localPosition - center, Is.EqualTo(new Vector2(0f, -26.4f)).Using(Near));
        }

        static readonly System.Comparison<Vector2> Near = (a, b) => Vector2.Distance(a, b) < 0.01f ? 0 : 1;

        [TestCase(0f, 0, 0f)]
        [TestCase(0.01f, 0, 0.29f)]
        [TestCase(0.249f, 0, 0.29f)]
        [TestCase(0.25f, 1, 0.47f)]
        [TestCase(0.499f, 1, 0.47f)]
        [TestCase(0.50f, 2, 0.68f)]
        [TestCase(0.749f, 2, 0.68f)]
        [TestCase(0.75f, 3, 1f)]
        [TestCase(1f, 3, 1f)]
        [TestCase(0.40f, 2, 0.68f)] // 制作データで境目を変えても公開段階に従う
        public void W48_炎は消灯と実効火力の四段階を塊で示す(float power, int stage, float expected)
        {
            _handler.HudValue.Value = HudPresenterTests.Display(setPower: 1f, effectivePower: power, flameStage: stage);

            var flame = _hud.Knob.transform.Find("Lit").GetComponent<Image>();
            Assert.That(flame.type, Is.EqualTo(Image.Type.Filled));
            Assert.That(flame.fillMethod, Is.EqualTo(Image.FillMethod.Radial360));
            Assert.That(flame.fillOrigin, Is.EqualTo((int)Image.Origin360.Bottom));
            Assert.That(flame.fillClockwise, Is.True);
            Assert.That(flame.fillAmount, Is.EqualTo(expected).Within(Tolerance));
            Assert.That(_hud.Knob.FlameFill, Is.EqualTo(flame.fillAmount));
        }

        [TestCase(0f, 135f)]
        [TestCase(0.5f, 0f)]
        [TestCase(0.75f, -67.5f)]
        [TestCase(1f, -135f)]
        public void W48_境目の印は握りと同じ決まりで境目の位置へ回る(float burnMark, float expectedZ)
        {
            _handler.HudValue.Value = HudPresenterTests.Display(burnMark: burnMark);

            var mark = _hud.Knob.transform.Find("BurnMark");
            Assert.That(Mathf.DeltaAngle(mark.localEulerAngles.z, expectedZ), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void W48_境目の印は実効火力が境目に届いたときだけ色が変わる()
        {
            var mark = _hud.Knob.transform.Find("BurnMark/Mark").GetComponent<Image>();
            _handler.HudValue.Value = HudPresenterTests.Display(setPower: 1f, effectivePower: 0.74f, burnMark: 0.75f);
            Assert.That(_hud.Knob.BurnMarkLit, Is.False, "設定ではなく実効で決める");
            var idle = mark.color;
            _handler.HudValue.Value = HudPresenterTests.Display(setPower: 1f, effectivePower: 0.75f, burnMark: 0.75f);
            Assert.That(_hud.Knob.BurnMarkLit, Is.True);
            Assert.That(mark.color, Is.Not.EqualTo(idle));
            // 色に加えて太さでも示し、境目を下回ったら戻す
            Assert.That(mark.rectTransform.localScale, Is.EqualTo(new Vector3(1.6f, 1f, 1f)));
            _handler.HudValue.Value = HudPresenterTests.Display(setPower: 1f, effectivePower: 0.74f, burnMark: 0.75f);
            Assert.That(mark.rectTransform.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void W48_進捗を変えてもしまの絵は動かず_見える幅だけが変わる()
        {
            foreach (var current in new[] { true, false })
            {
                Show(Row(0.3f, current));
                var row = _hud.ActiveRows()[0];
                var area = Corners(row.Fill.parent);
                var content = row.Fill.Find("Content");
                foreach (var (value, expected) in new[] { (0.3f, 0.3f), (0.7f, 0.7f), (-0.5f, 0f), (1.5f, 1f) })
                {
                    // 範囲外の値は Presenter も止めるので、View に直接渡して確かめる
                    row.Show("step", null, value, current);
                    Canvas.ForceUpdateCanvases();
                    var label = $"今の工程 {current}、割合 {value}";
                    var shown = Corners(content);
                    for (var i = 0; i < 4; i++)
                        Assert.That(Vector3.Distance(shown[i], area[i]), Is.LessThan(0.01f), label + " で中身の絵が動かない");
                    Assert.That(Corners(row.Fill)[2].x, Is.EqualTo(Mathf.Lerp(area[0].x, area[2].x, expected)).Within(0.01f), label);
                }
            }
        }

        [Test]
        public void W48_行は今の工程だけ大きく_終わった工程だけチェックが付き_完成で中身の絵が替わる()
        {
            Show(Row(0.5f, true), Row(0f, false));
            var rows = _hud.ActiveRows();
            Assert.That(rows.Select(row => row.Highlight.activeInHierarchy), Is.EqualTo(new[] { true, false }));
            Assert.That(rows.Select(row => row.Check.activeInHierarchy), Is.EqualTo(new[] { false, false }), "まだの工程に印を付けない");
            Assert.That(rows[1].Fill.anchorMax.x, Is.EqualTo(0f).Within(Tolerance));

            Show(Row(1f, false), Row(0.5f, true));
            rows = _hud.ActiveRows();
            Assert.That(rows.Select(row => row.Highlight.activeInHierarchy), Is.EqualTo(new[] { false, true }));
            Assert.That(rows.Select(row => row.Check.activeInHierarchy), Is.EqualTo(new[] { true, false }));

            bool ShowsDone(StepRowView row) => row.Fill.Find("Content/FillDone").gameObject.activeInHierarchy;
            bool ShowsNormal(StepRowView row) => row.Fill.Find("Content/Fill").gameObject.activeInHierarchy;
            Assert.That(ShowsDone(rows[1]), Is.False);
            foreach (var (state, done) in new[] { (DishCookState.Completed, true), (DishCookState.Overheated, false) })
            {
                Show(state, Row(1f, false), Row(1f, true));
                rows = _hud.ActiveRows();
                Assert.That(ShowsDone(rows[1]), Is.EqualTo(done), state.ToString());
                Assert.That(ShowsNormal(rows[1]), Is.EqualTo(!done), state.ToString());
            }
        }

        // W45_07 は全部の行を今の工程として測る。ここでは実際に起きる組（今の工程1つと、終わった・まだの工程）で測る
        [Test]
        public void W48_どの料理でも実際の工程の並びで注文カードに収まる()
        {
            var content = new GameContent(ReadContent(), "normal");
            var names = content.Catalog.Names;
            var problems = new List<string>();
            var card = (RectTransform)_hud.Card.transform;
            foreach (var dish in content.GetRules().Dishes.Values)
            for (var current = 0; current < dish.Steps.Count; current++)
            {
                var rows = dish.Steps.Select((step, i) => new StepRowDisplay(step.Id, names[$"{dish.Id}.{step.Id}"], step.Heat,
                    i < current ? 1f : i == current ? 0.5f : 0f, i == current)).ToArray();
                _handler.HudValue.Value = HudPresenterTests.Display(card: new MenuCardDisplay(dish.Id, names[dish.Id], rows, current,
                    dish.TimeLimitTicks, DishCookState.Cooking));
                Canvas.ForceUpdateCanvases();
                var label = $"{dish.Id} の {current + 1} 番目";
                var measured = 0;
                // 見えない切り抜きの枠は、割合の分だけ左へはみ出すので除く
                foreach (var graphic in card.GetComponentsInChildren<Graphic>()
                             .Where(graphic => !(graphic.TryGetComponent<Mask>(out var mask) && !mask.showMaskGraphic)))
                {
                    var rect = LocalRect(graphic.rectTransform, card);
                    if (rect.xMin < card.rect.xMin - 0.5f || rect.xMax > card.rect.xMax + 0.5f ||
                        rect.yMin < card.rect.yMin - 0.5f || rect.yMax > card.rect.yMax + 0.5f)
                        problems.Add($"{label}: {graphic.name} {rect} がカードの外");
                    if (!(graphic is TMP_Text text)) continue;
                    measured++;
                    if (text.preferredWidth > text.rectTransform.rect.width || text.preferredHeight > text.rectTransform.rect.height)
                        problems.Add($"{label}: 「{text.text}」が {text.name} の枠に入らない");
                }
                Assert.That(measured, Is.EqualTo(2 + dish.Steps.Count), $"{label}: 測った文字（料理名・残り時間・工程名）の数");
                var areas = _hud.ActiveRows().SelectMany(row => new[] { row.NameText.rectTransform, row.Bar })
                    .Append(_hud.DishNameText.rectTransform).Append(_hud.DishRemainingText.rectTransform).ToArray();
                for (var i = 0; i < areas.Length; i++)
                for (var j = i + 1; j < areas.Length; j++)
                    if (LocalRect(areas[i], card).Overlaps(LocalRect(areas[j], card)))
                        problems.Add($"{label}: {areas[i].name} と {areas[j].name} が重なる");
            }
            Assert.That(problems, Is.Empty);
        }

        // ---- 文字（W47、#220 の2章） ----

        // 料理名・工程名・注文の残りは、上の検査と W45_07 が料理ごとに見る
        [Test]
        public void W47_台詞と反応とメニューと数字が枠に収まる()
        {
            var text = ReadContent().Text;
            var problems = new List<string>();
            var measured = 0;
            void Check(TMP_Text target, string value, bool checkHeight, bool wraps = false)
            {
                Assert.That(target.gameObject.activeInHierarchy, Is.True, target.name);
                Assert.That(target.text, Is.EqualTo(value), target.name);
                measured++;
                var size = target.rectTransform.rect.size;
                // preferredWidth は折り返す文字でも1行の幅を返すので、折り返す台詞は描いた後の幅で見る
                var width = wraps ? target.textBounds.size.x : target.preferredWidth;
                if (width > size.x || checkHeight && target.preferredHeight > size.y)
                    problems.Add($"{target.name}「{value}」{width}×{target.preferredHeight} が枠 {size} に入らない");
            }

            // 台詞は制作データの全文。字が縮むとふちも細くなるので、大きさが決めたままなことも見る
            var lines = text.Lines[GameLineKeys.PotBurnWarning].Concat(text.Lines[GameLineKeys.PotDone])
                .Concat(text.Lines[GameLineKeys.PotFailed]).ToArray();
            Assert.That(lines, Is.Not.Empty);
            foreach (var line in lines)
            {
                _hud.ShowSpeech(line);
                Canvas.ForceUpdateCanvases();
                var speech = _hud.SpeechBubble.GetComponentInChildren<TMP_Text>();
                speech.ForceMeshUpdate();
                Assert.That(speech.fontSize, Is.EqualTo(91.2f).Within(0.01f), line);
                Check(speech, line, true, true);
            }

            var heading = text.Ui[GameUiTextKeys.Pause];
            var resume = text.Ui[GameUiTextKeys.Resume];
            var settings = text.Ui[CommonUiTextKeys.Settings];
            var exit = text.Ui[GameUiTextKeys.ReturnToTitle];
            _menu.SetVisible(true);
            _menu.SetLabels(heading, resume, settings, exit);
            Canvas.ForceUpdateCanvases();
            Assert.That(heading, Is.EqualTo("ゲームを中断中"), "見出しの文言は制作データの ui.pause");
            Check(_menu.transform.Find("Panel/Box/Header").GetComponentInChildren<TMP_Text>(), heading, true);
            Check(_menu.ResumeButton.GetComponentInChildren<TMP_Text>(), resume, true);
            Check(_menu.SettingsButton.GetComponentInChildren<TMP_Text>(), settings, true);
            Check(_menu.ExitButton.GetComponentInChildren<TMP_Text>(), exit, true);

            // 実行時に出る長めの値。1行なので幅だけを見る
            _hud.ShowLabels(text.Ui[GameUiTextKeys.TimeLeft], text.Ui[GameUiTextKeys.Score]);
            _hud.ShowRemainingTime("10:00");
            _hud.ShowScore(99999);
            _hud.ShowTemperature(0f, "-100");
            _hud.ShowSetPower(1f, "100%");
            _hud.ShowFireWeakened(true);
            _hud.ShowEffectivePower(1f, "100%", 3);
            _hud.ShowCard("");
            _hud.ShowDishRemaining("999");
            _hud.ShowReaction(null, "100%");
            Canvas.ForceUpdateCanvases();
            Check(_hud.TimeLabelText, text.Ui[GameUiTextKeys.TimeLeft], false);
            Check(_hud.ScoreLabelText, text.Ui[GameUiTextKeys.Score], false);
            Check(_hud.RemainingTimeText, "10:00", false);
            Check(_hud.ScoreText, "99999", false);
            Assert.That(_hud.TemperatureText.enabled, Is.False, "現在温度は液面で示す");
            Check(_hud.TemperatureText, "-100", false);
            Check(_hud.SetPowerText, "100%", false);
            Check(_hud.EffectivePowerText, "100%", false);
            Check(_hud.DishRemainingText, "999", false);
            Assert.That(_hud.ReactionQualityText.enabled, Is.False);
            Check(_hud.ReactionQualityText, "100%", false);

            Assert.That(problems, Is.Empty);
            Assert.That(measured, Is.EqualTo(lines.Length + 13), "測った文字の数");
        }

        // W82（#218）：停止メニューのボタンの文字の字間は、表示する文字数で決める（2〜3字は 12、4字は 8、5字以上は 5、0〜1字は 0。⚠ は数えない）。
        // 文字の大きさは 72 のまま、自動の縮小は使わない。Prefab の字間（0）には頼らず、文字を入れるときに決める。
        [TestCase("", 0f)]
        [TestCase("あ", 0f)]
        [TestCase("再開", 12f)]
        [TestCase("あいう", 12f)]
        [TestCase("あいうえ", 8f)]
        [TestCase("あいうえお", 5f)]
        [TestCase("タイトルへ戻る", 5f)]
        [TestCase("\u26A0あい", 12f)]
        [TestCase("\u26A0あいう", 12f)]
        [TestCase("\u26A0あいうえ", 8f)]
        [TestCase("\u26A0あ", 0f)]
        [TestCase("\u26A0\uFE0Fあいう", 12f)]
        [TestCase("\uD83D\uDE00\uD83D\uDE00\uD83D\uDE00\uD83D\uDE00", 8f)]
        public void W82_停止メニューの字間は文字数で決まる(string value, float expected)
        {
            var method = typeof(PauseMenuView).GetMethod("ButtonSpacing", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That((float)method.Invoke(null, new object[] { value }), Is.EqualTo(expected), value);
        }

        [Test]
        public void W82_停止メニューのボタンの文字は字間が当たり枠に収まる()
        {
            var text = ReadContent().Text;
            var resume = text.Ui[GameUiTextKeys.Resume];
            var settings = text.Ui[CommonUiTextKeys.Settings];
            var exit = text.Ui[GameUiTextKeys.ReturnToTitle];
            _menu.SetVisible(true);
            // 入れ直しても決まりどおり（先に別の文言を入れてから、本物の文言を入れる）
            _menu.SetLabels("見出し", "あいうえおか", "あ", "あいうえ");
            _menu.SetLabels("見出し", resume, settings, exit);
            Canvas.ForceUpdateCanvases();
            var buttons = new[] { _menu.ResumeButton, _menu.SettingsButton, _menu.ExitButton };
            var expected = new[] { resume, settings, exit }.Select(value => value.Length >= 5 ? 5f : value.Length == 4 ? 8f : value.Length >= 2 ? 12f : 0f).ToArray();
            for (var i = 0; i < buttons.Length; i++)
            {
                var label = buttons[i].GetComponentInChildren<TMP_Text>();
                Assert.That(label.characterSpacing, Is.EqualTo(expected[i]), label.text);
                Assert.That(label.fontSize, Is.EqualTo(72f).Within(0.01f), label.text);
                Assert.That(label.enableAutoSizing, Is.False, label.text);
                label.ForceMeshUpdate();
                Assert.That(label.textInfo.lineCount, Is.EqualTo(1), label.text);
                Assert.That(label.textBounds.size.x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), label.text);
            }
            // 今の文言は「再開」「設定」が 12、「タイトルへ戻る」が 5
            Assert.That(expected, Is.EqualTo(new[] { 12f, 12f, 5f }));
            // 「タイトルへ戻る」を字間 5 で描いた幅は、枠の幅に収まる（計算：7字×72＋字間 5%×72×7≒530 ＜ 枠の幅）
            var exitLabel = _menu.ExitButton.GetComponentInChildren<TMP_Text>();
            Assert.That(exitLabel.preferredWidth, Is.LessThan(exitLabel.rectTransform.rect.width));
        }

        // 実行中に fontMaterial に触ると、その文字だけのマテリアルが複製される
        [Test]
        public void W47_表示した後も文字は共通のマテリアルを使う()
        {
            Show(Row(0.5f, true), Row(0f, false));
            _hud.ShowSpeech("できた！");
            _hud.ShowReaction(null, "100%");
            _menu.SetVisible(true);
            Canvas.ForceUpdateCanvases();

            var texts = _hud.GetComponentsInChildren<TMP_Text>(true).Concat(_menu.GetComponentsInChildren<TMP_Text>(true)).ToArray();
            Assert.That(texts, Is.Not.Empty);

            // 停止メニューのボタンの3つの文字（W84）だけは、縁取りの材質（PauseMenuView が実行時に1つ作る複製）を共有する。
            // 文字ごとの複製ではなく、3つが同じ1つで、元は共通フォント（Pop SDF）の材質であることを確かめる。
            var labels = new[] { _menu.SettingsButton, _menu.ExitButton, _menu.ResumeButton }
                .Select(button => button.GetComponentInChildren<TMP_Text>(true)).ToArray();
            Assert.That(labels, Has.Length.EqualTo(3));
            Assert.That(labels.Distinct().Count(), Is.EqualTo(3), "3つの文字は別々の部品");
            Assert.That(labels.Where(label => !texts.Contains(label)), Is.Empty, "3つとも停止メニューの文字");
            foreach (var label in labels)
            {
                Assert.That(label.fontSharedMaterial, Is.SameAs(labels[0].fontSharedMaterial), label.name + " は3つで同じ1つの材質を共有する");
                Assert.That(AssetDatabase.GetAssetPath(label.font), Is.EqualTo("Assets/Fonts/Pop SDF.asset"), label.name);
            }
            var shared = labels[0].fontSharedMaterial;
            var origin = labels[0].font.material;
            Assert.That(AssetDatabase.Contains(origin), Is.True, "元の共通フォントの材質はアセット");
            Assert.That(shared, Is.Not.SameAs(origin), "共有の材質は縁取り用の複製で、共通フォントの材質そのものではない");
            Assert.That(shared.shader, Is.SameAs(origin.shader), "元と同じシェーダー");
            Assert.That(shared.GetTexture("_MainTex"), Is.SameAs(origin.GetTexture("_MainTex")), "元と同じ文字の絵（アトラス）");

            // それ以外の文字（HUD と停止メニューの見出しなど）は、今までどおり全部アセットの材質
            Assert.That(texts.Except(labels).Where(text => !AssetDatabase.Contains(text.fontSharedMaterial)).Select(text => text.name), Is.Empty);

            var names = _hud.ActiveRows().Select(row => row.NameText).ToArray();
            Assert.That(names, Has.Length.EqualTo(2));
            foreach (var name in names)
            {
                Assert.That(name, Is.InstanceOf<TextMeshProUGUI>());
                Assert.That(AssetDatabase.GetAssetPath(name.font), Is.EqualTo("Assets/Fonts/Body SDF.asset"));
            }
        }

        [Test]
        public void W48_しまは加熱が進む間だけ今の工程のバーで右へ等速に流れ_止まると位置を保ち戻らない()
        {
            Show(Row(1f, false), Row(0.3f, true), Row(0f, false));
            var gauge = _hud.ActiveRows()[1].Gauge;
            Assert.That(gauge.HasStripes, Is.True, "本番の絵からしまを切り出して流せる");

            _hud.Advance(0.3f);
            Assert.That(gauge.StripePhase, Is.Zero, "加熱が進まない間は動かない");
            _hud.SetHeating(true);
            var start = gauge.StripeOffset;
            _hud.Advance(0.1f);
            var moved = gauge.StripeOffset;
            Assert.That(moved, Is.GreaterThan(start), "右へ流れる");
            var phase = gauge.StripePhase;
            _hud.Advance(0.1f);
            Assert.That(gauge.StripeOffset - moved, Is.EqualTo(moved - start).Within(0.01f), "等速");

            phase = gauge.StripePhase;
            var offset = gauge.StripeOffset;
            _hud.SetHeating(false);
            _hud.Advance(0.5f);
            Assert.That(gauge.StripePhase, Is.EqualTo(phase), "止まった位置を保つ");
            Assert.That(gauge.StripeOffset, Is.EqualTo(offset));
            // 進捗の更新や行の表示し直しでも、最初の位置に戻らない
            Show(Row(1f, false), Row(0.35f, true), Row(0f, false));
            Assert.That(gauge.StripePhase, Is.EqualTo(phase));

            _hud.SetHeating(true);
            _handler.MenuOpenValue.Value = true;
            _hud.Advance(0.3f);
            Assert.That(gauge.StripePhase, Is.EqualTo(phase), "一時停止中も止まる");
            _handler.MenuOpenValue.Value = false;
            _hud.Advance(0.05f);
            Assert.That(gauge.StripePhase, Is.GreaterThan(phase), "再開で続きから動く");
        }

        [Test]
        public void W48_しまは完了した小さい行と100パーセントに届いた工程では流さない()
        {
            Show(Row(1f, false), Row(1f, true));
            _hud.SetHeating(true);
            _hud.Advance(0.5f);
            var rows = _hud.ActiveRows();
            Assert.That(rows.Select(row => row.Gauge.StripePhase), Is.All.EqualTo(0f));
            Assert.That(rows[0].Gauge.HasStripes, Is.False, "小さい行にはしまの層を足さない");

            // 完成で中身の絵が替わると、しまの層も隠れる。作り直すと戻る
            Show(DishCookState.Completed, Row(1f, false), Row(1f, true));
            var clip = _hud.ActiveRows()[1].Fill.Find("Content/StripeClip").gameObject;
            Assert.That(clip.activeSelf, Is.False);
            Show(DishCookState.Cooking, Row(1f, false), Row(0.5f, true));
            Assert.That(clip.activeSelf, Is.True);
        }

        [Test]
        public void W48_しまを流しても先端と端は元の絵の形のままで_並べた絵に継ぎ目も欠けも出ない()
        {
            Show(Row(0.6f, true));
            var row = _hud.ActiveRows()[0];
            var content = (RectTransform)row.Fill.Find("Content");
            var area = Corners(row.Fill.parent);
            var clip = (RectTransform)content.Find("StripeClip");
            var stripes = (RectTransform)clip.Find("Stripes");
            var fill = _images.GetSprite(GameSlotIds.GaugeFill);
            Assert.That(clip.GetComponent<Image>().sprite, Is.SameAs(fill), "先端の形は元の絵のまま");
            Assert.That(clip.GetComponent<Mask>().showMaskGraphic, Is.False);
            Assert.That(Corners(clip).Select(c => c.x), Is.EqualTo(area.Select(c => c.x)).Within(0.01f), "切り抜きは元の枠と同じ大きさ");

            // 切り出す幅は、しま1周期（絵の幅の 1/11）の整数倍にして、並べたとき周期が合う
            var tiles = Enumerable.Range(0, stripes.childCount).Select(i => (RectTransform)stripes.GetChild(i)).ToArray();
            Assert.That(tiles, Is.Not.Empty);
            var cycles = tiles[0].GetComponent<Image>().sprite.rect.width / (fill.rect.width / 11f);
            Assert.That(cycles, Is.EqualTo(Mathf.Round(cycles)).Within(0.01f));

            _hud.SetHeating(true);
            for (int step = 0; step < 90; step++)
            {
                _hud.Advance(0.0167f);
                var ordered = tiles.Select(tile => LocalRect(tile, content)).OrderBy(r => r.xMin).ToArray();
                Assert.That(ordered[0].xMin, Is.LessThanOrEqualTo(content.rect.xMin + 0.01f), $"左に隙間 {step}");
                Assert.That(ordered[ordered.Length - 1].xMax, Is.GreaterThanOrEqualTo(content.rect.xMax - 0.01f), $"右に隙間 {step}");
                for (int i = 1; i < ordered.Length; i++)
                    Assert.That(ordered[i].xMin, Is.EqualTo(ordered[i - 1].xMax).Within(0.01f), $"継ぎ目 {step}");
                foreach (var tile in ordered)
                    Assert.That(tile.height, Is.EqualTo(content.rect.height).Within(0.01f), "しまの太さ（高さ）は元の絵と同じ");
            }
        }

        [UnityTest]
        public IEnumerator W48_切り出したしまの絵はHUDを破棄すると破棄され_共有の元の絵は残る()
        {
            const string template = "MenuCard/Rows/RowTemplate/Large/BarArea/Bar/FillArea/Mask/Content/StripeClip/Stripes";
            var slots = HudPresenterTests.Catalog().Slots;
            var hud = HudPresenterTests.Instantiate<HudView>(HudPresenterTests.HudPrefabPath);
            hud.ShowArtwork(_images, slots);
            Sprite Slice() => hud.transform.Find(template).GetChild(0).GetComponent<Image>().sprite;
            var first = Slice();
            Assert.That(first != null, Is.True);
            hud.ShowArtwork(_images, slots);
            yield return null;
            Assert.That(first == null, Is.True, "絵を入れ直したら、前の切り出しを破棄する");

            var second = Slice();
            var fill = _images.GetSprite(GameSlotIds.GaugeFill);
            Object.Destroy(hud.gameObject);
            yield return null;
            Assert.That(second == null, Is.True, "HUD を破棄したら切り出しも破棄する");
            Assert.That(fill != null && fill.texture != null, Is.True, "共有の元の絵は壊さない");
        }

        static ContentData ReadContent() => ContentData.Read(file =>
            Resources.Load<TextAsset>(System.IO.Path.GetFileNameWithoutExtension(file)).bytes);

        void Show(params StepRowDisplay[] rows) => Show(DishCookState.Cooking, rows);

        void Show(DishCookState state, params StepRowDisplay[] rows)
        {
            _handler.HudValue.Value = HudPresenterTests.Display(card: new MenuCardDisplay("fried_rice", "Fried Rice", rows,
                System.Array.FindIndex(rows, row => row.IsCurrent), 60, state));
            Canvas.ForceUpdateCanvases();
        }

        static StepRowDisplay Row(float bar, bool current) => new StepRowDisplay("step", "step", HeatLevel.Mid, bar, current);

        RectTransform Part(string path)
        {
            var part = _hud.transform.Find(path);
            Assert.That(part != null, Is.True, path);
            return (RectTransform)part;
        }

        static Vector3[] Corners(Transform transform)
        {
            var corners = new Vector3[4];
            ((RectTransform)transform).GetWorldCorners(corners);
            return corners;
        }

        static Rect LocalRect(RectTransform rect, RectTransform parent)
        {
            var corners = Corners(rect).Select(corner => parent.InverseTransformPoint(corner)).ToArray();
            return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
        }
    }
}
#endif
