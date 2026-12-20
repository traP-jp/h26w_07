using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Start;
using NUnit.Framework;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class StartViewTests
    {
        GameObject cameraObject;
        StartView view;
        TitleContent content;

        [SetUp]
        public void SetUp()
        {
            content = new TitleContent();
            if (Camera.main == null)
                cameraObject = new GameObject("Start Test Camera", typeof(Camera)) { tag = "MainCamera" };
        }

        [TearDown]
        public void TearDown()
        {
            if (view != null) Object.Destroy(view.gameObject);
            if (cameraObject != null) Object.Destroy(cameraObject);
            content.Dispose();
        }

        [UnityTest]
        public IEnumerator W20_01_SettingsReturnReplacesTheDisplayedScore()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Assert.That(Score(), Is.EqualTo("850"));
            Click("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            handler.Score.Value = 0;
            yield return null;
            Assert.That(Score(), Is.EqualTo("0"));
            Assert.That(view.GetComponentsInChildren<TMP_Text>().Any(text => text.text == "850"), Is.False);
        }

        [UnityTest]
        public IEnumerator SettingsReturnWithTheSameScoreRestoresTheMenu()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Click("Settings");
            var covered = view.GetComponentsInChildren<Button>();
            Assert.That(covered, Has.Length.EqualTo(2));
            Assert.That(covered.Select(button => button.IsInteractable()), Is.All.False);
            handler.Score.ForceNotify();
            yield return null;
            Assert.That(Score(), Is.EqualTo("850"));
            Click("Play");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
        }

        [UnityTest, Category("W67"), Description("W67-01")]
        public IEnumerator OpeningTheSettingsKeepsTheTitleOnScreen()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var menu = view.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == "Menu");
            var before = view.GetComponentsInChildren<Button>().Select(button => button.image.canvasRenderer.GetColor()).ToList();
            var faces = view.GetComponentsInChildren<Button>().Select(button => button.image.overrideSprite).ToList();
            Click("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                Assert.That(menu.gameObject.activeInHierarchy, Is.True);
                var buttons = view.GetComponentsInChildren<Button>();
                Assert.That(buttons, Has.Length.EqualTo(2));
                Assert.That(Score(), Is.EqualTo("850"));
                // 押せない状態でも、ボタンは灰色の半透明にならず、無効の絵（Disabled）にも替わらない。
                Assert.That(buttons.Select(button => button.image.canvasRenderer.GetColor()), Is.EqualTo(before));
                Assert.That(buttons.Select(button => button.image.overrideSprite), Is.EqualTo(faces));
                Assert.That(buttons.Select(button => button.image.overrideSprite == button.spriteState.disabledSprite), Is.All.False);
            }
        }

        [UnityTest, Category("W67"), Description("W67-02")]
        public IEnumerator TitleButtonsIgnoreInputWhileTheSettingsAreOpen()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Assert.That(CanBeSelected(Find("Play")), Is.True);
            Assert.That(CanBeSelected(Find("Settings")), Is.True);

            EventSystem.current.SetSelectedGameObject(Find("Settings").gameObject);
            Click("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            var selected = EventSystem.current.currentSelectedGameObject;
            Assert.That(selected != Find("Play").gameObject && selected != Find("Settings").gameObject, Is.True);
            Assert.That(CanBeSelected(Find("Play")), Is.False);
            Assert.That(CanBeSelected(Find("Settings")), Is.False);

            Click("Play");
            Click("Settings");
            foreach (var name in new[] { "Play", "Settings" })
                ExecuteEvents.Execute(Find(name).gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            Assert.That(handler.StartCalls, Is.Zero);
            Assert.That(handler.OpenCalls, Is.EqualTo(1));

            handler.Score.ForceNotify();
            Assert.That(CanBeSelected(Find("Play")), Is.True);
            Assert.That(CanBeSelected(Find("Settings")), Is.True);
            Click("Play");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
        }

        [UnityTest, Category("W67"), Description("W67-04")]
        public IEnumerator ScoreArrivingDuringTheTransitionKeepsTheButtonsLocked()
        {
            var transition = new UniTaskCompletionSource<SceneTransitionResult>();
            using var handler = new Handler(850) { Pending = transition };
            using var scope = Mount(handler);
            yield return null;
            var modes = view.GetComponentsInChildren<Button>().Select(button => button.transition).ToList();
            Click("Settings");
            handler.Score.ForceNotify();
            Assert.That(view.GetComponentsInChildren<Button>().Select(button => button.transition), Is.EqualTo(modes));

            Click("Play");
            handler.Score.ForceNotify();
            yield return null;
            Click("Play");
            Click("Settings");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            // 開始後の「押せない見た目」は残る。
            Assert.That(view.GetComponentsInChildren<Button>().Select(button => button.transition), Is.EqualTo(modes));
            Assert.That(view.GetComponentsInChildren<Button>().Select(button => button.IsInteractable()), Is.All.False);

            handler.Pending = null;
            transition.TrySetResult(SceneTransitionResult.Failed);
            yield return null;
            Click("Play");
            Assert.That(handler.StartCalls, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator PendingTransitionBlocksBothButtonsUntilFailure()
        {
            var transition = new UniTaskCompletionSource<SceneTransitionResult>();
            using var handler = new Handler(850) { Pending = transition };
            using var scope = Mount(handler);
            yield return null;
            Click("Play");
            Click("Play");
            Click("Settings");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
            Assert.That(handler.OpenCalls, Is.Zero);

            handler.Pending = null;
            transition.TrySetResult(SceneTransitionResult.Failed);
            yield return null;
            Click("Play");
            Click("Settings");
            Assert.That(handler.StartCalls, Is.EqualTo(2));
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator W20_02_RecreatingThePrefabDisconnectsThePreviousHandler()
        {
            using var first = new Handler(850);
            using var oldScope = Mount(first);
            yield return null;
            Click("Play");
            Click("Settings");
            Assert.That(first.StartCalls, Is.EqualTo(1));
            Assert.That(first.OpenCalls, Is.EqualTo(1));
            Object.Destroy(view.gameObject);
            yield return null;

            // Scope が残っていても、破棄された画面への配信は終わる。
            first.Score.Value = 12;
            Assert.That(first.Deliveries, Is.EqualTo(1));
            using var second = new Handler(200);
            using var newScope = Mount(second);
            yield return null;
            Assert.That(Score(), Is.EqualTo("200"));
            Click("Play");
            Click("Settings");
            Assert.That(first.StartCalls, Is.EqualTo(1));
            Assert.That(first.OpenCalls, Is.EqualTo(1));
            Assert.That(second.StartCalls, Is.EqualTo(1));
            Assert.That(second.OpenCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CameraCanvasUsesTheReferenceLayoutAndLabeledArtSlots()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var canvas = view.GetComponent<Canvas>();
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            Assert.That(canvas.worldCamera, Is.SameAs(Camera.main));
            var scaler = view.GetComponent<CanvasScaler>();
            Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(3840, 2160)));
            Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(0.5f));
            var labels = view.GetComponentsInChildren<TMP_Text>().Select(text => text.text).ToList();
            // スロットIDは共通サービスが未納画像に描く。割当済み画像には重ねない。
            var artwork = view.GetComponentsInChildren<Image>().Select(image => image.sprite).ToList();
            Assert.That(artwork, Does.Contain(content.Art["title.logo"]));
            Assert.That(artwork, Does.Contain(content.Art["character.pot.standing"]));
            Assert.That(artwork, Does.Contain(content.Art["character.fire.standing"]));
            // v2: ボタンは実行時に作るカプセル。TitleButton のスロットの絵は、タイトルでは使わない。
            Assert.That(artwork, Has.No.Member(content.Art["title.button"]));
            Assert.That(labels, Has.Count.EqualTo(4));
            Assert.That(labels, Does.Contain("ハイスコア"));
            Assert.That(labels, Does.Contain("開始"));
            Assert.That(labels, Does.Contain("設定"));
        }

        [UnityTest]
        public IEnumerator LabelsUseTheSharedTmpFonts()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            // 開始・設定のボタンの文字（名前は Caption）は Body SDF（Zen Maru Gothic、W78）、「最高得点」とその数字は Pop SDF（W72）。
            // UI.Text と元の otf・ttf は使わない。Awake の SetFonts の後（1フレーム待った後）でも変わらない。
            Assert.That(view.GetComponentsInChildren<Text>(true), Is.Empty);
            var labels = view.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(labels, Has.Length.EqualTo(4));
            foreach (var label in labels)
            {
                var expected = label.name == "Caption" ? "Body SDF" : "Pop SDF";
                Assert.That(label.font.name, Is.EqualTo(expected), label.name);
                // 文字にふち・影は付けない（Font Asset の既定のマテリアルのまま）。
                Assert.That(label.fontSharedMaterial, Is.SameAs(label.font.material), label.name);
                Assert.That((Color32)label.color, Is.EqualTo(new Color32(0x3A, 0x22, 0xA6, 255)), label.name);
            }
            Assert.That(labels.Count(label => label.name == "Caption"), Is.EqualTo(2));
            // ボタンの文字の字間は文字数で決める（W82）。開始・設定はどちらも2字なので 12。詳しくは W82_ の試験が見る。
            foreach (var caption in labels.Where(label => label.name == "Caption"))
                Assert.That(caption.characterSpacing, Is.EqualTo(12f), caption.name);
            // 数字は字間を広めに取る。
            Assert.That(labels.Single(label => label.name == "Score").characterSpacing, Is.Positive);
        }

        // W82（#218）：ボタンの文字の字間は、表示する文字数で決める。2〜3字は 12、4字は 8、5字以上は 5、0〜1字は 0。⚠ は数えない。
        // Start の View は内部の型なので、決まりの関数は名前で呼ぶ。
        [TestCase("", 0f)]
        [TestCase("あ", 0f)]
        [TestCase("開始", 12f)]
        [TestCase("あいう", 12f)]
        [TestCase("あいうえ", 8f)]
        [TestCase("あいうえお", 5f)]
        [TestCase("あいうえおか", 5f)]
        [TestCase("ちゅーとりある", 5f)]
        [TestCase("最高得点をリセット", 5f)]
        [TestCase("\u26A0最高得点をリセット", 5f)]
        [TestCase("\u26A0あい", 12f)]
        [TestCase("\u26A0あいう", 12f)]
        [TestCase("\u26A0あいうえ", 8f)]
        [TestCase("\u26A0あ", 0f)]
        public void W82_ButtonSpacingFollowsTheCharacterCount(string text, float expected)
        {
            var method = typeof(StartView).GetMethod("ButtonSpacing", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That((float)method.Invoke(null, new object[] { text }), Is.EqualTo(expected), text);
        }

        [UnityTest]
        public IEnumerator W82_TitleButtonsGetTheirSpacingAndStayInsideTheButton()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var prefab = Resources.Load<StartView>("StartView");
            var captions = view.GetComponentsInChildren<TMP_Text>(true).Where(label => label.name == "Caption").ToArray();
            Assert.That(captions, Has.Length.EqualTo(2));
            foreach (var caption in captions)
            {
                Assert.That(caption.characterSpacing, Is.EqualTo(12f), caption.text);
                caption.ForceMeshUpdate();
                Assert.That(caption.textInfo.lineCount, Is.EqualTo(1), caption.text);
                // TMP の textBounds は最後の字の後ろの字間も含むので、その1つ分は枠の外に出てよい。
                Assert.That(caption.textBounds.size.x,
                    Is.LessThanOrEqualTo(caption.rectTransform.rect.width + caption.characterSpacing * 0.01f * caption.fontSize + 0.01f),
                    caption.text);
                // 書体・大きさの設定・色は変えない。
                Assert.That(caption.enableAutoSizing, Is.True);
                Assert.That(caption.fontSizeMax, Is.EqualTo(caption.text == "開始" ? 128f : 64f), caption.text);
                Assert.That((Color32)caption.color, Is.EqualTo(new Color32(0x3A, 0x22, 0xA6, 255)), caption.text);
            }
            // ボタン以外の文字（「最高得点」とその数字）は、Prefab のままにする。
            foreach (var name in new[] { "Score", "High Score" })
            {
                var shown = view.GetComponentsInChildren<TMP_Text>(true).Single(label => label.name == name);
                var original = prefab.GetComponentsInChildren<TMP_Text>(true).Single(label => label.name == name);
                Assert.That(shown.characterSpacing, Is.EqualTo(original.characterSpacing), name);
            }
        }

        // 文言が変わっても（今の「決定」でなく長い語でも）、文字数に合わせて決まる。
        [UnityTest]
        public IEnumerator W82_TitleButtonSpacingFollowsTheTextWhenItChanges()
        {
            content.Labels[CommonUiTextKeys.Start] = "ちゅーとりある";
            content.Labels[CommonUiTextKeys.Settings] = "せっていを開く";
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (var caption in view.GetComponentsInChildren<TMP_Text>(true).Where(label => label.name == "Caption"))
            {
                Assert.That(caption.characterSpacing, Is.EqualTo(5f), caption.text);
                caption.ForceMeshUpdate();
                Assert.That(caption.textInfo.lineCount, Is.EqualTo(1), caption.text);
                // TMP の textBounds は最後の字の後ろの字間も含むので、その1つ分は枠の外に出てよい。
                Assert.That(caption.textBounds.size.x,
                    Is.LessThanOrEqualTo(caption.rectTransform.rect.width + caption.characterSpacing * 0.01f * caption.fontSize + 0.01f),
                    caption.text);
            }
        }

        [UnityTest]
        public IEnumerator W20_03_TitleAndButtonsFollowTheCameraViewportAfterResize()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            var canvas = view.GetComponent<Canvas>();
            Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceCamera));
            Assert.That(canvas.worldCamera, Is.SameAs(Camera.main));

            // 実ウィンドウを変更せず、1600×900・960×1600・2400×900 の黒帯を除いた表示領域を再現する。
            var display = new GameObject("Resize Test Camera", typeof(Camera)).GetComponent<Camera>();
            try
            {
                canvas.worldCamera = display;
                // バッチ実行時の画面が検査対象より小さければ、座標を一様に縮小して収める。
                float scale = Mathf.Min(1f, Screen.width / 2400f, Screen.height / 1600f);
                var viewports = new[]
                {
                    new Rect(0, 0, 1600 * scale, 900 * scale),
                    new Rect(0, 530 * scale, 960 * scale, 540 * scale),
                    new Rect(400 * scale, 0, 1600 * scale, 900 * scale)
                };
                var corners = new Vector3[4];
                for (int i = 0; i < viewports.Length; i++)
                {
                    display.pixelRect = viewports[i];
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(Score(), Is.EqualTo("850"));
                    var graphics = view.GetComponentsInChildren<Graphic>();
                    foreach (var name in new[] { "Logo", "High Score", "Score", "Play", "Settings" })
                    {
                        var item = graphics.Single(g => g.name == name);
                        item.rectTransform.GetWorldCorners(corners);
                        foreach (var corner in corners)
                        {
                            var point = display.WorldToScreenPoint(corner);
                            Assert.That(viewports[i].Contains(point), Is.True,
                                $"{name} の頂点 {point} が表示範囲 {viewports[i]} の外にあります。");
                        }
                    }
                    Click("Play");
                    Click("Settings");
                    Assert.That(handler.StartCalls, Is.EqualTo(i + 1));
                    Assert.That(handler.OpenCalls, Is.EqualTo(i + 1));
                    handler.Score.ForceNotify();
                }
            }
            finally
            {
                Object.Destroy(display.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ButtonGlyphsStayInsideTheCapsule()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            var canvas = view.GetComponent<Canvas>();
            // バッチ実行時の小さな画面では文字の大きさが丸められるため、描画しないカメラで実際の画面の大きさに配置する。
            var measure = new GameObject("Glyph Measure Camera", typeof(Camera)).GetComponent<Camera>();
            measure.enabled = false;
            RenderTexture texture = null;
            try
            {
                canvas.worldCamera = measure;
                foreach (var size in new[] { new Vector2Int(3840, 2160), new Vector2Int(1920, 1080), new Vector2Int(1600, 900), new Vector2Int(1280, 720) })
                {
                    measure.targetTexture = null;
                    if (texture != null)
                    {
                        texture.Release();
                        Object.Destroy(texture);
                    }
                    texture = new RenderTexture(size.x, size.y, 0);
                    measure.targetTexture = texture;
                    yield return null;
                    Assert.That(canvas.scaleFactor, Is.EqualTo(size.x / 3840f).Within(0.001f), $"{size.x}x{size.y}");
                    var buttons = view.GetComponentsInChildren<Button>();
                    Assert.That(buttons, Has.Length.EqualTo(2));
                    Canvas.ForceUpdateCanvases();
                    foreach (var button in buttons)
                        button.GetComponentInChildren<TMP_Text>().ForceMeshUpdate(true, true);
                    foreach (var button in buttons)
                    {
                        // フォントによって文字の下端がアンカーを越えるため、実際の描画頂点で比較する。
                        var label = button.GetComponentInChildren<TMP_Text>();
                        var mesh = label.mesh;
                        Assert.That(mesh, Is.Not.Null, $"{button.name} {size.x}x{size.y}");
                        Assert.That(mesh.vertexCount, Is.Positive, $"{button.name} {size.x}x{size.y}");
                        var rect = ((RectTransform)button.transform).rect;
                        foreach (var vertex in mesh.vertices)
                        {
                            var point = button.transform.InverseTransformPoint(label.rectTransform.TransformPoint(vertex));
                            // 文字はカプセルの外形の中（両端の丸みの外へは出ない範囲）に収まる。
                            Assert.That((point.y - rect.yMin) / rect.height, Is.InRange(0f, 1f), $"{button.name} {size.x}x{size.y}");
                            Assert.That((point.x - rect.xMin) / rect.width, Is.InRange(0.06f, 0.94f), $"{button.name} {size.x}x{size.y}");
                        }
                    }
                }
            }
            finally
            {
                measure.targetTexture = null;
                if (texture != null)
                {
                    texture.Release();
                    Object.Destroy(texture);
                }
                Object.Destroy(measure.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator W20_04_ReturningToTitleUsesTheSharedSpritesAndConfiguredText()
        {
            // ロゴと火は割当済み、鍋はサービスが作ったダミーを受け取る（ボタンは実行時に作るカプセルで、スロットの絵は使わない）。
            content.Labels[CommonUiTextKeys.Start] = "調理開始";
            content.Labels[CommonUiTextKeys.Settings] = "環境設定";
            content.Labels[CommonUiTextKeys.HighScore] = "最高記録";
            for (int visit = 0; visit < 2; visit++)
            {
                using var handler = new Handler(850 + visit);
                using (var scope = Mount(handler))
                {
                    yield return null;
                    CheckImage("Logo", CommonSlotIds.TitleLogo);
                    CheckImage("Pot", CommonSlotIds.PotStanding);
                    CheckImage("Fire", CommonSlotIds.FireStanding);
                    Assert.That(Score(), Is.EqualTo((850 + visit).ToString()));
                    Assert.That(view.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "High Score").text,
                        Is.EqualTo("最高記録"));
                    var buttons = view.GetComponentsInChildren<Button>();
                    Assert.That(buttons.Single(b => b.name == "Play").GetComponentInChildren<TMP_Text>().text,
                        Is.EqualTo("調理開始"));
                    Assert.That(buttons.Single(b => b.name == "Settings").GetComponentInChildren<TMP_Text>().text,
                        Is.EqualTo("環境設定"));
                    Click("Play");
                    Click("Settings");
                    Assert.That(handler.StartCalls, Is.EqualTo(1));
                    Assert.That(handler.OpenCalls, Is.EqualTo(1));
                    Object.Destroy(view.gameObject);
                    yield return null;
                }
                Assert.That(content.Art.Values.All(sprite => sprite != null), Is.True);
            }
        }

        void CheckImage(string name, string slot)
        {
            var image = view.GetComponentsInChildren<Image>().Single(item => item.name == name);
            Assert.That(image.sprite, Is.SameAs(content.Art[slot]), name);
            Assert.That(image.color, Is.EqualTo(Color.white), name);
        }

        [UnityTest]
        public IEnumerator W20_04_LabelsWorkWhenTheScopeInitializesBeforeViewAwake()
        {
            var parent = new GameObject("Inactive title");
            parent.SetActive(false);
            try
            {
                using var handler = new Handler(850);
                using var scope = Mount(handler, parent.transform);
                parent.SetActive(true);
                yield return null;
                var buttons = view.GetComponentsInChildren<Button>();
                Assert.That(buttons, Has.Length.EqualTo(2));
                foreach (var button in buttons)
                {
                    var label = button.GetComponentInChildren<TMP_Text>();
                    Assert.That(label.font != null, Is.True, button.name);
                    Assert.That(label.text, Is.EqualTo(button.name == "Play" ? "開始" : "設定"));
                    // 文字の枠はカプセルの外形の中に収まる。
                    Assert.That(label.rectTransform.anchorMin.y, Is.GreaterThanOrEqualTo(0f));
                    Assert.That(label.rectTransform.anchorMax.y, Is.LessThanOrEqualTo(1f));
                }
            }
            finally
            {
                Object.Destroy(parent);
            }
        }

        // ---- Figma「v2 カプセル統一」のタイトル（SPEC・dump は 1920×1080、Canvas はその2倍）----

        const float Figma = 2f;
        static readonly Color32 Ink = new Color32(0x3A, 0x22, 0xA6, 255);

        RectTransform Part(string name) => view.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == name);

        // 左上が原点・下向きが正の Figma の座標での、中心（左上に固定した部品だけ）。
        Vector2 FigmaCenter(string name)
        {
            var rect = Part(name);
            Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0f, 1f)), name);
            return new Vector2(rect.anchoredPosition.x / Figma, -rect.anchoredPosition.y / Figma);
        }

        static void AssertNear(Vector2 actual, float x, float y, string name) =>
            Assert.That(Vector2.Distance(actual, new Vector2(x, y)), Is.LessThan(0.6f), $"{name}: {actual}");

        [UnityTest]
        public IEnumerator TitleLayoutFollowsTheFigmaV2Frame()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;

            // ロゴの札 (89,151) 810×270（-3° 傾けた後の中心）、最高得点の札 (151,512) 602×99、設定 (151,652) 216×92、開始 (151,811) 602×156。
            AssertNear(FigmaCenter("LogoSlide"), 500.5f, 265f, "LogoSlide");
            Assert.That(Part("LogoSlide").sizeDelta, Is.EqualTo(new Vector2(810f, 270f) * Figma));
            Assert.That(Part("LogoTilt").localEulerAngles.z, Is.EqualTo(3f).Within(0.01f), "-3°（左が低く右が高い向き）");
            AssertNear(FigmaCenter("ScorePanel"), 452f, 561.5f, "ScorePanel");
            Assert.That(Part("ScorePanel").sizeDelta, Is.EqualTo(new Vector2(602f, 99f) * Figma));
            AssertNear(FigmaCenter("SettingsPop"), 259f, 698f, "SettingsPop");
            Assert.That(Part("Settings").sizeDelta, Is.EqualTo(new Vector2(216f, 92f) * Figma));
            AssertNear(FigmaCenter("PlayPop"), 452f, 889f, "PlayPop");
            Assert.That(Part("Play").sizeDelta, Is.EqualTo(new Vector2(602f, 156f) * Figma));

            // キャラ2人は dump の位置（右下に固定。火 (1185,96) 850.5×990、鍋 (834,144) 789×960）。
            Assert.That(Part("FireDash").anchoredPosition, Is.EqualTo(new Vector2(-619.5f, -12f)));
            Assert.That(Part("FireDash").sizeDelta, Is.EqualTo(new Vector2(1701f, 1980f)));
            Assert.That(Part("PotDash").anchoredPosition, Is.EqualTo(new Vector2(-1383f, -48f)));
            Assert.That(Part("PotDash").sizeDelta, Is.EqualTo(new Vector2(1578f, 1920f)));

            // 「ちゅーとりある」(403,654) 350×92 の場所は空けてある（ボタンは作らない）。設定の右端 367 より右。
            var settings = Part("SettingsPop");
            Assert.That(settings.anchoredPosition.x + settings.sizeDelta.x * 0.5f, Is.LessThanOrEqualTo(403f * Figma));
            Assert.That(view.GetComponentsInChildren<Button>(), Has.Length.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator CardsHaveTheFigmaCornersBordersAndShadows()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Image Card(string name) => Part(name).GetComponent<Image>();
            static int Corner(Image image) => Mathf.RoundToInt(image.sprite.border.x);

            // ロゴの札: 角丸 42・枠 7.5・右下に 13.5 の影。
            Assert.That(Corner(Card("LogoShadow")), Is.EqualTo(84));
            Assert.That(Corner(Card("LogoBorder")), Is.EqualTo(84));
            Assert.That(Part("LogoShadow").anchoredPosition, Is.EqualTo(new Vector2(13.5f, -13.5f) * Figma));
            Assert.That(Part("LogoFill").sizeDelta, Is.EqualTo(new Vector2(-15f, -15f) * Figma), "枠は外形を変えずに内側へ");
            Assert.That(Corner(Card("LogoFill")), Is.EqualTo(69));
            Assert.That(Card("LogoFill").color, Is.EqualTo(Color.white));

            // 最高得点の札（押せない）: 角丸 18・面 #FFDB62・枠 6・右下に 7.5 の影。
            Assert.That(Corner(Card("PanelShadow")), Is.EqualTo(36));
            Assert.That(Corner(Card("PanelBorder")), Is.EqualTo(36));
            Assert.That(Part("PanelShadow").anchoredPosition, Is.EqualTo(new Vector2(7.5f, -7.5f) * Figma));
            Assert.That(Part("PanelFill").sizeDelta, Is.EqualTo(new Vector2(-12f, -12f) * Figma), "枠は外形を変えずに内側へ");
            Assert.That(Corner(Card("PanelFill")), Is.EqualTo(24));
            Assert.That((Color32)Card("PanelFill").color, Is.EqualTo(new Color32(0xFF, 0xDB, 0x62, 255)));
            Assert.That((Color32)Card("PanelBorder").color, Is.EqualTo(Ink));
            Assert.That((Color32)Card("PanelShadow").color, Is.EqualTo(Ink));

            // 押せるのはボタンの外形だけ。札・影・縞・文字・ボタンの絵は当たり判定を持たない。
            var hits = view.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.raycastTarget).Select(graphic => graphic.name);
            Assert.That(hits, Is.EquivalentTo(new[] { "Play", "Settings" }));
        }

        [UnityTest]
        public IEnumerator CapsuleButtonsAreDrawnAtTheirSizeInEveryState()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            foreach (var button in view.GetComponentsInChildren<Button>())
            {
                var rect = (RectTransform)button.transform;
                int w = Mathf.RoundToInt(rect.sizeDelta.x), h = Mathf.RoundToInt(rect.sizeDelta.y);
                var face = (Image)button.targetGraphic;
                Assert.That(button.transition, Is.EqualTo(Selectable.Transition.SpriteSwap), button.name);
                Assert.That(face.raycastTarget, Is.False, button.name);
                // 絵は外形の下に影の余白（Figma の 10）を足した大きさで、Face がその分だけ下へはみ出す。
                Assert.That(face.rectTransform.offsetMin, Is.EqualTo(new Vector2(0f, -10f * Figma)), button.name);
                Assert.That(face.rectTransform.offsetMax, Is.EqualTo(Vector2.zero), button.name);

                var state = button.spriteState;
                var normal = face.sprite;
                Assert.That(new[] { normal, state.selectedSprite, state.pressedSprite, state.disabledSprite }, Is.All.Not.Null, button.name);
                Assert.That(state.highlightedSprite, Is.SameAs(state.selectedSprite), "ポインターを乗せたときも選択中の見た目にそろえる");

                // 通常: 枠 #3A22A6 6、影は真下に 8。
                AssertCapsule(normal.texture, w, h, Ink, 6 * 2, 8 * 2, button.name + " Normal");
                // 選択中（Focus）: 枠 #009DAB 7、影 10。
                AssertCapsule(state.selectedSprite.texture, w, h, new Color32(0x00, 0x9D, 0xAB, 255), 7 * 2, 10 * 2, button.name + " Focus");
                // 押下（Pressed）: 枠 #3A22A6 6、影 2。
                AssertCapsule(state.pressedSprite.texture, w, h, Ink, 6 * 2, 2 * 2, button.name + " Pressed");
                // 無効（Disabled）: 枠 #A19BC4 5、影なし、縞なし。
                AssertCapsule(state.disabledSprite.texture, w, h, new Color32(0xA1, 0x9B, 0xC4, 255), 5 * 2, 0, button.name + " Disabled");

                Assert.That(StripeEdges(state.disabledSprite.texture, w, h), Is.Zero, button.name + " Disabled の面は一色");
                foreach (var texture in new[] { normal.texture, state.selectedSprite.texture, state.pressedSprite.texture })
                    Assert.That(StripeEdges(texture, w, h), Is.GreaterThanOrEqualTo(4), button.name + " 縞");

                // 横のグラデーション: 左のほうが明るい橙、右のほうが濃い桃（縞の周期の平均で比べる）。
                Assert.That(MeanGreen(normal.texture, h, 20), Is.GreaterThan(MeanGreen(normal.texture, h, w - 20 - 108) + 0.06f), button.name);
            }
        }

        // 絵は (w, h + 20)。上から h 行が外形、その下が影の余白。row は上からの行。
        static Color32 Pixel(Texture2D texture, int x, int row) => texture.GetPixel(x, texture.height - 1 - row);

        static bool Near(Color32 a, Color32 b, int tolerance = 3) =>
            Mathf.Abs(a.r - b.r) <= tolerance && Mathf.Abs(a.g - b.g) <= tolerance && Mathf.Abs(a.b - b.b) <= tolerance;

        static void AssertCapsule(Texture2D texture, int w, int h, Color32 border, int borderWidth, int shadow, string label)
        {
            Assert.That(new Vector2Int(texture.width, texture.height), Is.EqualTo(new Vector2Int(w, h + 10 * 2)), label);
            Assert.That(texture.isReadable, Is.True, label);
            int middle = h / 2;
            // 角の半径は高さ÷2: 左端は真ん中の行だけが埋まり、左上の隅は透明。
            Assert.That(Pixel(texture, 0, middle).a, Is.EqualTo(255), label + " 左端");
            Assert.That(Pixel(texture, 0, h / 4).a, Is.LessThan(8), label + " 左上の隅");
            Assert.That(Pixel(texture, w / 2, 0).a, Is.EqualTo(255), label + " 上端");
            Assert.That(Pixel(texture, w - 1, h - h / 4).a, Is.LessThan(8), label + " 右下の隅");
            // 枠は外形を変えずに内側へ描く（左端の真ん中の行で、枠の色が borderWidth 画素続く）。
            int run = 0;
            while (run < w / 2 && Near(Pixel(texture, run, middle), border)) run++;
            Assert.That(run, Is.InRange(borderWidth - 1, borderWidth + 1), label + " 枠の太さ");
            // 影は外形の真下だけ（横にはずれない）。真ん中の列で、外形の下に shadow 画素。
            int below = 0;
            while (h + below < texture.height && Pixel(texture, w / 2, h + below).a > 200) below++;
            Assert.That(below, Is.InRange(shadow - 1, shadow + 1), label + " 影");
            if (shadow > 0) Assert.That(Near(Pixel(texture, w / 2, h + shadow / 2), Ink), Is.True, label + " 影の色");
        }

        // 外形の真ん中の行を、枠の内側（左右 16 画素の内）で左から右へ見て、白い縞の縁（急な色の変わり目）の数。
        // 横のグラデーションだけなら 1 画素あたり緑が 1 も動かないので、3 以上の段差を縞の縁と数える。
        static int StripeEdges(Texture2D texture, int w, int h)
        {
            int edges = 0, previous = Pixel(texture, 16, h / 2).g;
            for (int x = 17; x < w - 16; x++)
            {
                int green = Pixel(texture, x, h / 2).g;
                if (Mathf.Abs(green - previous) >= 3) edges++;
                previous = green;
            }
            return edges;
        }

        // 縞の周期（Canvas で 108 画素）の平均の緑。0〜1。
        static float MeanGreen(Texture2D texture, int h, int from)
        {
            float sum = 0f;
            for (int x = from; x < from + 108; x++) sum += Pixel(texture, x, h / 2).g / 255f;
            return sum / 108f;
        }

        [UnityTest]
        public IEnumerator ButtonFaceFollowsTheSelectableState()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var button = Find("Settings");
            var face = (Image)button.targetGraphic;
            var state = button.spriteState;
            var events = EventSystem.current;
            Assert.That(face.overrideSprite == null || face.overrideSprite == face.sprite, Is.True, "通常");

            events.SetSelectedGameObject(button.gameObject);
            Assert.That(face.overrideSprite, Is.SameAs(state.selectedSprite), "選択中");
            var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            Assert.That(face.overrideSprite, Is.SameAs(state.pressedSprite), "押下");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            events.SetSelectedGameObject(null);
            Assert.That(face.overrideSprite == null || face.overrideSprite == face.sprite, Is.True, "選択が外れたら通常に戻る");

            button.interactable = false;
            Assert.That(face.overrideSprite, Is.SameAs(state.disabledSprite), "無効");
            button.interactable = true;
            Assert.That(face.overrideSprite == null || face.overrideSprite == face.sprite, Is.True, "有効に戻ったら通常");
        }

        [UnityTest]
        public IEnumerator ClosingTheSettingsRestoresTheFaceOfTheCurrentState()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var button = Find("Settings");
            var face = (Image)button.targetGraphic;
            var selected = button.spriteState.selectedSprite;

            EventSystem.current.SetSelectedGameObject(button.gameObject);
            Assert.That(face.overrideSprite, Is.SameAs(selected));
            Click("Settings");
            // 重ねている間は、見た目を変えない（無効の絵にもならない）。
            Assert.That(face.overrideSprite, Is.SameAs(selected));
            Assert.That(Find("Play").transition, Is.EqualTo(Selectable.Transition.None));

            handler.Score.ForceNotify();
            yield return null;
            // 閉じた後は SpriteSwap に戻り、そのときの状態（フォーカスは外れている）の絵になる。
            Assert.That(button.transition, Is.EqualTo(Selectable.Transition.SpriteSwap));
            Assert.That(Find("Play").transition, Is.EqualTo(Selectable.Transition.SpriteSwap));
            Assert.That(face.overrideSprite == null || face.overrideSprite == face.sprite, Is.True);
            Assert.That(face.overrideSprite, Is.Not.SameAs(selected));

            // 戻った後も、選ぶ・押す・無効の絵が付く。
            EventSystem.current.SetSelectedGameObject(button.gameObject);
            Assert.That(face.overrideSprite, Is.SameAs(selected));
            Find("Play").interactable = false;
            Assert.That(((Image)Find("Play").targetGraphic).overrideSprite, Is.SameAs(Find("Play").spriteState.disabledSprite));
        }

        IObjectResolver Mount(IStartHandler handler, Transform parent = null)
        {
            var prefab = Resources.Load<StartView>("StartView");
            Assert.That(prefab, Is.Not.Null);
            view = Object.Instantiate(prefab, parent, false);
            var builder = new ContainerBuilder();
            builder.RegisterInstance(handler);
            builder.RegisterInstance(content).As<ISpriteResolver, IUiTextReader>();
            builder.RegisterStartView(view);
            return builder.Build();
        }

        Button Find(string name) => view.GetComponentsInChildren<Button>(true).Single(item => item.name == name);

        // ugui の FindSelectable が移動先を選ぶ条件と同じ。
        static bool CanBeSelected(Button button) =>
            Array.IndexOf(Selectable.allSelectablesArray, button) >= 0 && button.IsInteractable() &&
            button.navigation.mode != Navigation.Mode.None;

        string Score() => view.GetComponentsInChildren<TMP_Text>().Single(text => text.name == "Score").text;

        void Click(string name)
        {
            var button = view.GetComponentsInChildren<Button>().Single(item => item.name == name);
            var rect = (RectTransform)button.transform;
            var camera = view.GetComponent<Canvas>().worldCamera;
            var center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            Assert.That(camera.pixelRect.Contains(center), Is.True, name);
            var pointer = new PointerEventData(EventSystem.current) { position = center };
            var hits = new List<RaycastResult>();
            view.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(hits[0].gameObject, Is.SameAs(button.gameObject));
            ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        // StartIntroTests も使う。
        internal sealed class TitleContent : ISpriteResolver, IUiTextReader, IDisposable
        {
            public readonly Dictionary<string, string> Labels = new Dictionary<string, string>
            {
                [CommonUiTextKeys.Start] = "開始",
                [CommonUiTextKeys.Settings] = "設定",
                [CommonUiTextKeys.HighScore] = "ハイスコア"
            };

            public readonly Dictionary<string, Sprite> Art = new Dictionary<string, Sprite>
            {
                [CommonSlotIds.TitleLogo] = MakeSprite("LogoArt"),
                [CommonSlotIds.FireStanding] = MakeSprite("FireArt"),
                [CommonSlotIds.PotStanding] = MakeSprite(CommonSlotIds.PotStanding),
                [CommonSlotIds.TitleButton] = MakeSprite(CommonSlotIds.TitleButton)
            };

            static Sprite MakeSprite(string name)
            {
                var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f);
                sprite.name = name;
                return sprite;
            }

            public Sprite GetSprite(string slotId) => Art[slotId];
            public string GetText(string key) => Labels[key];
            public void Dispose()
            {
                foreach (var sprite in Art.Values) Object.Destroy(sprite);
            }
        }

        internal sealed class Handler : IStartHandler, IDisposable
        {
            public readonly ReactiveProperty<int> Score;
            public Observable<int> HighScore => Score.Select(value =>
            {
                Deliveries++;
                return value;
            });
            public UniTaskCompletionSource<SceneTransitionResult> Pending;
            public int Deliveries;
            public int OpenCalls;
            public int StartCalls;

            public Handler(int score) => Score = new ReactiveProperty<int>(score);
            public void OpenSettings() => OpenCalls++;

            public UniTask<SceneTransitionResult> StartGameAsync(CancellationToken ct)
            {
                StartCalls++;
                if (Pending != null) return Pending.Task;
                // 失敗から戻った同じ画面で設定も押せる。
                return UniTask.FromResult(SceneTransitionResult.Failed);
            }

            public void Dispose() => Score.Dispose();
        }
    }
}
