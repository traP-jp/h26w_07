using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
            Click("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                Assert.That(menu.gameObject.activeInHierarchy, Is.True);
                var buttons = view.GetComponentsInChildren<Button>();
                Assert.That(buttons, Has.Length.EqualTo(2));
                Assert.That(Score(), Is.EqualTo("850"));
                // 押せない状態でも、ボタンは灰色の半透明にならない。
                Assert.That(buttons.Select(button => button.image.canvasRenderer.GetColor()), Is.EqualTo(before));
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
            Assert.That(artwork.Count(sprite => sprite == content.Art["title.button"]), Is.EqualTo(2));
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
            // W47: 文字は TMP の共通フォント（Static の Font Asset）で出す。UI.Text と元の otf・ttf は使わない。
            Assert.That(view.GetComponentsInChildren<Text>(true), Is.Empty);
            var labels = view.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(labels, Has.Length.EqualTo(4));
            foreach (var label in labels)
                Assert.That(label.font.name, Is.EqualTo(label.name == "Score" ? "HudNumber SDF" : "Heading SDF"), label.name);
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
        public IEnumerator W20_04_ButtonGlyphsStayAboveTheDummySlotId()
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
                            Assert.That((point.y - rect.yMin) / rect.height, Is.InRange(0.22f, 1f), $"{button.name} {size.x}x{size.y}");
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
            // ロゴと火は割当済み、鍋とボタンはサービスが作ったダミーを受け取る。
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
                    CheckImage("Play", CommonSlotIds.TitleButton);
                    CheckImage("Settings", CommonSlotIds.TitleButton);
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
                    // 未納ボタンの下部には共通サービスがスロットIDを描く。
                    Assert.That(label.rectTransform.anchorMin.y, Is.GreaterThanOrEqualTo(0.22f));
                }
            }
            finally
            {
                Object.Destroy(parent);
            }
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
