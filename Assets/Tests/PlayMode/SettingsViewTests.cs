using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Infrastructure;
using Hackathon26Win07.Infrastructure.Content;
using Hackathon26Win07.Settings;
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
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class SettingsViewTests
    {
        sealed class Handler : ISettingsHandler, ISettingsScreen, ISettingsReader, IDisposable
        {
            readonly ReactiveProperty<bool> open = new(false);
            readonly ReactiveProperty<SettingsDialog> dialog = new(SettingsDialog.None);
            readonly ReactiveProperty<float> bgm = new(0.2f);
            readonly ReactiveProperty<float> se = new(0.8f);
            readonly ReactiveProperty<float> wheel = new(1f);

            public ReadOnlyReactiveProperty<bool> IsOpen => open;
            public ReadOnlyReactiveProperty<SettingsDialog> Dialog => dialog;
            public ISettingsReader Values => this;
            public ReadOnlyReactiveProperty<float> BgmVolume => bgm;
            public ReadOnlyReactiveProperty<float> SeVolume => se;
            public ReadOnlyReactiveProperty<float> WheelSensitivity => wheel;
            public readonly List<(string, float)> Changes = new();
            public readonly List<bool> Answers = new();
            public int CloseRequests;
            public bool FailSave;

            public void Open() => open.Value = true;
            public void SetBgmVolume(float value) => Changes.Add(("Bgm", bgm.Value = value));
            public void SetSeVolume(float value) => Changes.Add(("Se", se.Value = value));
            public void SetWheelSensitivity(float value) => Changes.Add(("Wheel", wheel.Value = value));
            public void RequestReset() => dialog.Value = SettingsDialog.ConfirmReset;

            public void AnswerReset(bool approved)
            {
                Answers.Add(approved);
                dialog.Value = approved ? SettingsDialog.ResetFailed : SettingsDialog.None;
            }

            public void Close()
            {
                CloseRequests++;
                dialog.Value = FailSave ? SettingsDialog.SaveFailed : SettingsDialog.None;
                if (!FailSave) open.Value = false;
            }

            public void Dispose()
            {
                open.Dispose();
                dialog.Dispose();
                bgm.Dispose();
                se.Dispose();
                wheel.Dispose();
            }
        }

        sealed class Caller : IDisposable
        {
            IDisposable subscription;
            public int Closed { get; private set; }

            public void Open(ISettingsScreen screen)
            {
                subscription?.Dispose();
                screen.Open();
                subscription = screen.IsOpen.Where(open => !open).Take(1).Subscribe(_ => Closed++);
            }

            public void Dispose() => subscription?.Dispose();
        }

        sealed class GameControl : IGameControl
        {
            public int Resumes { get; private set; }
            public void Request(ControlRequest request)
            {
                if (request == ControlRequest.Resume) Resumes++;
            }
            public void Exit() { }
        }

        sealed class Texts : IUiTextReader
        {
            public string Prefix;
            public string GetText(string key) => Prefix + key;
        }

        sealed class Storage : ISettingsStore, IHighScoreResetter
        {
            public StoredSettings Saved { get; private set; }
            public int Saves { get; private set; }
            public StoredSettings Load() => new StoredSettings();
            public bool Reset() => false;
            public bool TrySave(StoredSettings settings)
            {
                Saves++;
                Saved = settings;
                return true;
            }
        }

        GameObject camera;
        SettingsView view;
        Texts texts;
        GameControl game;
        float originalScale;

        [SetUp]
        public void SetUp()
        {
            originalScale = Time.timeScale;
            if (Camera.main == null)
                camera = new GameObject("Settings test camera", typeof(Camera)) { tag = "MainCamera" };
            var prefab = Resources.Load<GameObject>("SettingsView");
            Assert.That(prefab, Is.Not.Null);
            view = Object.Instantiate(prefab).GetComponent<SettingsView>();
            Assert.That(view.GetComponent<Canvas>().worldCamera, Is.SameAs(Camera.main));
            texts = new Texts();
            game = new GameControl();
        }

        IObjectResolver Connect(Handler handler)
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(view);
            builder.RegisterInstance<ISettingsHandler>(handler);
            builder.RegisterInstance<IUiTextReader>(texts);
            builder.RegisterInstance<IGameControl>(game);
            builder.Register<SettingsPresenter>(Lifetime.Scoped);
            return builder.Build();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = originalScale;
            if (view != null) Object.Destroy(view.gameObject);
            if (camera != null) Object.Destroy(camera);
        }

        T Find<T>(string name) where T : Component =>
            view.GetComponentsInChildren<T>().Single(item => item.name == name);

        string Label(string name) => Find<TMP_Text>(name).text;
        string Caption(string name) => Find<Button>(name).GetComponentInChildren<TMP_Text>().text;

        void Click(string name)
        {
            var button = Find<Button>(name);
            Assert.That(button.IsInteractable(), Is.True);
            button.onClick.Invoke();
        }

        [Test, Description("W25-01")]
        public void AudioChangesAreIndependentAcrossReopens()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            Assert.That(view.GetComponentsInChildren<Slider>(), Is.Empty);
            handler.Open();
            Assert.That(Find<Slider>("Bgm").value, Is.EqualTo(0.2f));
            Assert.That(Find<Slider>("Se").value, Is.EqualTo(0.8f));
            Assert.That(Label("BgmValue"), Is.EqualTo("20%"));
            Find<Slider>("Se").value = 0.4f;
            Assert.That(Label("SeValue"), Is.EqualTo("40%"));
            Click("Close");
            handler.Open();
            Assert.That(Find<Slider>("Se").value, Is.EqualTo(0.4f));
            Find<Slider>("Se").value = 0.6f;
            Assert.That(handler.Changes, Is.EqualTo(new[] { ("Se", 0.4f), ("Se", 0.6f) }));
            Assert.That(handler.BgmVolume.CurrentValue, Is.EqualTo(0.2f));
        }

        [Test, Description("W25-02")]
        public void ResetRequiresAnAnswerAndFailuresAllowRetry()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            Click("Reset");
            Assert.That(view.GetComponentsInChildren<Slider>(), Is.Empty);
            Click("Cancel");
            Assert.That(handler.Answers, Is.EqualTo(new[] { false }));
            Click("Reset");
            Click("Confirm");
            Assert.That(handler.Answers, Is.EqualTo(new[] { false, true }));
            Assert.That(Label("Error"), Is.EqualTo(CommonUiTextKeys.ResetFailed));
            handler.FailSave = true;
            Click("Close");
            Assert.That(Label("Error"), Is.EqualTo(CommonUiTextKeys.SaveFailed));
            Assert.That(handler.IsOpen.CurrentValue, Is.True);
            handler.FailSave = false;
            Click("Close");
            Assert.That(view.GetComponentsInChildren<Button>(), Is.Empty);
            handler.Open();
            Assert.That(view.GetComponentsInChildren<TMP_Text>().Any(t => t.name == "Error"), Is.False);
        }

        [UnityTest, Description("W25-03")]
        public IEnumerator ReturnsOnlyToTheCallerAndDoesNotResume()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            using var start = new Caller();
            using var pause = new Caller();
            start.Open(handler);
            Click("Close");
            Assert.That((start.Closed, pause.Closed), Is.EqualTo((1, 0)));

            Time.timeScale = 0;
            pause.Open(handler);
            yield return null;
            var bgm = Find<Slider>("Bgm");
            Assert.That(bgm.IsInteractable(), Is.True);
            bgm.value = 0.9f;
            Click("Reset");
            yield return null;
            Click("Cancel");
            Assert.That(pause.Closed, Is.Zero);
            Click("Close");
            yield return null;
            Assert.That((start.Closed, pause.Closed), Is.EqualTo((1, 1)));
            Assert.That(handler.CloseRequests, Is.EqualTo(2));
            Assert.That(handler.Changes, Is.EqualTo(new[] { ("Bgm", 0.9f) }));
            Assert.That(handler.Answers, Is.EqualTo(new[] { false }));
            Assert.That(game.Resumes, Is.Zero);
            Assert.That(Time.timeScale, Is.Zero);
        }

        [Test, Description("W25-04")]
        public void OnlyWheelChangesAndDisposalRemovesListeners()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            var presenter = scope.Resolve<SettingsPresenter>();
            presenter.Initialize();
            handler.Open();
            var wheel = Find<Slider>("Wheel");
            wheel.value = 1.5f;
            Click("Close");
            handler.Open();
            Assert.That(Label("WheelValue"), Is.EqualTo("150%"));
            Assert.That(wheel.value, Is.EqualTo(1.5f));
            presenter.Dispose();
            wheel.value = 0.5f;
            Assert.That(handler.Changes, Is.EqualTo(new[] { ("Wheel", 1.5f) }));
        }

        [Test, Description("W25-05")]
        public void ReloadsLabelsForBothCallersWithoutChangingValues()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            using var start = new Caller();
            using var pause = new Caller();
            foreach (var caller in new[] { start, pause })
            {
                texts.Prefix = caller == start ? "Start/" : "Pause/";
                caller.Open(handler);
                Assert.That(Label("Title"), Is.EqualTo(texts.GetText(CommonUiTextKeys.Settings)));
                Assert.That(Label("BgmLabel"), Is.EqualTo(texts.GetText(CommonUiTextKeys.BgmVolume)));
                Assert.That(Label("SeLabel"), Is.EqualTo(texts.GetText(CommonUiTextKeys.SeVolume)));
                Assert.That(Label("WheelLabel"), Is.EqualTo(texts.GetText(CommonUiTextKeys.WheelSensitivity)));
                Assert.That(Caption("Reset"), Is.EqualTo(texts.GetText(CommonUiTextKeys.ResetHighScore)));
                Assert.That(Caption("Close"), Is.EqualTo(texts.GetText(CommonUiTextKeys.Close)));
                Click("Reset");
                Assert.That(Label("Question"), Is.EqualTo(texts.GetText(CommonUiTextKeys.ConfirmReset)));
                Assert.That(Caption("Confirm"), Is.EqualTo(texts.GetText(CommonUiTextKeys.Confirm)));
                Assert.That(Caption("Cancel"), Is.EqualTo(texts.GetText(CommonUiTextKeys.Cancel)));
                Click("Confirm");
                Assert.That(Label("Error"), Is.EqualTo(texts.GetText(CommonUiTextKeys.ResetFailed)));
                handler.FailSave = true;
                Click("Close");
                Assert.That(Label("Error"), Is.EqualTo(texts.GetText(CommonUiTextKeys.SaveFailed)));
                handler.FailSave = false;
                Click("Close");
            }
            Assert.That(handler.Changes, Is.Empty);
        }

        // W55：画面の形は画像ファイルを使わず実行時に作り、押せる部分は決まったところだけにする
        [Test, Description("W55")]
        public void PrefabKeepsImageFilesOutAndOnlyControlsTakePointerInput()
        {
            var prefab = Resources.Load<GameObject>("SettingsView");
            foreach (var image in prefab.GetComponentsInChildren<Image>(true))
                Assert.That(image.sprite == null, Is.True, image.name + " が画像ファイルを直接参照している");
            foreach (var image in prefab.GetComponentsInChildren<RawImage>(true))
                Assert.That(image.texture == null, Is.True, image.name + " が画像ファイルを直接参照している");
            var targets = prefab.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name);
            Assert.That(targets, Is.EquivalentTo(new[] { "Overlay", "Bgm", "Se", "Wheel", "Reset", "Close", "Cancel", "Confirm" }));
        }

        static int GeneratedArt() =>
            Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name == "SettingsView Generated") +
            Resources.FindObjectsOfTypeAll<Sprite>().Count(t => t.name == "SettingsView Generated");

        [UnityTest, Description("W55")]
        public IEnumerator GeneratedArtIsDestroyedWithTheView()
        {
            int before = GeneratedArt();
            var second = Object.Instantiate(Resources.Load<GameObject>("SettingsView"));
            Assert.That(GeneratedArt(), Is.GreaterThan(before), "窓・ボタン・スライダーの絵が作られている");
            Object.Destroy(second);
            yield return null;
            yield return null;
            Assert.That(GeneratedArt(), Is.EqualTo(before), "作った Texture2D・Sprite を破棄する");
        }

        [Test, Description("W55")]
        public void SliderFillFollowsTheValue()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            Find<Slider>("Se").value = 0.25f;
            var fill = (RectTransform)Find<Slider>("Se").fillRect;
            Assert.That(fill.anchorMax.x, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(Find<Slider>("Wheel").maxValue, Is.EqualTo(2f));
        }

        [Test, Description("W55")]
        public void ButtonsReactToHoverPressAndFocusByShape()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            var button = Find<Button>("Close");
            var go = button.gameObject;
            var border = button.transform.Find("Border");
            float rest = border.localPosition.y;
            PointerEventData Pointer() => new PointerEventData(null) { button = PointerEventData.InputButton.Left };

            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(1.055f).Within(1e-4f), "載せると大きくなる");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(0.96f).Within(1e-4f), "押すと小さくなる");
            Assert.That(border.localPosition.y, Is.LessThan(rest), "押すと面が下がり、影が見える幅が縮む");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerExitHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(border.localPosition.y, Is.EqualTo(rest).Within(1e-3f));

            var ring = button.transform.Find("Ring").gameObject;
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.selectHandler);
            Assert.That(ring.activeSelf, Is.False, "クリックで選ばれたときは枠を出さない");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.deselectHandler);
            ExecuteEvents.Execute(go, new BaseEventData(null), ExecuteEvents.selectHandler);
            Assert.That(ring.activeSelf, Is.True, "キーボードなどで選んだときは枠（形）を出す");
            ExecuteEvents.Execute(go, new BaseEventData(null), ExecuteEvents.deselectHandler);
            Assert.That(ring.activeSelf, Is.False);

            // スライダーのつまみも、載せると大きくなり、キーボードで選ぶと枠が出る
            var slider = Find<Slider>("Bgm");
            var handle = slider.handleRect;
            ExecuteEvents.Execute(slider.gameObject, Pointer(), ExecuteEvents.pointerEnterHandler);
            Assert.That(handle.localScale.x, Is.GreaterThan(1f));
            ExecuteEvents.Execute(slider.gameObject, Pointer(), ExecuteEvents.pointerExitHandler);
            Assert.That(handle.localScale.x, Is.EqualTo(1f).Within(1e-4f));
            ExecuteEvents.Execute(slider.gameObject, new BaseEventData(null), ExecuteEvents.selectHandler);
            Assert.That(handle.Find("Ring").gameObject.activeSelf, Is.True);
        }

        static LifetimeScope CreateRoot(Storage storage)
        {
            var data = ContentData.Read(file =>
                Resources.Load<TextAsset>("W38/" + Path.GetFileNameWithoutExtension(file)).bytes);
            return LifetimeScope.Create(builder =>
            {
                builder.RegisterInstance(new GameContent(data, "normal").Catalog);
                builder.RegisterPresentationServices();
                builder.RegisterInstance<ISettingsStore>(storage);
                builder.RegisterInstance<IHighScoreResetter>(storage);
                builder.Register<SettingsService>(Lifetime.Singleton).As<ISettingsReader, ISettingsWriter>();
            });
        }

        [UnityTest, Description("W25-03")]
        public IEnumerator RegisteredSettingsCloseByPointerWhilePaused()
        {
            // 前のテストの Destroy が反映されてからシーン内の共用 Prefab を検索する。
            yield return null;
            var storage = new Storage();
            using var root = CreateRoot(storage);
            using var scope = root.CreateChild(builder =>
            {
                builder.RegisterInstance<IGameControl>(game);
                builder.RegisterSettingsUI();
            });
            Assert.That(scope.Container.Resolve<SettingsView>(), Is.SameAs(view));
            var screen = scope.Container.Resolve<ISettingsScreen>();
            using var start = new Caller();
            using var pause = new Caller();
            // 先行テストの Action が参照する機器を残し、設定画面の UI だけを仮想マウスに限定する。
            using var actions = new DefaultInputActions();
            var point = InputActionReference.Create(actions.UI.Point);
            var click = InputActionReference.Create(actions.UI.Click);
            var events = new GameObject("Settings test EventSystem");
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                // バッチ実行では Game ビューにフォーカスがなく、追加時に無効になることがある。
                InputSystem.EnableDevice(mouse);
                actions.devices = new InputDevice[] { mouse };
                events.SetActive(false);
                events.AddComponent<EventSystem>();
                var module = events.AddComponent<InputSystemUIInputModule>();
                module.point = point;
                module.leftClick = click;
                events.SetActive(true);
                start.Open(screen);
                yield return null;
                yield return ClickClose(mouse, module);
                Assert.That((start.Closed, pause.Closed, storage.Saves), Is.EqualTo((1, 0, 1)));

                Time.timeScale = 0;
                pause.Open(screen);
                yield return null;
                yield return ClickClose(mouse, module);
                Assert.That((start.Closed, pause.Closed, storage.Saves), Is.EqualTo((1, 1, 2)));
                Assert.That(screen.IsOpen.CurrentValue, Is.False);
                Assert.That(game.Resumes, Is.Zero);
                Assert.That(Time.timeScale, Is.Zero);
            }
            finally
            {
                events.SetActive(false);
                Object.Destroy(events);
                Object.Destroy(point);
                Object.Destroy(click);
                InputSystem.RemoveDevice(mouse);
            }
        }

        IEnumerator ClickClose(Mouse mouse, InputSystemUIInputModule module)
        {
            var close = Find<Button>("Close");
            var rect = (RectTransform)close.transform;
            var center = RectTransformUtility.WorldToScreenPoint(view.GetComponent<Canvas>().worldCamera,
                rect.TransformPoint(rect.rect.center));
            // 非フォーカス時の既定の更新先は Editor なので、プレイヤーの入力状態を明示して更新する。
            var state = new MouseState { position = center };
            InputState.Change(mouse, state, InputUpdateType.Dynamic);
            yield return null;
            Assert.That(module.GetLastRaycastResult(mouse.deviceId).gameObject, Is.SameAs(close.gameObject));
            InputState.Change(mouse, state.WithButton(MouseButton.Left), InputUpdateType.Dynamic);
            yield return null;
            InputState.Change(mouse, state.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
            yield return null;
            Assert.That(close.gameObject.activeInHierarchy, Is.False);
        }

        [UnityTest, Description("W25-05 / W41")]
        public IEnumerator ReadsCatalogTextAndSavesThroughTheSettingsHandler()
        {
            yield return null;
            var storage = new Storage();
            using var root = CreateRoot(storage);
            using var scope = root.CreateChild(builder => builder.RegisterSettingsUI());
            var screen = scope.Container.Resolve<ISettingsScreen>();
            screen.Open();
            Assert.That(Label("Title"), Is.EqualTo("設定"));
            Assert.That(Label("WheelLabel"), Is.EqualTo("ホイール感度"));
            Find<Slider>("Wheel").value = 1.25f;
            Click("Reset");
            Assert.That(Label("Question"), Is.EqualTo("最高得点をリセットしますか？"));
            Click("Confirm");
            Assert.That(Label("Error"), Is.EqualTo("最高得点をリセットできませんでした"));
            Click("Close");
            Assert.That(screen.IsOpen.CurrentValue, Is.False);
            Assert.That(storage.Saved.WheelSensitivity, Is.EqualTo(1.25f));
        }
    }
}
