using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Infrastructure;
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

            public UniTask<SceneTransitionResult> GoToGameAsync(CancellationToken ct)
            {
                Requests++;
                return UniTask.FromResult(SceneTransitionResult.Success);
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
            Assert.That(events.currentSelectedGameObject, Is.SameAs(target), name);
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
            var oldOpen = Control<StartView, Button>("HowToPlay").onClick;
            var oldClose = Control<StartView, Button>("Close").onClick;
            yield return LoadTitle(navigation);
            oldOpen.Invoke();
            ClickAtCenter<StartView>("HowToPlay");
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
