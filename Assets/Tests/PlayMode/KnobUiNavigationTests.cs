using System.Collections;
using System.Linq;
using Hackathon26Win07.CompositionRoot;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeIII;
using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Result;
using Hackathon26Win07.Settings;
using Hackathon26Win07.Start;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class KnobUiNavigationTests
    {
        // 同じ値の再書き込みは ReactiveProperty の通知には現れないので、設定の入口で数える。
        sealed class CountingWriter : ISettingsWriter
        {
            readonly ISettingsWriter inner;
            public int Writes { get; private set; }
            public int Saves { get; private set; }

            public CountingWriter(ISettingsWriter inner) => this.inner = inner;
            public void SetBgmVolume(float value) { Writes++; inner.SetBgmVolume(value); }
            public void SetSeVolume(float value) { Writes++; inner.SetSeVolume(value); }
            public void SetWheelSensitivity(float value) { Writes++; inner.SetWheelSensitivity(value); }
            public bool Save() { Saves++; return inner.Save(); }
        }

        Joystick joystick;
        Keyboard keyboard;
        Mouse mouse;
        float originalScale;
        ISettingsReader reader;
        ISettingsWriter writer;
        CountingWriter counted;
        ISettingsStore store;
        StoredSettings saved;
        (float bgm, float se, float wheel) original;
        SettingsView view;
        InputSystemUIInputModule module;

        [SetUp]
        public void SetUp()
        {
            originalScale = Time.timeScale;
            Time.timeScale = 1f;
            var root = Object.FindFirstObjectByType<RootLifetimeScope>().Container;
            reader = root.Resolve<ISettingsReader>();
            writer = root.Resolve<ISettingsWriter>();
            store = root.Resolve<ISettingsStore>();
            saved = store.Load();
            original = (reader.BgmVolume.CurrentValue, reader.SeVolume.CurrentValue, reader.WheelSensitivity.CurrentValue);
            joystick = InputSystem.AddDevice<Joystick>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.EnableDevice(joystick);
            InputSystem.EnableDevice(keyboard);
            InputSystem.EnableDevice(mouse);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                yield return GameSceneSteps.CloseScenes();
            }
            finally
            {
                Time.timeScale = originalScale;
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (joystick != null) InputSystem.RemoveDevice(joystick);
                writer.SetBgmVolume(original.bgm);
                writer.SetSeVolume(original.se);
                writer.SetWheelSensitivity(original.wheel);
                store.TrySave(saved);
            }
        }

        [UnityTest]
        public IEnumerator TitleSettingsIgnoreKnob() => CheckSettings(false);

        [UnityTest]
        public IEnumerator PausedSettingsIgnoreKnob() => CheckSettings(true);

        [UnityTest]
        public IEnumerator BorrowedModuleIsFilteredOnceAndRestoredWithItsOwner() => CheckBorrowers(false);

        [UnityTest]
        public IEnumerator BorrowedModuleStaysFilteredWhenFirstViewIsDestroyedFirst() => CheckBorrowers(true);

        IEnumerator CheckBorrowers(bool firstOwnerFirst)
        {
            yield return GameSceneSteps.CloseScenes();
            foreach (bool resultFirst in new[] { false, true })
                yield return CheckBorrowers(firstOwnerFirst, resultFirst);
        }

        IEnumerator CheckBorrowers(bool firstOwnerFirst, bool resultFirst)
        {
            var events = new GameObject("Borrowed Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
            try
            {
                var input = events.GetComponent<InputSystemUIInputModule>();
                var originalMove = input.move;
                var first = CreateView(resultFirst, events.transform);
                var filtered = AssertNavigation();
                var asset = filtered.asset;
                var second = CreateView(!resultFirst, events.transform);
                Assert.That(input.move, Is.SameAs(filtered));
                Object.Destroy(firstOwnerFirst ? first.gameObject : second.gameObject);
                yield return null;
                yield return null;
                Assert.That(AssertNavigation(), Is.SameAs(filtered));
                Assert.That(asset != null, Is.True);

                if (firstOwnerFirst)
                {
                    // 作成元を破棄した後も、残る View が既定入力の再生成に追従する。
                    input.enabled = false;
                    yield return null;
                    input.enabled = true;
                    originalMove = input.move;
                    Assert.That(originalMove, Is.Not.SameAs(filtered));
                    yield return null;
                    Assert.That(AssertNavigation(), Is.SameAs(filtered));
                }

                Object.Destroy(firstOwnerFirst ? second.gameObject : first.gameObject);
                yield return null;
                yield return null;
                Assert.That(input.move, Is.SameAs(originalMove));
                Assert.That(input.move.action.enabled, Is.True);
                Assert.That(filtered == null && asset == null, Is.True);
            }
            finally
            {
                Object.Destroy(events);
            }
            yield return null;
        }

        static Component CreateView(bool result, Transform parent) =>
            result ? (Component)Object.Instantiate(Resources.Load<ResultView>("ResultView"), parent, false)
                   : Object.Instantiate(Resources.Load<StartView>("StartView"), parent, false);

        [UnityTest]
        public IEnumerator ExistingMoveStopsRepeatingWhenViewBorrowsModule()
        {
            yield return GameSceneSteps.CloseScenes();
            foreach (bool result in new[] { false, true })
            foreach (float end in new[] { -1f, 1f })
            {
                var events = new GameObject("Borrowed Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                try
                {
                    yield return null;
                    var slider = MoveBeforeFiltering(events.GetComponent<InputSystemUIInputModule>(), end);
                    Assert.That(slider.value, Is.EqualTo(0.5f + 0.1f * end).Within(1e-4f));
                    CreateView(result, events.transform);
                    yield return AssertStopped(slider, end);
                }
                finally
                {
                    Object.Destroy(events);
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ExistingMoveStopsRepeatingWhenGameScopeStarts()
        {
            foreach (float end in new[] { -1f, 1f })
            {
                Slider slider = null;
                float beforeStart = 0f;
                // sceneLoaded はシーンの OnEnable 後、VContainer の IStartable より前。
                void OnLoaded(Scene scene, LoadSceneMode mode)
                {
                    if (scene.name != "Game") return;
                    slider = MoveBeforeFiltering(EventSystem.current.GetComponent<InputSystemUIInputModule>(), end);
                    beforeStart = slider.value;
                }
                SceneManager.sceneLoaded += OnLoaded;
                try
                {
                    yield return SceneManager.LoadSceneAsync("Game");
                }
                finally
                {
                    SceneManager.sceneLoaded -= OnLoaded;
                }
                Assert.That(beforeStart, Is.EqualTo(0.5f + 0.1f * end).Within(1e-4f));
                yield return null;
                yield return AssertStopped(slider, end);
            }
        }

        Slider MoveBeforeFiltering(InputSystemUIInputModule input, float end)
        {
            var slider = new GameObject("Before filter", typeof(RectTransform), typeof(Slider)).GetComponent<Slider>();
            slider.transform.SetParent(input.transform, false);
            slider.value = 0.5f;
            EventSystem.current.SetSelectedGameObject(slider.gameObject);
            SetKnob(0f);
            SetKnob(end);
            input.Process();
            return slider;
        }

        IEnumerator AssertStopped(Slider slider, float end)
        {
            AssertNavigation();
            var input = EventSystem.current.GetComponent<InputSystemUIInputModule>();
            yield return new WaitForSecondsRealtime(input.moveRepeatDelay + 3 * input.moveRepeatRate);
            Assert.That(EventSystem.current.currentInputModule, Is.SameAs(input));
            Assert.That(joystick.stick.x.ReadValue(), Is.EqualTo(end));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(slider.gameObject));
            Assert.That(slider.value, Is.EqualTo(0.5f + 0.1f * end).Within(1e-4f));
            yield return Press(end < 0f ? Key.RightArrow : Key.LeftArrow);
            Assert.That(slider.value, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator SameActionIdInExternalAssetDoesNotRestoreFilter()
        {
            yield return GameSceneSteps.CloseScenes();
            foreach (bool result in new[] { false, true })
            {
                var events = new GameObject("Borrowed Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                var input = events.GetComponent<InputSystemUIInputModule>();
                var defaults = input.actionsAsset;
                var external = InputActionAsset.FromJson(defaults.ToJson());
                InputActionReference[] replacements = null;
                try
                {
                    var owner = CreateView(result, events.transform);
                    var filtered = AssertNavigation();
                    var copy = filtered.asset;
                    input.actionsAsset = external;
                    replacements = new[] { input.move, input.point, input.leftClick, input.rightClick, input.middleClick,
                        input.scrollWheel, input.submit, input.cancel, input.trackedDevicePosition, input.trackedDeviceOrientation };
                    var replacement = input.move;
                    Assert.That(replacement.asset, Is.SameAs(external));
                    Assert.That(replacement.action.id, Is.EqualTo(defaults.FindAction("UI/Navigate", true).id));
                    yield return null;
                    Assert.That(input.move, Is.SameAs(replacement));
                    Object.Destroy(owner.gameObject);
                    yield return null;
                    yield return null;
                    Assert.That(input.move, Is.SameAs(replacement));
                    Assert.That(replacement.action.enabled, Is.True);
                    Assert.That(filtered == null && copy == null, Is.True);
                }
                finally
                {
                    // actionsAsset の setter が外部アセット用に生成した参照も解放する。
                    input.UnassignActions();
                    if (replacements != null)
                        foreach (var action in replacements)
                            if (action != null && action.asset == external) Object.Destroy(action);
                    Object.Destroy(events);
                    Object.Destroy(external);
                }
                yield return null;
            }
        }

        IEnumerator CheckSettings(bool paused)
        {
            var shared = InputSystem.actions;
#if UNITY_EDITOR
            // 先行する InputTestFixture が InputSystem.actions をリセットしている場合も実アセットを調べる。
            if (!shared) shared = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
#endif
            var navigate = shared.FindAction("UI/Navigate", true);
            var bindings = navigate.bindings.Select(b => (b.path, b.overridePath)).ToArray();
            Assert.That(shared.FindAction("Fire/Knob", true).bindings.Count, Is.Zero);
            SetKnob(-1f);
            counted = new CountingWriter(writer);
            using (LifetimeScope.Enqueue(builder => builder.RegisterInstance<ISettingsWriter>(counted)))
                yield return SceneManager.LoadSceneAsync(paused ? "Game" : "Start");
            yield return null;
            Button open;
            IGameStatusReader status = null;
            if (paused)
            {
                var game = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
                yield return GameSceneSteps.OpenPauseMenu(game);
                status = game.Resolve<IGameStatusReader>();
                // 営業の停止は Driver が管理する。表示時間も止めた条件で UI を操作する。
                Time.timeScale = 0f;
                open = game.Resolve<PauseMenuView>().SettingsButton;
            }
            else
            {
                open = Object.FindFirstObjectByType<StartView>().GetComponentsInChildren<Button>()
                    .Single(b => b.name == "Settings");
                var group = open.GetComponentInParent<CanvasGroup>();
                yield return GameSceneSteps.WaitUntil(() => group == null || group.blocksRaycasts,
                    "タイトルの設定ボタンが押せません。");
            }

            var events = EventSystem.current;
            Assert.That(events != null, Is.True);
            Assert.That(events.isActiveAndEnabled && events.sendNavigationEvents, Is.True);
            module = events.currentInputModule as InputSystemUIInputModule;
            Assert.That(module != null && module.isActiveAndEnabled && module.move != null && module.move.action.enabled, Is.True);
            var source = module.actionsAsset;
            yield return Click(open);
            view = Object.FindFirstObjectByType<SettingsView>();
            var sliders = view.GetComponentsInChildren<Slider>();
            Assert.That(sliders.Select(s => s.name), Is.EquivalentTo(new[] { "Bgm", "Se", "Wheel" }));
            foreach (var slider in sliders)
            {
                foreach (float end in new[] { -1f, 1f })
                    yield return CheckSlider(slider, end);
            }

            Assert.That(module.actionsAsset, Is.SameAs(source));
            var filtered = AssertNavigation();
            // 既定入力を使うモジュールは無効化で割り当てを解除する。再有効化でつまみが復活しないこと。
            module.enabled = false;
            yield return null;
            module.enabled = true;
            yield return null;
            yield return null;
            Assert.That(AssertNavigation(), Is.SameAs(filtered));

            var bgm = sliders.Single(s => s.name == "Bgm");
            var se = sliders.Single(s => s.name == "Se");
            foreach (float end in new[] { -1f, 1f })
            {
                yield return CheckVertical(bgm, se, end);

                var reset = ButtonNamed("Reset");
                var close = ButtonNamed("Close");
                // 左右とも、実際に隣のボタンへ移動できる側から試す。
                var from = end < 0f ? close : reset;
                var to = end < 0f ? reset : close;
                events.SetSelectedGameObject(from.gameObject);
                SetKnob(0f);
                SetKnob(end);
                yield return new WaitForSecondsRealtime(module.moveRepeatDelay + module.moveRepeatRate);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(from.gameObject));
                yield return Press(end < 0f ? Key.LeftArrow : Key.RightArrow);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(to.gameObject));
                yield return Click(reset);
                yield return Click(ButtonNamed("Cancel"));
                foreach (var slider in sliders)
                {
                    Assert.That(joystick.stick.x.ReadValue(), Is.EqualTo(end));
                    yield return Drag(slider);
                }
                int saves = counted.Saves;
                yield return Click(close);
                Assert.That(counted.Saves, Is.EqualTo(saves + 1));
                Assert.That(bgm.gameObject.activeInHierarchy, Is.False);
                Assert.That(open.IsInteractable(), Is.True);
                if (paused)
                {
                    Assert.That(Time.timeScale, Is.Zero);
                    Assert.That(status.Status.CurrentValue, Is.EqualTo(GameStatus.Paused));
                }

                yield return Click(open);
                Assert.That(AssertNavigation(), Is.SameAs(filtered));
                yield return CheckVertical(bgm, se, end);
                foreach (var slider in sliders)
                {
                    Assert.That(slider.value, Is.EqualTo(ReadSetting(slider)));
                    yield return CheckSlider(slider, end);
                }
            }

            Assert.That(navigate.bindings.Select(b => (b.path, b.overridePath)), Is.EqualTo(bindings));
            Assert.That(shared.FindAction("Fire/Knob", true).bindings.Count, Is.Zero);
        }

        IEnumerator CheckVertical(Slider bgm, Slider se, float end)
        {
            yield return CheckStick(joystick, bgm, se, end);
            foreach (var key in new[] { Key.DownArrow, Key.UpArrow, Key.S, Key.W })
            {
                yield return Press(key);
                var selected = key is Key.DownArrow or Key.S ? se : bgm;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(selected.gameObject), key.ToString());
                var ring = selected.handleRect.Find("Ring");
                if (ring != null) Assert.That(ring.gameObject.activeSelf, Is.True);
            }
        }

        internal static IEnumerator CheckStick(Joystick joystick, Selectable upper, Selectable lower, float x)
        {
            var events = EventSystem.current;
            var move = events.GetComponent<InputSystemUIInputModule>().move.action;
            events.SetSelectedGameObject(upper.gameObject);
            InputState.Change(joystick.stick, Vector2.zero, InputUpdateType.Dynamic);
            InputState.Change(joystick.stick, new Vector2(x, 0f), InputUpdateType.Dynamic);
            yield return null;
            Assert.That(move.ReadValue<Vector2>(), Is.EqualTo(Vector2.zero));
            Assert.That(events.currentSelectedGameObject, Is.SameAs(upper.gameObject));
            // つまみを端に保持したまま、同じデバイスの上下で往復できる。
            foreach (float y in new[] { -1f, 1f })
            {
                InputState.Change(joystick.stick, new Vector2(x, y), InputUpdateType.Dynamic);
                yield return null;
                Assert.That(events.currentSelectedGameObject, Is.SameAs(y < 0f ? lower.gameObject : upper.gameObject));
                InputState.Change(joystick.stick, new Vector2(x, 0f), InputUpdateType.Dynamic);
                yield return null;
            }
        }

        internal static InputActionReference AssertNavigation()
        {
            var events = EventSystem.current;
            Assert.That(events.gameObject.scene, Is.EqualTo(SceneManager.GetActiveScene()));
            var input = events.GetComponent<InputSystemUIInputModule>();
            Assert.That(input.isActiveAndEnabled && input.move.action.enabled && events.sendNavigationEvents, Is.True);
            var original = input.actionsAsset.FindAction("UI/Navigate", true);
            var move = input.move.action;
            Assert.That(input.move.asset, Is.Not.SameAs(input.actionsAsset));
            Assert.That(move.name, Is.EqualTo(original.name));
            foreach (var other in new[] { input.point, input.leftClick, input.scrollWheel, input.submit, input.cancel })
                Assert.That(other.asset, Is.SameAs(input.actionsAsset));

            var paths = original.bindings.Select(b => b.path).ToArray();
            Assert.That(paths, Does.Contain("<Joystick>/stick/left").And.Contain("<Joystick>/stick/right"));
            Assert.That(paths, Does.Contain("<Joystick>/stick/up").And.Contain("<Joystick>/stick/down"));
            Assert.That(paths, Does.Contain("<Gamepad>/dpad"));
            Assert.That(original.bindings.All(b => b.overridePath == null), Is.True);
            Assert.That(move.bindings.Select(b => b.path), Is.EqualTo(paths));
            foreach (var binding in move.bindings)
            {
                bool horizontal = binding.path is "<Joystick>/stick/left" or "<Joystick>/stick/right";
                Assert.That(binding.overridePath, Is.EqualTo(horizontal ? string.Empty : null), binding.path);
            }
            return input.move;
        }

        void SetKnob(float x)
        {
            InputState.Change(joystick.stick, new Vector2(x, 0f), InputUpdateType.Dynamic);
            Assert.That(joystick.stick.x.ReadValue(), Is.EqualTo(x));
        }

        float ReadSetting(Slider slider) => slider.name switch
        {
            "Bgm" => reader.BgmVolume.CurrentValue,
            "Se" => reader.SeVolume.CurrentValue,
            "Wheel" => reader.WheelSensitivity.CurrentValue,
            _ => throw new System.ArgumentException(slider.name)
        };

        IEnumerator CheckSlider(Slider slider, float end)
        {
            var events = EventSystem.current;
            events.SetSelectedGameObject(null);
            SetKnob(0f);
            slider.normalizedValue = 0.5f;
            float initial = slider.value;
            int writes = counted.Writes;
            int changes = 0;
            void Changed(float _) => changes++;
            slider.onValueChanged.AddListener(Changed);
            try
            {
                if (end < 0f) SetKnob(end);
                events.SetSelectedGameObject(slider.gameObject);
                if (end > 0f) SetKnob(end);
                float until = Time.realtimeSinceStartup + module.moveRepeatDelay + 3 * module.moveRepeatRate;
                do
                {
                    yield return new WaitForSecondsRealtime(0.1f);
                    SetKnob(end);
                    Assert.That(slider.value, Is.EqualTo(initial), $"{slider.name}, X={end}");
                    Assert.That(ReadSetting(slider), Is.EqualTo(initial));
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(slider.gameObject));
                    Assert.That(changes, Is.Zero);
                    Assert.That(counted.Writes, Is.EqualTo(writes));
                } while (Time.realtimeSinceStartup < until);

                var others = view.GetComponentsInChildren<Slider>().Where(s => s != slider).ToArray();
                var unchanged = others.Select(ReadSetting).ToArray();
                int expectedChanges = 0;
                float step = slider.name == "Wheel" ? 0.2f : 0.1f;
                float expected = initial;
                foreach (var key in new[] { Key.LeftArrow, Key.RightArrow, Key.A, Key.D })
                {
                    yield return Press(key);
                    expected += key is Key.LeftArrow or Key.A ? -step : step;
                    Assert.That(slider.value, Is.EqualTo(expected).Within(1e-4f), key.ToString());
                    Assert.That(ReadSetting(slider), Is.EqualTo(expected).Within(1e-4f));
                    Assert.That(others.Select(ReadSetting), Is.EqualTo(unchanged));
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(slider.gameObject));
                    Assert.That(changes, Is.EqualTo(++expectedChanges));
                    Assert.That(counted.Writes, Is.EqualTo(writes + expectedChanges), slider.name);
                }
                yield return new WaitForSecondsRealtime(module.moveRepeatDelay + module.moveRepeatRate);
                Assert.That(changes, Is.EqualTo(expectedChanges), "キーを離した後も値が変化しました。");
                Assert.That(counted.Writes, Is.EqualTo(writes + expectedChanges), slider.name);
            }
            finally
            {
                slider.onValueChanged.RemoveListener(Changed);
            }
        }

        IEnumerator Press(Key key)
        {
            InputState.Change(keyboard, new KeyboardState(key), InputUpdateType.Dynamic);
            yield return null;
            InputState.Change(keyboard, new KeyboardState(), InputUpdateType.Dynamic);
            yield return null;
        }

        Button ButtonNamed(string name) => view.GetComponentsInChildren<Button>().Single(b => b.name == name);

        static Vector2 ScreenPoint(RectTransform rect, float x)
        {
            Canvas.ForceUpdateCanvases();
            var camera = rect.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            var local = Rect.NormalizedToPoint(rect.rect, new Vector2(x, 0.5f));
            return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(local));
        }

        void Pointer(Vector2 position, bool down)
        {
            var state = new MouseState { position = position }.WithButton(MouseButton.Left, down);
            InputState.Change(mouse, state, InputUpdateType.Dynamic);
        }

        IEnumerator Click(Button button)
        {
            var position = ScreenPoint((RectTransform)button.transform, 0.5f);
            Pointer(position, false);
            yield return null;
            var hit = module.GetLastRaycastResult(mouse.deviceId).gameObject;
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit), Is.SameAs(button.gameObject), button.name);
            Pointer(position, true);
            yield return null;
            Pointer(position, false);
            yield return null;
        }

        IEnumerator Drag(Slider slider)
        {
            var others = view.GetComponentsInChildren<Slider>().Where(s => s != slider).ToArray();
            var unchanged = others.Select(ReadSetting).ToArray();
            int writes = counted.Writes;
            var track = (RectTransform)slider.handleRect.parent;
            var from = ScreenPoint(track, 0.25f);
            var to = ScreenPoint(track, 0.75f);
            Pointer(from, false);
            yield return null;
            Pointer(from, true);
            yield return null;
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(slider.gameObject));
            var ring = slider.handleRect.Find("Ring");
            if (ring != null) Assert.That(ring.gameObject.activeSelf, Is.False);
            Assert.That(slider.normalizedValue, Is.EqualTo(0.25f).Within(0.02f));
            Assert.That(ReadSetting(slider), Is.EqualTo(slider.value));
            Assert.That(others.Select(ReadSetting), Is.EqualTo(unchanged));
            Assert.That(counted.Writes, Is.EqualTo(writes + 1), slider.name);
            Pointer(to, true);
            yield return null;
            Pointer(to, false);
            yield return null;
            Assert.That(slider.normalizedValue, Is.EqualTo(0.75f).Within(0.02f));
            Assert.That(ReadSetting(slider), Is.EqualTo(slider.value));
            Assert.That(others.Select(ReadSetting), Is.EqualTo(unchanged));
            Assert.That(counted.Writes, Is.EqualTo(writes + 2), slider.name);
        }
    }
}
