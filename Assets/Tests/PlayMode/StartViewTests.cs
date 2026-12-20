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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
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
            Assert.That(covered, Has.Length.EqualTo(3));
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
                Assert.That(buttons, Has.Length.EqualTo(3));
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
            Click("HowToPlay");
            Find("HowToPlay").onClick.Invoke();
            Assert.That(view.transform.Find("HowToPlayOverlay"), Is.Null);
            foreach (var name in new[] { "Play", "Settings", "HowToPlay" })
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
        public IEnumerator PendingTransitionBlocksTheMenuUntilFailure()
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
            Find("HowToPlay").onClick.Invoke();
            Assert.That(view.transform.Find("HowToPlayOverlay"), Is.Null);

            handler.Pending = null;
            transition.TrySetResult(SceneTransitionResult.Failed);
            yield return null;
            Click("Play");
            Click("Settings");
            Assert.That(handler.StartCalls, Is.EqualTo(2));
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CancelingTheTransitionRestoresHowToPlayButSuccessKeepsItLocked()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            handler.Pending = new UniTaskCompletionSource<SceneTransitionResult>();
            Click("Play");
            handler.Pending.TrySetResult(SceneTransitionResult.Canceled);
            yield return null;
            Click("HowToPlay");
            yield return null;
            Click("Close");
            handler.Pending = new UniTaskCompletionSource<SceneTransitionResult>();
            Click("Play");
            handler.Pending.TrySetResult(SceneTransitionResult.Success);
            yield return null;
            Find("HowToPlay").onClick.Invoke();
            Assert.That(Part("HowToPlayOverlay").gameObject.activeSelf, Is.False);
            Assert.That(Find("HowToPlay").IsInteractable(), Is.False);
            Assert.That(handler.StartCalls, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator HowToPlayBlocksTheTitleUntilCloseOrCancelAndReusesThePanel()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var events = EventSystem.current;
            var menu = view.GetComponentsInChildren<Button>();
            var open = Find("HowToPlay");
            Assert.That(view.transform.Find("HowToPlayOverlay"), Is.Null);
            Transform overlay = null;
            foreach (string path in new[] { "CloseX", "Close", "Cancel", "CancelAfterSelectingX" })
            {
                Click("HowToPlay");
                yield return null;
                var current = view.transform.Find("HowToPlayOverlay");
                if (overlay == null) overlay = current;
                Assert.That(current, Is.SameAs(overlay));
                Assert.That(overlay.gameObject.activeSelf, Is.True);
                Assert.That(overlay.GetComponentsInChildren<Button>(), Has.Length.EqualTo(2));
                Assert.That(events.currentSelectedGameObject, Is.SameAs(Find("Close").gameObject));
                Assert.That(menu.Select(b => b.IsInteractable()), Is.All.False);
                foreach (var button in menu)
                {
                    var pointer = PointerAtCenter(button);
                    var hits = new List<RaycastResult>();
                    view.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
                    Assert.That(hits[0].gameObject, Is.SameAs(overlay.gameObject));
                    ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                    ExecuteEvents.Execute(button.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
                    // リスナーを直接呼び出す連打も Presenter で遮断する。
                    button.onClick.Invoke();
                }
                handler.Score.ForceNotify();
                Assert.That(Score(), Is.EqualTo("850"));
                Assert.That(handler.OpenCalls, Is.Zero);
                Assert.That(handler.StartCalls, Is.Zero);
                Assert.That(menu.Select(b => b.IsInteractable()), Is.All.False);
                Assert.That(overlay.gameObject.activeSelf, Is.True);

                if (path == "Cancel" || path == "CancelAfterSelectingX")
                {
                    // 余白で選択が外れても、外部から × が選ばれても、Cancel は Close で受ける。
                    events.SetSelectedGameObject(path == "Cancel" ? null : Find("CloseX").gameObject);
                    yield return null;
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(Find("Close").gameObject));
                    var cancel = new BaseEventData(events);
                    ExecuteEvents.Execute(events.currentSelectedGameObject, cancel, ExecuteEvents.cancelHandler);
                    Assert.That(cancel.used, Is.True);
                }
                else Click(path);
                Assert.That(overlay.gameObject.activeSelf, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(open.gameObject));
                Assert.That(menu.Select(b => b.IsInteractable()), Is.All.True);
                Assert.That(menu.Select(b => b.transition), Is.All.EqualTo(Selectable.Transition.SpriteSwap));
            }
            Click("Settings");
            Assert.That(handler.OpenCalls, Is.EqualTo(1));
            handler.Score.ForceNotify();
            Click("Play");
            Assert.That(handler.StartCalls, Is.EqualTo(1));
        }

        internal static IEnumerator PressAndRelease<TState>(InputDevice device, TState pressed)
            where TState : struct, IInputStateTypeInfo
        {
            InputSystem.QueueStateEvent(device, pressed);
            yield return null;
            InputSystem.QueueStateEvent(device, default(TState));
            yield return null;
        }

        [UnityTest]
        public IEnumerator KeyboardAndGamepadRecoverTitleFocusAndStayInsideTheOpenPanel()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var events = EventSystem.current;
            Assert.That(events.currentInputModule, Is.InstanceOf<InputSystemUIInputModule>());
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.EnableDevice(keyboard);
                InputSystem.EnableDevice(gamepad);
                InputSystem.EnableDevice(mouse);
                events.SetSelectedGameObject(null);
                yield return Press(Key.UpArrow, "Settings");
                yield return ClickBackground();
                Assert.That(events.currentSelectedGameObject, Is.Null);
                yield return Pad(GamepadButton.DpadDown, "Play");
                yield return Press(Key.UpArrow, "Settings");
                yield return Press(Key.RightArrow, "HowToPlay");
                yield return Press(Key.LeftArrow, "Settings");
                yield return Press(Key.RightArrow, "HowToPlay");
                yield return Press(Key.DownArrow, "Play");
                yield return Press(Key.UpArrow, "Settings");
                yield return Press(Key.RightArrow, "HowToPlay");
                yield return Press(Key.Enter, "Close");
                Assert.That(Find("Close").transform.Find("Ring"), Is.Null);
                yield return Press(Key.UpArrow, "Close");
                yield return Press(Key.RightArrow, "Close");
                yield return Press(Key.DownArrow, "Close");
                yield return Press(Key.Escape, "HowToPlay");
                yield return Pad(GamepadButton.South, "Close");
                Assert.That(Find("Close").transform.Find("Ring"), Is.Null);
                yield return Pad(GamepadButton.DpadUp, "Close");
                yield return ClickBackground();
                Assert.That(events.currentSelectedGameObject, Is.SameAs(Find("Close").gameObject));
                yield return Pad(GamepadButton.East, "HowToPlay");
                yield return Press(Key.Enter, "Close");
                yield return Press(Key.Enter, "HowToPlay");
                Assert.That(handler.StartCalls, Is.Zero);
                Assert.That(handler.OpenCalls, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(gamepad);
                InputSystem.RemoveDevice(keyboard);
            }

            IEnumerator ClickBackground()
            {
                var camera = view.GetComponent<Canvas>().worldCamera;
                var point = Rect.NormalizedToPoint(camera.pixelRect, new Vector2(0.9f, 0.9f));
                var state = new MouseState { position = point };
                InputSystem.QueueStateEvent(mouse, state);
                yield return null;
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, false));
                yield return null;
            }

            IEnumerator Press(Key key, string expected)
            {
                yield return PressAndRelease(keyboard, new KeyboardState(key));
                Assert.That(events.currentSelectedGameObject, Is.SameAs(Find(expected).gameObject), key.ToString());
            }

            IEnumerator Pad(GamepadButton button, string expected)
            {
                yield return PressAndRelease(gamepad, new GamepadState().WithButton(button));
                Assert.That(events.currentSelectedGameObject, Is.SameAs(Find(expected).gameObject), button.ToString());
            }
        }

        [UnityTest]
        public IEnumerator HowToPlayCloseButtonsHaveTransparentTargetsWithoutFocusRings()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Click("HowToPlay");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var overlay = Part("HowToPlayOverlay").gameObject;
            AssertButton("Close", -24f);
            AssertButton("CloseX", 0f);
            Assert.That(Part("CloseLabel").GetComponent<TMP_Text>().characterSpacing, Is.EqualTo(12f));

            void AssertButton(string name, float padding)
            {
                var button = Find(name);
                Assert.That(button.transition, Is.EqualTo(Selectable.Transition.None), name);
                Assert.That(button.navigation.mode, Is.EqualTo(Navigation.Mode.None), name);
                var target = button.GetComponent<Image>();
                Assert.That(button.targetGraphic, Is.SameAs(target), name);
                Assert.That(target.color, Is.EqualTo(Color.clear), name);
                Assert.That(target.raycastPadding, Is.EqualTo(Vector4.one * padding), name);
                Assert.That(button.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget),
                    Is.EqualTo(new[] { target }), name);

                Assert.That(button.transform.Find("Ring"), Is.Null, name);
                // 外形から 12 離れた点は Close のみが拾い、36 離れればどちらも暗幕が受ける。
                var rect = target.rectTransform;
                foreach (float distance in new[] { 12f, 36f })
                {
                    var point = rect.TransformPoint(new Vector3(rect.rect.xMax + distance, 0f));
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        position = RectTransformUtility.WorldToScreenPoint(view.GetComponent<Canvas>().worldCamera, point)
                    };
                    var hits = new List<RaycastResult>();
                    view.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
                    Assert.That(hits, Is.Not.Empty, $"{name} +{distance} at {pointer.position}, {Screen.width}x{Screen.height}");
                    Assert.That(hits[0].gameObject, Is.SameAs(distance < -padding ? button.gameObject : overlay), name);
                }
            }
        }

        [UnityTest]
        public IEnumerator HowToPlayCloseButtonsTrackPointerFocusAndResetOnHide()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            var events = EventSystem.current;
            foreach (var name in new[] { "Close", "CloseX" })
            {
                Click("HowToPlay");
                var button = Find(name);
                var go = button.gameObject;
                var rest = button.transform.Cast<RectTransform>().ToDictionary(t => t.name, t => t.anchoredPosition);
                float drop = name == "Close" ? 6f : 0f;
                if (name == "Close")
                    Assert.That(rest.Keys, Is.EquivalentTo(new[] { "Shadow", "Border", "Face", "CloseLabel" }));
                else
                    Assert.That(rest.Keys, Is.EquivalentTo(new[] { "Border", "Face", "Cross" }));

                var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Right };
                events.SetSelectedGameObject(null);
                events.SetSelectedGameObject(go, pointer);
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerEnterHandler);
                AssertVisual(1.055f, 0f);
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerDownHandler);
                AssertVisual(1.055f, 0f);

                pointer.button = PointerEventData.InputButton.Left;
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerDownHandler);
                AssertVisual(0.96f, drop);
                pointer.pointerPress = go;
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerExitHandler);
                AssertVisual(1f, 0f);
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerEnterHandler);
                AssertVisual(0.96f, drop);
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerUpHandler);
                AssertVisual(1.055f, 0f);
                pointer.pointerPress = null;
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerExitHandler);
                AssertVisual(1f, 0f);

                events.SetSelectedGameObject(null);
                button.Select();
                AssertVisual(1f, 0f);
                events.SetSelectedGameObject(null);
                button.Select();
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(go, pointer, ExecuteEvents.pointerDownHandler);
                AssertVisual(0.96f, drop);
                // 押したまま閉じても次の表示に状態を持ち越さない。
                button.onClick.Invoke();
                AssertVisual(1f, 0f);
                Click("HowToPlay");
                AssertVisual(1f, 0f);
                // 再表示した Canvas のレイキャスト対象が更新されてからクリックする。
                yield return null;
                Click(name);

                void AssertVisual(float scale, float lowered)
                {
                    Assert.That(button.transform.localScale, Is.EqualTo(new Vector3(scale, scale, 1f)), name);
                    foreach (RectTransform child in button.transform)
                    {
                        var offset = child.name == "Shadow" ? Vector2.zero : Vector2.down * lowered;
                        Assert.That(child.anchoredPosition, Is.EqualTo(rest[child.name] + offset), $"{name}/{child.name}");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator HowToPlayCloseMatchesSettingsWithMouse()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Click("HowToPlay");
            yield return null;
            var close = Find("Close");
            var template = Resources.Load<GameObject>("SettingsView").transform.Find("Overlay/Panel/Controls/Close");
            var reference = Object.Instantiate(template.gameObject);
            var module = (InputSystemUIInputModule)EventSystem.current.currentInputModule;
            var mouse = InputSystem.AddDevice<Mouse>();
            using var actions = new DefaultInputActions();
            var point = InputActionReference.Create(actions.UI.Point);
            var click = InputActionReference.Create(actions.UI.Click);
            var oldPoint = module.point;
            var oldClick = module.leftClick;
            try
            {
                InputSystem.EnableDevice(mouse);
                actions.devices = new InputDevice[] { mouse };
                module.point = point;
                module.leftClick = click;
                var pointer = PointerAtCenter(close);
                var state = new MouseState { position = pointer.position };
                InputState.Change(mouse, new MouseState { position = Vector2.zero }, InputUpdateType.Dynamic);
                yield return null;
                Compare(1f);
                InputState.Change(mouse, state, InputUpdateType.Dynamic);
                yield return null;
                Assert.That(module.GetLastRaycastResult(mouse.deviceId).gameObject, Is.SameAs(close.gameObject));
                ExecuteEvents.Execute(reference, pointer, ExecuteEvents.pointerEnterHandler);
                Compare(1.055f);
                InputState.Change(mouse, state.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
                yield return null;
                ExecuteEvents.Execute(reference, pointer, ExecuteEvents.pointerDownHandler);
                Compare(0.96f);
                InputState.Change(mouse, state.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
                yield return null;
                Assert.That(close.gameObject.activeInHierarchy, Is.False);
                Assert.That(close.transform.localScale, Is.EqualTo(Vector3.one));
            }
            finally
            {
                module.point = oldPoint;
                module.leftClick = oldClick;
                InputSystem.RemoveDevice(mouse);
                Object.Destroy(point);
                Object.Destroy(click);
                Object.Destroy(reference);
            }

            void Compare(float scale)
            {
                Assert.That(close.transform.localScale.x, Is.EqualTo(scale));
                Assert.That(close.transform.localScale, Is.EqualTo(reference.transform.localScale));
                foreach (var part in new[] { "Shadow", "Border", "Face", "CloseLabel" })
                {
                    var expected = reference.transform.Find(part == "CloseLabel" ? "Caption" : part);
                    var actual = close.transform.Find(part);
                    Assert.That(actual.localScale, Is.EqualTo(expected.localScale), part);
                    Assert.That(((RectTransform)actual).anchoredPosition,
                        Is.EqualTo(((RectTransform)expected).anchoredPosition), part);
                }
            }
        }

        [UnityTest]
        public IEnumerator HowToPlayUsesCatalogTextAndSharedGlyphs()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            Click("HowToPlay");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var panel = Part("HowToPlayPanel");
            var labels = panel.GetComponentsInChildren<TMP_Text>();
            var expected = content.Labels.Where(p => p.Key.StartsWith("ui.how_to_play", StringComparison.Ordinal))
                .Select(p => p.Value).Concat(new[] { "または", "閉じる" });
            Assert.That(labels.Select(label => label.text), Is.EquivalentTo(expected));
            AssertHowToPlayLayout(panel);
            foreach (var label in labels)
            {
                var heading = label.name is "Title" or "Role" or "Heading" or "CloseLabel";
                Assert.That(label.font.name, Is.EqualTo(heading ? "Pop SDF" : "Body SDF"), label.text);
                Assert.That(label.text, Does.Not.Contain("⇧"));
                label.ForceMeshUpdate();
                Assert.That(label.textInfo.lineCount, Is.EqualTo(1), label.text);
                Assert.That(label.isTextOverflowing, Is.False, label.text);
                for (int i = 0; i < label.textInfo.characterCount; i++)
                {
                    var info = label.textInfo.characterInfo[i];
                    if (char.IsWhiteSpace(info.character)) continue;
                    Assert.That(info.fontAsset, Is.SameAs(label.font), label.text);
                    Assert.That(info.isVisible, Is.True, label.text);
                    Assert.That(info.character, Is.EqualTo(label.text[i]), label.text);
                }
            }
        }

        void AssertHowToPlayLayout(RectTransform panel)
        {
            // Figma 11-1 の親の左上から測る。同名のキーや機器は兄弟順に依存せず、表示位置で区別する。
            RectTransform At(Transform parent, string name, float x, float y)
            {
                var center = new Vector2(x, -y) * Figma;
                var matches = parent.Cast<RectTransform>().Where(child => child.name == name &&
                    Vector2.Distance(child.anchoredPosition, center) < 0.6f * Figma).ToArray();
                Assert.That(matches, Has.Length.EqualTo(1), $"{parent.name}/{name} ({x}, {y})");
                var rect = matches[0];
                Assert.That(rect.anchorMin, Is.EqualTo(Vector2.up), name);
                Assert.That(rect.anchorMax, Is.EqualTo(Vector2.up), name);
                Assert.That(rect.pivot, Is.EqualTo(Vector2.one * 0.5f), name);
                return rect;
            }

            RectTransform Box(Transform parent, string name, float left, float top, float width, float height)
            {
                var rect = At(parent, name, left + width / 2, top + height / 2);
                Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(width, height) * Figma), name);
                return rect;
            }

            void Label(Transform parent, string name, float x, float y, string key)
            {
                var label = At(parent, name, x, y).GetComponent<TMP_Text>();
                Assert.That(label.text, Is.EqualTo(content.GetText(key)), $"{parent.name}/{name} ({x}, {y})");
            }

            void Keycap(Transform control, float x, float y, float width, float height, string key)
            {
                var cap = Box(control, "Keycap", x - width / 2, y - height / 2, width, height);
                Label(cap, "KeyLabel", width / 2, height / 2, key);
            }

            Label(panel, "Title", 556.8f, 65, CommonUiTextKeys.HowToPlay);
            var pan = Box(panel, "PanCard", 48, 152, 496, 484);
            Label(pan, "Role", 271, 52, CommonUiTextKeys.HowToPlayPanRole);
            var movePan = Box(pan, "MovePan", 25, 97, 446, 174);
            Label(movePan, "Heading", 223, 26, CommonUiTextKeys.HowToPlayMovePan);
            Label(movePan, "Description", 223, 156, CommonUiTextKeys.HowToPlayMovePanDescription);
            Keycap(movePan, 223, 72.5f, 42, 38, CommonUiTextKeys.HowToPlayKeyW);
            Keycap(movePan, 175, 116.5f, 42, 38, CommonUiTextKeys.HowToPlayKeyA);
            Keycap(movePan, 223, 116.5f, 42, 38, CommonUiTextKeys.HowToPlayKeyS);
            Keycap(movePan, 271, 116.5f, 42, 38, CommonUiTextKeys.HowToPlayKeyD);

            var transfer = Box(pan, "Transfer", 25, 287, 446, 174);
            Label(transfer, "Heading", 223, 44, CommonUiTextKeys.HowToPlayTransfer);
            Label(transfer, "Description", 223, 139, CommonUiTextKeys.HowToPlayTransferDescription);
            var shift = Box(transfer, "Keycap", 129, 70.5f, 188, 48);
            Label(shift, "KeyLabel", 107, 24, CommonUiTextKeys.HowToPlayKeyShift);
            Assert.That(Box(shift, "ShiftArrow", 44, 13, 16, 22).GetComponent<Image>().sprite, Is.Not.Null);

            var fire = Box(panel, "FireCard", 570, 152, 496, 484);
            Label(fire, "Role", 271, 52, CommonUiTextKeys.HowToPlayFireRole);
            var moveFire = Box(fire, "MoveFire", 25, 97, 446, 174);
            Label(moveFire, "Heading", 223, 22, CommonUiTextKeys.HowToPlayMoveFire);
            Label(moveFire, "Description", 223, 161, CommonUiTextKeys.HowToPlayMoveFireDescription);
            Keycap(moveFire, 140.5f, 75, 38, 34, CommonUiTextKeys.HowToPlayKeyUp);
            Keycap(moveFire, 97.5f, 114, 38, 34, CommonUiTextKeys.HowToPlayKeyLeft);
            Keycap(moveFire, 140.5f, 114, 38, 34, CommonUiTextKeys.HowToPlayKeyDown);
            Keycap(moveFire, 183.5f, 114, 38, 34, CommonUiTextKeys.HowToPlayKeyRight);
            Label(moveFire, "Or", 247.5f, 94.5f, CommonUiTextKeys.HowToPlayOr);
            Label(moveFire, "Device", 330, 131, CommonUiTextKeys.HowToPlayStick);

            var heat = Box(fire, "AdjustHeat", 25, 287, 446, 174);
            Label(heat, "Heading", 223, 22, CommonUiTextKeys.HowToPlayAdjustHeat);
            Label(heat, "Description", 223, 160, CommonUiTextKeys.HowToPlayAdjustHeatDescription);
            Label(heat, "Device", 146, 130, CommonUiTextKeys.HowToPlayScroll);
            Label(heat, "Or", 228.5f, 94.5f, CommonUiTextKeys.HowToPlayOr);
            Label(heat, "Device", 305.5f, 130, CommonUiTextKeys.HowToPlayKnob);
            var close = Box(panel, "Close", 427, 684, 260, 88);
            var caption = close.Find("CloseLabel").GetComponent<TMP_Text>();
            Assert.That(caption.text, Is.EqualTo(content.GetText(CommonUiTextKeys.Close)));
            Assert.That(caption.rectTransform.anchorMin, Is.EqualTo(new Vector2(0.05f, 0.08f)));
            Assert.That(caption.rectTransform.anchorMax, Is.EqualTo(new Vector2(0.95f, 0.92f)));
        }

        [UnityTest]
        public IEnumerator DisposingTheScopeDisconnectsOpenAndCloseButtons()
        {
            using var handler = new Handler(850);
            Button.ButtonClickedEvent open, close;
            RectTransform overlay;
            using (Mount(handler))
            {
                yield return null;
                Click("HowToPlay");
                close = Find("Close").onClick;
                open = Find("HowToPlay").onClick;
                overlay = Part("HowToPlayOverlay");
            }
            Assert.That(overlay.gameObject.activeSelf, Is.False);
            close.Invoke();
            open.Invoke();
            handler.Score.Value = 100;
            Assert.That(Score(), Is.EqualTo("850"));
            Assert.That(overlay.gameObject.activeSelf, Is.False);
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
            Assert.That(labels, Has.Count.EqualTo(5));
            Assert.That(labels, Does.Contain("ハイスコア"));
            Assert.That(labels, Does.Contain("開始"));
            Assert.That(labels, Does.Contain("設定"));
            Assert.That(labels, Does.Contain("操作方法"));
        }

        [UnityTest]
        public IEnumerator LabelsUseTheSharedTmpFonts()
        {
            using var handler = new Handler(850);
            using var scope = Mount(handler);
            yield return null;
            // タイトルのボタンの文字（名前は Caption）は Body SDF（Zen Maru Gothic、W78）、「最高得点」とその数字は Pop SDF（W72）。
            // UI.Text と元の otf・ttf は使わない。Awake の SetFonts の後（1フレーム待った後）でも変わらない。
            Assert.That(view.GetComponentsInChildren<Text>(true), Is.Empty);
            var labels = view.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(labels, Has.Length.EqualTo(5));
            foreach (var label in labels)
            {
                var expected = label.name == "Caption" ? "Body SDF" : "Pop SDF";
                Assert.That(label.font.name, Is.EqualTo(expected), label.name);
                // 文字にふち・影は付けない（Font Asset の既定のマテリアルのまま）。
                Assert.That(label.fontSharedMaterial, Is.SameAs(label.font.material), label.name);
                Assert.That((Color32)label.color, Is.EqualTo(new Color32(0x3A, 0x22, 0xA6, 255)), label.name);
            }
            Assert.That(labels.Count(label => label.name == "Caption"), Is.EqualTo(3));
            // ボタンの文字の字間は文字数で決める（W82）。開始・設定は 12、操作方法は 8。詳しくは W82_ の試験が見る。
            foreach (var caption in labels.Where(label => label.name == "Caption"))
                Assert.That(caption.characterSpacing, Is.EqualTo(caption.text == "操作方法" ? 8f : 12f), caption.name);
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
            Assert.That(captions, Has.Length.EqualTo(3));
            foreach (var caption in captions)
            {
                Assert.That(caption.characterSpacing, Is.EqualTo(caption.text == "操作方法" ? 8f : 12f), caption.text);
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
            content.Labels[CommonUiTextKeys.HowToPlay] = "操作方法を開く";
            content.Labels[CommonUiTextKeys.Close] = "画面を閉じる";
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
            Click("HowToPlay");
            Assert.That(Part("CloseLabel").GetComponent<TMP_Text>().characterSpacing, Is.EqualTo(5f));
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
                    foreach (var name in new[] { "Logo", "High Score", "Score", "Play", "Settings", "HowToPlay" })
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
                    Click("HowToPlay");
                    yield return null;
                    Part("HowToPlayPanel").GetWorldCorners(corners);
                    foreach (var corner in corners)
                        Assert.That(viewports[i].Contains(display.WorldToScreenPoint(corner)), Is.True);
                    Click("CloseX");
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
                    Assert.That(buttons, Has.Length.EqualTo(3));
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

                    Find("HowToPlay").onClick.Invoke();
                    Canvas.ForceUpdateCanvases();
                    var panel = Part("HowToPlayPanel");
                    Assert.That(Part("FireCard").anchoredPosition.x - Part("PanCard").anchoredPosition.x,
                        Is.EqualTo((496 + 26) * Figma));
                    foreach (var label in panel.GetComponentsInChildren<TMP_Text>())
                    {
                        label.ForceMeshUpdate();
                        Assert.That(label.isTextOverflowing, Is.False, $"{label.text} {size}");
                        var parent = (RectTransform)label.transform.parent;
                        foreach (var vertex in label.mesh.vertices)
                        {
                            var local = parent.InverseTransformPoint(label.transform.TransformPoint(vertex));
                            Assert.That(parent.rect.Contains(local), Is.True, $"{label.text} {size} {local}");
                        }
                    }
                    Find("Close").onClick.Invoke();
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
                Assert.That(buttons, Has.Length.EqualTo(3));
                foreach (var button in buttons)
                {
                    var label = button.GetComponentInChildren<TMP_Text>();
                    Assert.That(label.font != null, Is.True, button.name);
                    Assert.That(label.text, Is.EqualTo(button.name == "Play" ? "開始" : button.name == "Settings" ? "設定" : "操作方法"));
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

            AssertNear(FigmaCenter("HowToPlayPop"), 499.5f, 698f, "HowToPlayPop");
            Assert.That(Part("HowToPlay").sizeDelta, Is.EqualTo(new Vector2(225, 92) * Figma));
            var settings = Part("SettingsPop");
            var howToPlay = Part("HowToPlayPop");
            Assert.That(howToPlay.anchoredPosition.x - settings.anchoredPosition.x -
                (settings.sizeDelta.x + howToPlay.sizeDelta.x) / 2, Is.EqualTo(20 * Figma));
            Assert.That(view.GetComponentsInChildren<Button>(), Has.Length.EqualTo(3));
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
            Assert.That(hits, Is.EquivalentTo(new[] { "Play", "Settings", "HowToPlay" }));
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

        PointerEventData PointerAtCenter(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var camera = view.GetComponent<Canvas>().worldCamera;
            var center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            Assert.That(camera.pixelRect.Contains(center), Is.True, button.name);
            return new PointerEventData(EventSystem.current) { position = center };
        }

        void Click(string name)
        {
            var button = view.GetComponentsInChildren<Button>().Single(item => item.name == name);
            var pointer = PointerAtCenter(button);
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
                [CommonUiTextKeys.HighScore] = "ハイスコア",
                [CommonUiTextKeys.Close] = "閉じる",
                [CommonUiTextKeys.HowToPlay] = "操作方法",
                [CommonUiTextKeys.HowToPlayPanRole] = "フライパン担当",
                [CommonUiTextKeys.HowToPlayFireRole] = "炎・火力担当",
                [CommonUiTextKeys.HowToPlayMovePan] = "フライパンの移動",
                [CommonUiTextKeys.HowToPlayMovePanDescription] = "キーボード W・A・S・D で上下左右に移動",
                [CommonUiTextKeys.HowToPlayTransfer] = "受け取り・受け渡し",
                [CommonUiTextKeys.HowToPlayTransferDescription] = "受け取り口で受け取り ／ 納品口で受け渡し",
                [CommonUiTextKeys.HowToPlayMoveFire] = "炎の移動",
                [CommonUiTextKeys.HowToPlayMoveFireDescription] = "矢印キー または 物理デバイスのスティック",
                [CommonUiTextKeys.HowToPlayAdjustHeat] = "火力の調整",
                [CommonUiTextKeys.HowToPlayAdjustHeatDescription] = "マウススクロール または 物理デバイスの可変抵抗",
                [CommonUiTextKeys.HowToPlayStick] = "スティック",
                [CommonUiTextKeys.HowToPlayScroll] = "スクロール",
                [CommonUiTextKeys.HowToPlayKnob] = "つまみ",
                [CommonUiTextKeys.HowToPlayOr] = "または",
                [CommonUiTextKeys.HowToPlayKeyW] = "W",
                [CommonUiTextKeys.HowToPlayKeyA] = "A",
                [CommonUiTextKeys.HowToPlayKeyS] = "S",
                [CommonUiTextKeys.HowToPlayKeyD] = "D",
                [CommonUiTextKeys.HowToPlayKeyShift] = "左 Shift",
                [CommonUiTextKeys.HowToPlayKeyUp] = "↑",
                [CommonUiTextKeys.HowToPlayKeyLeft] = "←",
                [CommonUiTextKeys.HowToPlayKeyDown] = "↓",
                [CommonUiTextKeys.HowToPlayKeyRight] = "→"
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
