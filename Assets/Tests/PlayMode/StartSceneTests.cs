using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Settings;
using Hackathon26Win07.Start;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class StartSceneTests
    {
        // 次の Prefab テストの方向入力をこのシーンの StartView が受け取らないようにする。
        [UnityTearDown]
        public IEnumerator CloseScenes() => GameSceneSteps.CloseScenes();

        sealed class Navigation : ISceneNavigator
        {
            public int Requests { get; private set; }
            public SceneTransitionResult Result = SceneTransitionResult.Success;

            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct)
            {
                Requests++;
                return UniTask.FromResult(Result);
            }

            public UniTask<SceneTransitionResult> GoToStartAsync(CancellationToken ct) =>
                throw new System.InvalidOperationException();

            public UniTask<SceneTransitionResult> GoToResultAsync(CancellationToken ct) =>
                throw new System.InvalidOperationException();
        }

        static T Control<TView, T>(string name) where TView : Component where T : Component =>
            Object.FindFirstObjectByType<TView>().GetComponentsInChildren<T>().Single(item => item.name == name);

        internal static void Click<TView>(string name) where TView : Component
        {
            var button = Control<TView, Button>(name);
            Assert.That(button.IsInteractable(), Is.True, name);
            button.onClick.Invoke();
        }

        static void ClickAtCenter<TView>(string name) where TView : Component
        {
            var button = Control<TView, Button>(name);
            Assert.That(button.IsInteractable(), Is.True, name);
            // 別の Canvas の透明な要素に入力を奪われていないことも確認する。
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var canvas = button.GetComponentInParent<Canvas>();
            Assert.That(canvas != null, Is.True, $"{name} の親に Canvas がありません");
            var camera = canvas.rootCanvas.worldCamera;
            Assert.That(camera != null, Is.True, $"{name} のルート Canvas にカメラが設定されていません");
            var graphic = button.targetGraphic;
            Assert.That(graphic != null, Is.True, $"{name} の Button に Target Graphic が設定されていません");
            var center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            var events = EventSystem.current;
            Assert.That(events, Is.Not.Null, name);
            var pointer = new PointerEventData(events) { position = center };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, $"{name} center={center}, camera={camera.pixelRect}, depth={graphic.depth}");
            var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.That(target, Is.SameAs(button.gameObject), name);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
            if (button.navigation.mode != UnityEngine.UI.Navigation.Mode.None) Assert.That(events.currentSelectedGameObject, Is.SameAs(target), name);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        }

        // 登場の動きが終わり、タイトルのボタンにポインターが届くようになるまで待つ（実時間の固定待ちにしない）。
        internal static IEnumerator WaitForTitleButtons()
        {
            var buttons = new[] { "Play", "Settings", "HowToPlay" }.Select(Control<StartView, Button>).ToArray();
            return GameSceneSteps.WaitUntil(() => buttons.All(button => button.IsInteractable() &&
                button.GetComponentInParent<CanvasGroup>().blocksRaycasts), "タイトルのボタンが押せる状態になりません。");
        }

        static IEnumerator LoadTitle(Navigation navigation)
        {
            using (LifetimeScope.Enqueue(builder => builder.RegisterInstance<ISceneNavigator>(navigation)))
                yield return SceneManager.LoadSceneAsync("Start");
            yield return null;
            yield return WaitForTitleButtons();
        }

        [Test]
        public void ValidatedLessonCanOnlyBeUsedOnce()
        {
            var repository = new PracticeRepository();
            Assert.That(repository.Consume(), Is.Null);
            repository.Request.Validate();
            repository.Request.Pending = true;
            var first = repository.Consume();
            Assert.That(first, Is.Not.Null);
            Assert.That(repository.Consume(), Is.Null);
            repository.Request.Validate();
            repository.Request.Pending = true;
            repository.Request.Pending = false;
            Assert.That(repository.Consume(), Is.Null);
            repository.Request.Validate();
            repository.Request.Pending = true;
            Assert.That(repository.Consume(), Is.Not.SameAs(first));
        }

        [TestCase(6, "controls", "pot")]
        [TestCase(8, "pages", "sear temperature burn")]
        [TestCase(10, "pages", "bug pause")]
        [TestCase(13, "pages", "resume recap")]
        [TestCase(14, "controls", "pot interact interact")]
        public void RejectBrokenPracticeStep(int number, string field, string keys)
        {
            var ex = Assert.Throws<System.FormatException>(() =>
                PracticeRepository.Parse(ChangedStep(number, field, keys)));
            Assert.That(ex.Message, Does.Contain($"S{number:00}").And.Contain(field));
        }

        static string ChangedStep(int number, string field, string keys)
        {
            string data = Resources.Load<TextAsset>("Tutorial/scenario").text;
            int index = data.IndexOf($"\"S{number:00}\"", System.StringComparison.Ordinal);
            int start = data.IndexOf('[', data.IndexOf($"\"{field}\"", index, System.StringComparison.Ordinal));
            int end = data.IndexOf(']', start);
            return data.Substring(0, start) + "[\"" + keys.Replace(" ", "\",\"") + "\"]" + data.Substring(end + 1);
        }

        [UnityTest]
        public IEnumerator RetryPracticeOnSameTitleAfterInvalidScenario()
        {
            int reads = 0;
            var navigation = new Navigation();
            var request = new PracticeRequest(() =>
            {
                if (++reads == 1) PracticeRepository.Parse(ChangedStep(6, "controls", "pot"));
                else PracticeRepository.Load();
            });
            using (LifetimeScope.Enqueue(builder => builder.RegisterInstance(request)))
                yield return LoadTitle(navigation);
            yield return WaitForTitleButtons();
            var button = Control<StartView, Button>("Practice");
            LogAssert.Expect(LogType.Warning, "[Practice] Tutorial/scenario S06.controls");
            ClickAtCenter<StartView>("Practice");
            yield return null;
            Assert.That(request.Pending, Is.False);
            Assert.That(navigation.Requests, Is.Zero);
            Assert.That(button.IsInteractable(), Is.True);
            ClickAtCenter<StartView>("Practice");
            Assert.That(reads, Is.EqualTo(2));
            Assert.That(navigation.Requests, Is.EqualTo(1));
            Assert.That(request.Pending, Is.True);
            Assert.That(button.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("ちゅーとりある"));
        }

        [UnityTest]
        public IEnumerator PracticeAndSettingsShareTheRowAboveTheLargeStartButton()
        {
            yield return LoadTitle(new Navigation());
            yield return WaitForTitleButtons();
            Canvas.ForceUpdateCanvases();
            var practice = Control<StartView, Button>("Practice");
            var rect = (RectTransform)practice.transform;
            var face = (Image)practice.targetGraphic;
            var row = (RectTransform)rect.parent;
            var left = (RectTransform)Control<StartView, Button>("Settings").transform.parent;
            var start = (RectTransform)Control<StartView, Button>("Play").transform;
            var bottom = (RectTransform)start.parent;
            Assert.That(row.anchoredPosition, Is.EqualTo(new Vector2(1156, left.anchoredPosition.y)));
            Assert.That(left.anchoredPosition, Is.EqualTo(new Vector2(518, -1396)));
            Assert.That(bottom.anchoredPosition, Is.EqualTo(new Vector2(904, -1778)));
            Assert.That(start.rect.size, Is.EqualTo(new Vector2(1204, 400)));
            foreach (var button in new[] { practice, left.GetComponentInChildren<Button>(), start.GetComponent<Button>() })
            {
                var shadow = button.transform.Find("Shadow").GetComponent<Image>();
                Assert.That(shadow.sprite.border.x, Is.EqualTo(40), button.name);
                Assert.That(shadow.rectTransform.anchoredPosition.x, Is.GreaterThan(0), button.name);
                Assert.That(shadow.raycastTarget, Is.False);
                Assert.That(((Image)button.targetGraphic).sprite.rect.size, Is.EqualTo(((RectTransform)button.transform).rect.size));
            }
            Assert.That(rect.rect.size, Is.EqualTo(new Vector2(700, 184)));
            Assert.That(face.sprite.rect.width, Is.EqualTo(rect.rect.width));
            Assert.That(face.raycastTarget, Is.False);
            Assert.That(practice.spriteState.pressedSprite.rect.width, Is.EqualTo(rect.rect.width));
            var label = practice.GetComponentInChildren<TMP_Text>();
            label.ForceMeshUpdate();
            Assert.That(label.text, Is.EqualTo("ちゅーとりある"));
            Assert.That(label.characterSpacing, Is.EqualTo(5f));
            Assert.That(label.isTextOverflowing, Is.False);

            // 左右の内側と直下の影を、実際の EventSystem に通して調べる。
            var events = EventSystem.current;
            var camera = practice.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            GameObject Hit(float x, float y)
            {
                var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(new Vector3(x, y)));
                var hits = new List<RaycastResult>();
                events.RaycastAll(new PointerEventData(events) { position = point }, hits);
                return hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            }
            Assert.That(Hit(-340, 0), Is.SameAs(practice.gameObject));
            Assert.That(Hit(340, 0), Is.SameAs(practice.gameObject));
            Assert.That(Hit(-368, 0), Is.Null, "設定との隙間");
            Assert.That(Hit(0, -100), Is.Null, "影");
            var offset = bottom.anchoredPosition - row.anchoredPosition;
            Assert.That(Hit(offset.x, offset.y - 185), Is.SameAs(start.gameObject), "拡張した開始の下端");
            Assert.That(Hit(offset.x, offset.y - 205), Is.Null, "開始の影");
            var how = Control<StartView, Button>("HowToPlay");
            var help = (RectTransform)how.transform.parent;
            Assert.That(help.anchorMin, Is.EqualTo(Vector2.one));
            Assert.That(help.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(help.anchoredPosition, Is.EqualTo(new Vector2(-164, -164)));
            Assert.That(help.sizeDelta, Is.EqualTo(new Vector2(184, 184)));
            Assert.That(how.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("？"));
            ClickAtCenter<StartView>("HowToPlay");
            yield return null;
            Assert.That(practice.IsInteractable(), Is.False);
            ClickAtCenter<StartView>("CloseX");
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(how.gameObject));
        }

        [UnityTest]
        public IEnumerator SettingsBlockPracticeAndClosingRestoresItsPointer()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            yield return WaitForTitleButtons();
            var practice = Control<StartView, Button>("Practice");
            ClickAtCenter<StartView>("Settings");
            yield return null;
            Assert.That(practice.IsInteractable(), Is.False);
            Assert.That(practice.transition, Is.EqualTo(Selectable.Transition.None));
            ClickAtCenter<SettingsView>("Close");
            yield return null;
            Assert.That(practice.transition, Is.EqualTo(Selectable.Transition.SpriteSwap));
            Assert.That(navigation.Requests, Is.Zero);
            var route = Object.FindFirstObjectByType<RootLifetimeScope>().Container.Resolve<PracticeRequest>();
            try
            {
                ClickAtCenter<StartView>("Practice");
                Assert.That(route.Pending, Is.True);
                Assert.That(navigation.Requests, Is.EqualTo(1));
                Assert.That(practice.IsInteractable(), Is.False);
            }
            finally { route.Pending = false; }
        }

        [UnityTest]
        public IEnumerator KnobEndsKeepTheSettingsPlayRoundTripAndReachPractice()
        {
            yield return LoadTitle(new Navigation());
            yield return WaitForTitleButtons();
            var settings = Control<StartView, Button>("Settings");
            var play = Control<StartView, Button>("Play");
            var practice = Control<StartView, Button>("Practice");
            var joystick = InputSystem.AddDevice<Joystick>();
            try
            {
                InputSystem.EnableDevice(joystick);
                foreach (float end in new[] { -1f, 1f })
                {
                    yield return KnobUiNavigationTests.CheckStick(joystick, settings, play, end);
                    // 横軸は火力のつまみなので、上下だけでも設定から練習へ行ける。
                    InputState.Change(joystick.stick, new Vector2(end, 1f), InputUpdateType.Dynamic);
                    yield return null;
                    Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(practice.gameObject));
                }
                Assert.That(practice.FindSelectableOnUp(), Is.SameAs(Control<StartView, Button>("HowToPlay")));
                Assert.That(practice.FindSelectableOnDown(), Is.SameAs(settings));
                Assert.That(play.FindSelectableOnDown(), Is.Null);
            }
            finally { InputSystem.RemoveDevice(joystick); }
        }

        [UnityTest]
        public IEnumerator KeyboardNavigatesHelpAndStartsPractice()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            yield return WaitForTitleButtons();
            var events = EventSystem.current;
            events.SetSelectedGameObject(Control<StartView, Button>("Play").gameObject);
            var route = Object.FindFirstObjectByType<RootLifetimeScope>().Container.Resolve<PracticeRequest>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.EnableDevice(keyboard);
                IEnumerator Press(Key key, string expected)
                {
                    InputState.Change(keyboard, new KeyboardState(key), InputUpdateType.Dynamic);
                    if (key == Key.Enter || key == Key.Escape) events.currentInputModule.Process();
                    yield return null;
                    InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
                    yield return null;
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>(expected).gameObject));
                }
                yield return Press(Key.UpArrow, "Settings");
                yield return Press(Key.RightArrow, "Practice");
                yield return Press(Key.LeftArrow, "Settings");
                yield return Press(Key.UpArrow, "Practice");
                yield return Press(Key.UpArrow, "HowToPlay");
                yield return Press(Key.Enter, "Close");
                Assert.That(Control<StartView, Button>("Practice").IsInteractable(), Is.False);
                Control<StartView, Button>("Practice").onClick.Invoke();
                Assert.That(navigation.Requests, Is.Zero);
                Assert.That(route.Pending, Is.False);
                yield return Press(Key.Escape, "HowToPlay");
                yield return Press(Key.DownArrow, "Practice");
                yield return Press(Key.DownArrow, "Settings");
                yield return Press(Key.UpArrow, "Practice");
                // Submit は入力された更新内だけ有効なので、同じ更新内で UI モジュールに処理させる。
                InputState.Change(keyboard, new KeyboardState(Key.Enter), InputUpdateType.Dynamic);
                events.currentInputModule.Process();
                yield return null;
                InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
                yield return null;
                Assert.That(navigation.Requests, Is.EqualTo(1));
                Assert.That(route.Pending, Is.True);
            }
            finally
            {
                route.Pending = false;
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator FailedPracticeDoesNotTurnTheNextPlayIntoPractice()
        {
            var navigation = new Navigation { Result = SceneTransitionResult.Failed };
            yield return LoadTitle(navigation);
            yield return WaitForTitleButtons();
            var route = Object.FindFirstObjectByType<RootLifetimeScope>().Container.Resolve<PracticeRequest>();
            ClickAtCenter<StartView>("Practice");
            yield return null;
            Assert.That(navigation.Requests, Is.EqualTo(1));
            Assert.That(route.Pending, Is.False);
            Assert.That(Control<StartView, Button>("Practice").IsInteractable(), Is.True);
            navigation.Result = SceneTransitionResult.Success;
            ClickAtCenter<StartView>("Play");
            Assert.That(navigation.Requests, Is.EqualTo(2));
            Assert.That(route.Pending, Is.False);
        }

        [UnityTest, Description("W32-03")]
        public IEnumerator PointerCanOpenSettingsCloseAndStartOnce()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            var root = Object.FindFirstObjectByType<RootLifetimeScope>().Container;
            var store = (IsolateRootStorage.InMemoryStorage)root.Resolve<ISettingsStore>();
            int saves = store.SettingsSaves;
            ClickAtCenter<StartView>("HowToPlay");
            yield return null;
            Assert.That(Control<StartView, TMP_Text>("Title").text, Is.EqualTo("操作方法"));
            ClickAtCenter<StartView>("Close");
            Assert.That(EventSystem.current.currentSelectedGameObject,
                Is.SameAs(Control<StartView, Button>("HowToPlay").gameObject));
            Assert.That(store.SettingsSaves, Is.EqualTo(saves));
            ClickAtCenter<StartView>("Settings");
            yield return null;
            ClickAtCenter<SettingsView>("Close");
            yield return null;
            Assert.That(navigation.Requests, Is.Zero);
            ClickAtCenter<StartView>("Play");
            Assert.That(navigation.Requests, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator KeyboardAndGamepadCanOpenHowToPlayAfterPointerClosesSettings()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            var events = EventSystem.current;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var gamepad = InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.EnableDevice(keyboard);
                InputSystem.EnableDevice(gamepad);
                foreach (bool useGamepad in new[] { false, true })
                {
                    IEnumerator Press(Key key, GamepadButton button) => useGamepad
                        ? StartViewTests.PressAndRelease(gamepad, new GamepadState().WithButton(button))
                        : StartViewTests.PressAndRelease(keyboard, new KeyboardState(key));

                    ClickAtCenter<StartView>("Settings");
                    yield return null;
                    var close = Control<SettingsView, Button>("Close");
                    ClickAtCenter<SettingsView>("Close");
                    yield return null;
                    Assert.That(close.gameObject.activeInHierarchy, Is.False);

                    // 非表示になった Close の選択はテスト側で解除しない。
                    yield return Press(Key.UpArrow, GamepadButton.DpadUp);
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>("Settings").gameObject));
                    yield return Press(Key.RightArrow, GamepadButton.DpadRight);
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>("Practice").gameObject));
                    yield return Press(Key.UpArrow, GamepadButton.DpadUp);
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>("HowToPlay").gameObject));
                    yield return Press(Key.Enter, GamepadButton.South);
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>("Close").gameObject));
                    yield return Press(Key.Escape, GamepadButton.East);
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>("HowToPlay").gameObject));
                }
                Assert.That(navigation.Requests, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(gamepad);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        // M01-B1：閉じた直後に、入力が無くても開始が選ばれている（LateUpdate の救済に頼らない）
        [UnityTest, Category("W67")]
        public IEnumerator SettingsClosedByPointerSelectsStartWithoutInput()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            var events = EventSystem.current;
            var play = Control<StartView, Button>("Play");
            foreach (var close in new[] { "Close", "CloseX" })
            {
                ClickAtCenter<StartView>("Settings");
                yield return null;
                Assert.That(play.IsInteractable(), Is.False);
                // 閉じた後は非表示になり Control では探せないので、開いている間に取っておく
                var closeButton = Control<SettingsView, Button>("Close");
                ClickAtCenter<SettingsView>(close);
                yield return null;
                Assert.That(closeButton.gameObject.activeInHierarchy, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(play.gameObject), close + " で閉じた直後に開始が選ばれる");
                yield return null;
                Assert.That(events.currentSelectedGameObject, Is.SameAs(play.gameObject), close + " で閉じた次のフレームも開始が選ばれる");
                Assert.That(play.IsInteractable(), Is.True);
            }
            Assert.That(navigation.Requests, Is.Zero);
        }

        // 親をたどり、有効な CanvasGroup の alpha を掛け合わせる（ignoreParentGroups で止める）
        static float EffectiveAlpha(Component target)
        {
            float alpha = 1f;
            foreach (var group in target.GetComponentsInParent<CanvasGroup>(false))
            {
                alpha *= group.alpha;
                if (group.ignoreParentGroups) break;
            }
            return alpha;
        }

        [UnityTest, Category("W67"), Description("W67-03")]
        public IEnumerator SettingsCoverTheVisibleTitleAndTakeThePointer()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            ClickAtCenter<StartView>("Settings");
            yield return null;

            // タイトルは消えずに残り、押せない。設定の覆いが前にあり、ポインターを受ける。
            var play = Control<StartView, Button>("Play");
            Assert.That(play.IsInteractable(), Is.False);
            Assert.That(Control<StartView, Button>("HowToPlay").IsInteractable(), Is.False);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)play.transform;
            var camera = play.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject.GetComponentInParent<SettingsView>() != null, Is.True);

            // M01-B2：タイトルが実際に見えている（隠す・透明にする・Canvas を切る実装を通さない）
            var view = Object.FindFirstObjectByType<StartView>();
            Assert.That(view.gameObject.activeInHierarchy, Is.True);
            Assert.That(view.GetComponentsInParent<Canvas>(true).All(canvas => canvas.enabled), Is.True, "タイトルの Canvas が有効");
            foreach (var name in new[] { "Play", "Settings", "HowToPlay" })
            {
                var button = Control<StartView, Button>(name);
                Assert.That(button.gameObject.activeInHierarchy, Is.True, name);
                Assert.That(EffectiveAlpha(button.targetGraphic), Is.EqualTo(1f).Within(1e-3f), name + " の見える濃さ");
            }
            // 絵（Face）は当たり判定を持たない（StartView.cs:206、219）。当たるのは Play 自身の透明な Image
            Assert.That(hits.Any(h => h.gameObject == play.gameObject), Is.True, "覆いの奥にタイトルの開始のボタンがある");
            // 覆いは一番手前で、色味の無い暗い半透明（仕様書 13 章。具体値は SettingsViewTests）
            var cover = hits[0].gameObject.GetComponentInParent<SettingsView>().GetComponentsInChildren<Image>().Single(i => i.name == "Overlay");
            var c = cover.color;
            Assert.That(cover.isActiveAndEnabled, Is.True);
            Assert.That(Mathf.Max(c.r, c.g, c.b) - Mathf.Min(c.r, c.g, c.b), Is.LessThanOrEqualTo(0.02f), "色味が無い");
            Assert.That(Mathf.Max(c.r, c.g, c.b), Is.LessThanOrEqualTo(0.25f), "暗い");
            Assert.That(c.a, Is.InRange(0.4f, 0.85f), "後ろがうっすら見える");

            ClickAtCenter<SettingsView>("Close");
            yield return null;
            ClickAtCenter<StartView>("Play");
            Assert.That(navigation.Requests, Is.EqualTo(1));
        }

        [UnityTest, Description("W32-02")]
        public IEnumerator ReloadRemovesOpenPanelListenersAndCancelReturnsToTheNewTitle()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            ClickAtCenter<StartView>("HowToPlay");
            yield return null;
            var oldOpen = Control<StartView, Button>("HowToPlay").onClick;
            var oldClose = Control<StartView, Button>("Close").onClick;
            yield return LoadTitle(navigation);
            oldOpen.Invoke();
            ClickAtCenter<StartView>("HowToPlay");
            yield return null;
            oldClose.Invoke();
            var events = EventSystem.current;
            Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>("Close").gameObject));
            var cancel = new BaseEventData(events);
            ExecuteEvents.Execute(events.currentSelectedGameObject, cancel, ExecuteEvents.cancelHandler);
            Assert.That(cancel.used, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.SameAs(Control<StartView, Button>("HowToPlay").gameObject));
            Assert.That(navigation.Requests, Is.Zero);
            ClickAtCenter<StartView>("Play");
            Assert.That(navigation.Requests, Is.EqualTo(1));
        }

        [UnityTest, Description("W32-02")]
        public IEnumerator ResetRefreshesTheTitleAndOnlyTheNewSceneCanStart()
        {
            var navigation = new Navigation();
            var root = Object.FindFirstObjectByType<RootLifetimeScope>().Container;
            var records = root.Resolve<IHighScoreResetter>();
            Assert.That(records.Reset(), Is.True);
            root.Resolve<IHighScoreWriter>().Submit(850);
            yield return LoadTitle(navigation);
            var first = Object.FindFirstObjectByType<StartLifetimeScope>();
            Assert.That(Control<StartView, TMP_Text>("Score").text, Is.EqualTo("850"));
            var oldPlay = Control<StartView, Button>("Play").onClick;
            Click<StartView>("Settings");
            Click<SettingsView>("Reset");
            Click<SettingsView>("Confirm");
            Click<SettingsView>("Close");
            Assert.That(Control<StartView, TMP_Text>("Score").text, Is.EqualTo("0"));
            Assert.That(root.Resolve<IHighScoreReader>().Get(), Is.Zero);

            yield return LoadTitle(navigation);
            Assert.That(first == null, Is.True);
            oldPlay.Invoke();
            Assert.That(navigation.Requests, Is.Zero);
            Click<StartView>("Play");
            Assert.That(navigation.Requests, Is.EqualTo(1));
        }

        [UnityTest, Description("W32-03")]
        public IEnumerator ChangingSeSavesOnceAndReopensWithoutStartingTheGame()
        {
            var navigation = new Navigation();
            yield return LoadTitle(navigation);
            var root = Object.FindFirstObjectByType<RootLifetimeScope>().Container;
            var store = (IsolateRootStorage.InMemoryStorage)root.Resolve<ISettingsStore>();
            var saves = store.SettingsSaves;
            var initial = root.Resolve<ISettingsReader>().SeVolume.CurrentValue;
            var changed = initial > 0.5f ? 0.25f : 0.75f;
            Click<StartView>("Settings");
            Control<SettingsView, Slider>("Se").value = changed;
            Click<SettingsView>("Close");
            Assert.That(store.SettingsSaves, Is.EqualTo(saves + 1));
            Assert.That(root.Resolve<ISettingsReader>().SeVolume.CurrentValue, Is.EqualTo(changed));
            Click<StartView>("Settings");
            Assert.That(Control<SettingsView, Slider>("Se").value, Is.EqualTo(changed));
            Assert.That(navigation.Requests, Is.Zero);
            Control<SettingsView, Slider>("Se").value = initial;
            Click<SettingsView>("Close");
        }
    }
}
