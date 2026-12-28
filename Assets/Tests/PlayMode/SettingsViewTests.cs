using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
            // 実際の文言を当てる試験用。ここに無いキーは Prefix + キー。
            public readonly Dictionary<string, string> Fixed = new Dictionary<string, string>();
            public string GetText(string key) => Fixed.TryGetValue(key, out var text) ? text : Prefix + key;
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
            builder.RegisterInstance<IAudioPlayer>(new RecordingSePlayer());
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

        [Test]
        public void ConfirmSoundPlaysOnceForEachButtonAndNotForSliderChangesOrOpening()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            var presenter = scope.Resolve<SettingsPresenter>();
            presenter.Initialize();
            var audio = (RecordingSePlayer)scope.Resolve<IAudioPlayer>();
            handler.Open();
            Find<Slider>("Se").value = 0.4f;
            Assert.That(audio.Played, Is.Empty);

            Click("Reset");
            Assert.That(audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 1)));
            Click("Cancel");
            Assert.That(audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 2)));
            Click("Reset");
            Assert.That(audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 3)));
            Click("Confirm");
            Assert.That(audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 4)));
            Click("Close");
            Assert.That(audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 5)));
            handler.Open();
            Assert.That(audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 5)));
            var close = Find<Button>("Close");
            Click("CloseX");
            Assert.That(audio.Played, Is.EqualTo(Enumerable.Repeat(AudioIds.UiConfirm, 6)));

            presenter.Dispose();
            close.onClick.Invoke();
            Assert.That(audio.Played, Has.Count.EqualTo(6));
        }

        [Test]
        public void DisposedButtonsPlayNoConfirmSoundAndSendNoRequests()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            var presenter = scope.Resolve<SettingsPresenter>();
            presenter.Initialize();
            var audio = (RecordingSePlayer)scope.Resolve<IAudioPlayer>();
            handler.Open();
            // Dispose は画面を隠すので、ボタンは表示されている間に取っておく
            var reset = Find<Button>("Reset");
            var close = Find<Button>("Close");
            var closeX = Find<Button>("CloseX");
            Click("Reset");
            var confirm = Find<Button>("Confirm");
            var cancel = Find<Button>("Cancel");
            Click("Cancel");
            Assert.That(audio.Played, Has.Count.EqualTo(2));
            Assert.That(handler.Answers, Is.EqualTo(new[] { false }));
            Assert.That(handler.CloseRequests, Is.Zero);
            Assert.That(handler.Dialog.CurrentValue, Is.EqualTo(SettingsDialog.None));
            Assert.That(handler.IsOpen.CurrentValue, Is.True);

            presenter.Dispose();
            foreach (var button in new[] { reset, confirm, cancel, close, closeX })
            {
                button.onClick.Invoke();
                Assert.That(audio.Played, Has.Count.EqualTo(2), button.name);
                Assert.That(handler.Answers, Is.EqualTo(new[] { false }), button.name);
                Assert.That(handler.CloseRequests, Is.Zero, button.name);
                Assert.That(handler.Dialog.CurrentValue, Is.EqualTo(SettingsDialog.None), button.name);
                Assert.That(handler.IsOpen.CurrentValue, Is.True, button.name);
            }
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

        // W82（#218）：ボタンの文字の字間は、表示する文字数で決める。2〜3字は 12、4字は 8、5字以上は 5、0〜1字は 0。⚠ は数えない。
        // Settings の View の決まりの関数は内部なので、名前で呼ぶ。
        [TestCase("", 0f)]
        [TestCase("あ", 0f)]
        [TestCase("閉じる", 12f)]
        [TestCase("決定", 12f)]
        [TestCase("あいうえ", 8f)]
        [TestCase("キャンセル", 5f)]
        [TestCase("リセットする", 5f)]
        [TestCase("最高得点をリセット", 5f)]
        [TestCase("\u26A0最高得点をリセット", 5f)]
        [TestCase("\u26A0あい", 12f)]
        [TestCase("\u26A0あいうえ", 8f)]
        public void W82_ButtonSpacingFollowsTheCharacterCount(string text, float expected)
        {
            var method = typeof(SettingsView).GetMethod("ButtonSpacing", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That((float)method.Invoke(null, new object[] { text }), Is.EqualTo(expected), text);
        }

        [TestCase("決定", 12f)]
        [TestCase("リセットする", 5f)]
        public void W82_SettingsButtonsGetTheirSpacingAndStayInsideTheButton(string confirmText, float confirmSpacing)
        {
            texts.Fixed[CommonUiTextKeys.Close] = "閉じる";
            texts.Fixed[CommonUiTextKeys.ResetHighScore] = "最高得点をリセット";
            texts.Fixed[CommonUiTextKeys.Cancel] = "キャンセル";
            texts.Fixed[CommonUiTextKeys.Confirm] = confirmText;
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            // 開き直しても、文言を入れ直しても変わらない。
            for (var round = 0; round < 2; round++)
            {
                if (round == 1)
                {
                    Click("Close");
                    handler.Open();
                }
                var expected = new[] { ("Close", 12f), ("Reset", 5f) };
                Canvas.ForceUpdateCanvases();
                foreach (var (name, spacing) in expected) AssertCaption(name, spacing);
                Click("Reset");
                Canvas.ForceUpdateCanvases();
                AssertCaption("Cancel", 5f);
                AssertCaption("Confirm", confirmSpacing);
                Click("Cancel");
            }
            // ボタン以外の文字（見出し・項目名・数字・問いかけ）は Prefab のまま。
            var prefab = Resources.Load<GameObject>("SettingsView");
            var others = view.GetComponentsInChildren<TMP_Text>(true).Where(t => t.GetComponentInParent<Button>(true) == null).ToArray();
            var originals = prefab.GetComponentsInChildren<TMP_Text>(true).Where(t => t.GetComponentInParent<Button>(true) == null).ToArray();
            Assert.That(others.Select(t => t.name), Is.EqualTo(originals.Select(t => t.name)));
            for (var i = 0; i < others.Length; i++)
                Assert.That(others[i].characterSpacing, Is.EqualTo(originals[i].characterSpacing), others[i].name);
        }

        void AssertCaption(string buttonName, float spacing)
        {
            var caption = Find<Button>(buttonName).GetComponentInChildren<TMP_Text>();
            Assert.That(caption.characterSpacing, Is.EqualTo(spacing), buttonName + " の字間");
            caption.ForceMeshUpdate();
            Assert.That(caption.textInfo.lineCount, Is.EqualTo(1), buttonName);
            Assert.That(caption.textBounds.size.x, Is.LessThanOrEqualTo(caption.rectTransform.rect.width + 0.01f), buttonName + " の幅");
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
            Assert.That(targets, Is.EquivalentTo(new[] { "Overlay", "Bgm", "Se", "Wheel", "Reset", "Close", "CloseX", "Cancel", "Confirm" }));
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

        // カプセルのボタンは、選ぶと持ち上がって呼吸し、押すと沈む（W85、#218）。スライダーのつまみは今までどおり形で示す
        [UnityTest, Description("W55 / W85-07")]
        public IEnumerator ButtonsReactToHoverPressAndFocusByShape()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            PointerEventData Pointer() => new PointerEventData(null) { button = PointerEventData.InputButton.Left };

            foreach (var capsule in Capsules)
            {
                if (capsule.Path == CancelPath) Click("Reset");
                var go = Part(capsule.Path).gameObject;
                Assert.That(Part(capsule.Path).Find("Ring") == null, Is.True, capsule.Path + " に選択の枠が残っている");
                AssertAtRest(capsule, "ふだん");

                foreach (var byPointer in new[] { true, false })
                {
                    string what = byPointer ? "載せたとき" : "キーボードなどで選んだとき";
                    if (byPointer) ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
                    else ExecuteEvents.Execute(go, new BaseEventData(null), ExecuteEvents.selectHandler);
                    yield return new WaitForSecondsRealtime(0.3f);
                    AssertLifted(capsule, what);

                    ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
                    // 待たずに、その場で沈む
                    // 面は選択中の面の 85%、文字（Reset は ⚠ も）はその色の 85%（W88）。枠・影の色はふだんのまま
                    AssertPose(capsule, -12f, 1f, 1f, 4f, Shaded(Hex(capsule.SelectedFace), 0.85f), 0.85f, "押した直後");
                    ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
                    yield return new WaitForSecondsRealtime(0.25f);
                    AssertLifted(capsule, "離した後");

                    if (byPointer) ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerExitHandler);
                    else ExecuteEvents.Execute(go, new BaseEventData(null), ExecuteEvents.deselectHandler);
                    yield return new WaitForSecondsRealtime(0.25f);
                    AssertAtRest(capsule, what + "の後");
                }

                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.selectHandler);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertAtRest(capsule, "クリックで選ばれただけのとき");
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.deselectHandler);
            }
            Click("Cancel");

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

        // ---- W76：Figma v2 に合わせた設定画面と、右上の × ----

        Transform Part(string path)
        {
            var part = view.transform.Find(path);
            Assert.That(part != null, Is.True, path);
            return part;
        }

        RectTransform Rect(string path) => (RectTransform)Part(path);
        Image Picture(string path) => Part(path).GetComponent<Image>();

        static Color Hex(string hex, float alpha = 1f)
        {
            var value = Convert.ToInt32(hex.TrimStart('#'), 16);
            return new Color(((value >> 16) & 255) / 255f, ((value >> 8) & 255) / 255f, (value & 255) / 255f, alpha);
        }

        static void AssertColor(Color actual, Color expected, string what)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.003f), what + " の赤");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.003f), what + " の緑");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.003f), what + " の青");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.003f), what + " の不透明度");
        }

        static void AssertVector(Vector2 actual, float x, float y, string what)
        {
            Assert.That(actual.x, Is.EqualTo(x).Within(0.5f), what + " の x");
            Assert.That(actual.y, Is.EqualTo(y).Within(0.5f), what + " の y");
        }

        [Test, Description("W76")]
        public void CornerCloseRequestsCloseOnceAndStopsAfterDispose()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            var presenter = scope.Resolve<SettingsPresenter>();
            presenter.Initialize();
            handler.Open();
            var cornerClose = Find<Button>("CloseX");
            cornerClose.onClick.Invoke();
            Assert.That(handler.CloseRequests, Is.EqualTo(1));
            Assert.That(handler.IsOpen.CurrentValue, Is.False);
            Assert.That(handler.Answers, Is.Empty);
            Assert.That(handler.Changes, Is.Empty);

            handler.Open();
            presenter.Dispose();
            cornerClose.onClick.Invoke();
            Assert.That(handler.CloseRequests, Is.EqualTo(1), "破棄の後は × を押しても閉じる要求を送らない");
        }

        [Test, Description("W76")]
        public void CornerCloseKeepsTheScreenOpenWhenSavingFails()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            handler.FailSave = true;
            Click("CloseX");
            Assert.That(handler.IsOpen.CurrentValue, Is.True);
            Assert.That(Label("Error"), Is.EqualTo(CommonUiTextKeys.SaveFailed));
            handler.FailSave = false;
            Click("CloseX");
            Assert.That(handler.IsOpen.CurrentValue, Is.False);
            Assert.That(handler.CloseRequests, Is.EqualTo(2));
        }

        [Test, Description("W76")]
        public void CornerCloseIsHiddenWhileConfirmingReset()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            var cornerClose = Find<Button>("CloseX");
            Click("Reset");
            Assert.That(cornerClose.gameObject.activeInHierarchy, Is.False, "確認を出している間は × を押せない");
            Click("Cancel");
            Assert.That(cornerClose.gameObject.activeInHierarchy, Is.True);
            Click("CloseX");
            Assert.That(handler.CloseRequests, Is.EqualTo(1));
        }

        static bool IsNothing(Object target) => target == null;

        [Test, Description("W76")]
        public void NavigationKeepsTheCurrentOrderAndSkipsTheCornerClose()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            var bgm = Find<Slider>("Bgm");
            var se = Find<Slider>("Se");
            var wheel = Find<Slider>("Wheel");
            var reset = Find<Button>("Reset");
            var close = Find<Button>("Close");
            var cornerClose = Find<Button>("CloseX");

            // × はマウスで押すだけ。キーボード・コントローラーで選ぶ順番には入れない
            Assert.That(IsNothing(bgm.FindSelectableOnUp()), Is.True, "BGM の上に移動先は無い");
            Assert.That(bgm.FindSelectableOnDown(), Is.SameAs(se));
            Assert.That(se.FindSelectableOnUp(), Is.SameAs(bgm));
            Assert.That(se.FindSelectableOnDown(), Is.SameAs(wheel));
            Assert.That(wheel.FindSelectableOnUp(), Is.SameAs(se));
            Assert.That(wheel.FindSelectableOnDown(), Is.SameAs(close));
            Assert.That(reset.FindSelectableOnUp(), Is.SameAs(se));
            Assert.That(reset.FindSelectableOnRight(), Is.SameAs(close));
            Assert.That(close.FindSelectableOnUp(), Is.SameAs(wheel));
            Assert.That(close.FindSelectableOnLeft(), Is.SameAs(reset));
            foreach (var slider in new[] { bgm, se, wheel })
            {
                // 左右に移動先があると、左右キーで値が変わらなくなる
                Assert.That(IsNothing(slider.FindSelectableOnLeft()), Is.True, slider.name);
                Assert.That(IsNothing(slider.FindSelectableOnRight()), Is.True, slider.name);
            }
            // × は自動の移動先の候補に入れない（後ろの画面のボタンから右を押したとき × に移らない）
            Assert.That(cornerClose.navigation.mode, Is.EqualTo(Navigation.Mode.None));
            Assert.That(IsNothing(cornerClose.FindSelectableOnUp()), Is.True);
            Assert.That(IsNothing(cornerClose.FindSelectableOnDown()), Is.True);
            Assert.That(IsNothing(cornerClose.FindSelectableOnLeft()), Is.True);
            Assert.That(IsNothing(cornerClose.FindSelectableOnRight()), Is.True);
        }

        [Test, Description("W76")]
        public void CornerCloseReactsToHoverAndPressWithoutTheFocusRing()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            var go = Find<Button>("CloseX").gameObject;
            var ring = go.transform.Find("Ring");
            Assert.That(ring != null, Is.True);
            PointerEventData Pointer() => new PointerEventData(null) { button = PointerEventData.InputButton.Left };

            Assert.That(ring.gameObject.activeSelf, Is.False, "最初は選択の枠を出さない");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.selectHandler);
            Assert.That(ring.gameObject.activeSelf, Is.False, "クリックで選ばれたときは枠を出さない");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.deselectHandler);

            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(1.055f).Within(1e-4f), "載せると大きくなる");
            Assert.That(ring.gameObject.activeSelf, Is.False, "載せても枠は出ない");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(0.96f).Within(1e-4f), "押すと小さくなる");
            Assert.That(ring.gameObject.activeSelf, Is.False, "押しても枠は出ない");
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerExitHandler);
            Assert.That(go.transform.localScale.x, Is.EqualTo(1f).Within(1e-4f), "離して外すと元の大きさ");
            Assert.That(ring.gameObject.activeSelf, Is.False, "外した後も枠は出ない");
        }

        [Test, Description("W76")]
        public void PanelAndHeaderMatchTheV2Design()
        {
            AssertColor(Picture("Overlay").color, new Color(0f, 0f, 0f, 0.6f), "暗幕");
            Assert.That(Picture("Overlay").raycastTarget, Is.True, "暗幕は後ろの画面の操作を止める");

            var panel = Rect("Overlay/Panel");
            AssertVector(panel.sizeDelta, 2227.2f, 1598.4f, "パネル");
            Assert.That(Picture("Overlay/Panel").sprite.border.x, Is.EqualTo(77f), "パネルの角丸");
            AssertColor(Picture("Overlay/Panel").color, Hex("#39239E"), "パネルの枠");
            AssertColor(Picture("Overlay/Panel/Face").color, Hex("#FFFDFA"), "パネルの面");

            var shadow = Rect("Overlay/Shadow");
            AssertVector(shadow.sizeDelta, 2227.2f, 1598.4f, "影の板");
            AssertVector(shadow.anchoredPosition - panel.anchoredPosition, 14f, -16f, "影の板のずれ");
            AssertColor(Picture("Overlay/Shadow").color, Hex("#39239E"), "影の板");
            Assert.That(Picture("Overlay/Shadow").sprite.border.x, Is.EqualTo(77f), "影の板の角丸");

            AssertColor(Picture("Overlay/Panel/Header").color, Hex("#6564BD"), "見出しの帯");
            var title = Part("Overlay/Panel/Title").GetComponent<TMP_Text>();
            AssertColor(title.color, Color.white, "見出しの文字");
            AssertVector(Rect("Overlay/Panel/Title").anchoredPosition, 0f, 670.2f, "見出しの位置");

            var cornerClose = Rect("Overlay/Panel/Controls/CloseX");
            AssertVector(cornerClose.sizeDelta, 112f, 112f, "×");
            AssertVector(cornerClose.anchoredPosition, 994.4f, 669.2f, "× の位置");
            AssertVector(Rect("Overlay/Panel/Controls/CloseX/Face").sizeDelta, 112f, 112f, "× の面");
            AssertColor(Picture("Overlay/Panel/Controls/CloseX/Face").color, new Color(1f, 1f, 1f, 0.22f), "× の面");
            AssertVector(Rect("Overlay/Panel/Controls/CloseX/Border").sizeDelta, 112f, 112f, "× の枠");
            AssertColor(Picture("Overlay/Panel/Controls/CloseX/Border").color, new Color(1f, 1f, 1f, 0.7f), "× の枠");
            AssertColor(Picture("Overlay/Panel/Controls/CloseX/Cross").color, Color.white, "× の印");
            Assert.That(Picture("Overlay/Panel/Controls/CloseX/Cross").sprite != null, Is.True, "× の印の絵");
        }

        [Test, Description("W76")]
        public void SlidersAndRowLinesMatchTheV2Design()
        {
            var rows = new[] { ("Bgm", 329.2f), ("Se", 61.2f), ("Wheel", -206.8f) };
            foreach (var (name, y) in rows)
            {
                string slider = "Overlay/Panel/Controls/" + name;
                var body = Rect(slider);
                AssertVector(body.anchoredPosition, 190f, y, name + " の位置");
                // 溝は本体いっぱいに広げて、縦だけ縮める（枠の線の中心で Figma の 443×28 の 2 倍）
                AssertVector(body.sizeDelta + Rect(slider + "/Trough").sizeDelta, 894f, 64f, name + " の溝");
                AssertVector(body.sizeDelta + Rect(slider + "/Inner").sizeDelta, 878f, 48f, name + " の溝の中");
                AssertColor(Picture(slider + "/Trough").color, Hex("#39239E"), name + " の溝の枠");
                AssertColor(Picture(slider + "/Inner").color, Hex("#F3EDFF"), name + " の溝の面");
                AssertColor(Picture(slider + "/Track/Fill").color, Hex("#FFD056"), name + " の中身");
                AssertColor(Picture(slider + "/Track/Handle/Face").color, Hex("#FF6D8A"), name + " のつまみ");
                AssertColor(Picture(slider + "/Track/Handle/Ink").color, Hex("#39239E"), name + " のつまみの枠");
                AssertVector(Rect(slider + "/Track/Handle/Ink").sizeDelta, 104f, 104f, name + " のつまみの枠");
                AssertVector(Rect(slider + "/Track/Handle/Face").sizeDelta, 84f, 84f, name + " のつまみの面");
                AssertVector(Rect(slider + "/Track/Handle/Shadow").anchoredPosition, 0f, -8.4f, name + " のつまみの影");
                Assert.That(Picture(slider + "/Track/Handle/Ink").sprite.border.x, Is.EqualTo(52f), name + " のつまみの枠の丸み");
                Assert.That(Picture(slider + "/Track/Handle/Face").sprite.border.x, Is.EqualTo(42f), name + " のつまみの面の丸み");
            }
            AssertVector(Rect("Overlay/Panel/Controls/Wheel/Mark").anchoredPosition, 0f, -61.2f, "ホイールの目印");

            var dashes = view.GetComponentsInChildren<RawImage>(true);
            Assert.That(dashes, Has.Length.EqualTo(3), "行の間の点線は 3 本");
            Assert.That(dashes.Count(d => ColorEquals(d.color, Hex("#FFDED6"))), Is.EqualTo(2), "薄いピンクが 2 本");
            Assert.That(dashes.Count(d => ColorEquals(d.color, Hex("#E6DCF0"))), Is.EqualTo(1), "薄い紫が 1 本");
            foreach (var dash in dashes)
                Assert.That(dash.texture != null, Is.True, dash.name + " の点線の絵");
        }

        static bool ColorEquals(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.003f && Mathf.Abs(a.g - b.g) < 0.003f &&
            Mathf.Abs(a.b - b.b) < 0.003f && Mathf.Abs(a.a - b.a) < 0.003f;

        [TestCase("Overlay/Panel/Controls/Reset", 820f, 176f, "#D63348", "#FFF7F7", "#D63348", 0.35f, 18f, -10f, "#C4243B")]
        [TestCase("Overlay/Panel/Controls/Close", 520f, 176f, "#8F88C7", "#FAF8FF", "#C5BFE8", 1f, 16f, -8f, "#554B8F")]
        [TestCase("Overlay/Panel/Confirmation/Cancel", 780f, 192f, "#8F88C7", "#FAF8FF", "#C5BFE8", 1f, 16f, -8f, "#554B8F")]
        [TestCase("Overlay/Panel/Confirmation/Confirm", 780f, 192f, "#3A22A6", "#D93848", "#3A22A6", 1f, 24f, -16f, "#FFFFFF")]
        [Description("W76")]
        public void ButtonsUseTheV2CapsuleStyles(string path, float width, float height, string border, string face,
            string shadow, float shadowAlpha, float shrink, float shadowY, string caption)
        {
            AssertVector(Rect(path).sizeDelta, width, height, path);
            // 押せるものは両端が丸いカプセル（角の半径 = 高さ ÷ 2）
            Assert.That(Picture(path + "/Border").sprite.border.x, Is.EqualTo(height / 2f).Within(0.5f), path + " の枠の丸み");
            AssertColor(Picture(path + "/Border").color, Hex(border), path + " の枠");
            AssertColor(Picture(path + "/Face").color, Hex(face), path + " の面");
            AssertColor(Picture(path + "/Shadow").color, Hex(shadow, shadowAlpha), path + " の影");
            AssertVector(Rect(path + "/Face").sizeDelta, -shrink, -shrink, path + " の面の縮み");
            AssertVector(Rect(path + "/Shadow").anchoredPosition, 0f, shadowY, path + " の影");
            AssertColor(Part(path + "/Caption").GetComponent<TMP_Text>().color, Hex(caption), path + " の文字");
            Assert.That(Part(path + "/Face").GetComponent("GradientTint"), Is.Null, path + " の面に別の色の重ねが残っている");
            Assert.That(Part(path).Find("Ring") == null, Is.True, path + " に選択の枠が残っている（W85）");
        }

        [Test, Description("W76")]
        public void ResetButtonShowsAWarningMarkBeforeItsCaption()
        {
            string reset = "Overlay/Panel/Controls/Reset";
            var warning = Picture(reset + "/Warning");
            Assert.That(warning.sprite != null, Is.True, "⚠ は実行時に作った絵");
            Assert.That(warning.raycastTarget, Is.False);
            Assert.That(Part(reset + "/Warning").GetSiblingIndex(), Is.GreaterThan(Part(reset + "/Face").GetSiblingIndex()));
            Assert.That(Rect(reset + "/Warning").anchoredPosition.x, Is.LessThan(Rect(reset + "/Caption").anchoredPosition.x),
                "⚠ は文字の前（左）にある");
        }

        // ---- W85（#218）：カプセルのボタンは、選択中に青緑の枠を出さず、持ち上がって呼吸する。長さは Canvas の単位 ----

        const string ResetPath = "Overlay/Panel/Controls/Reset";
        const string ClosePath = "Overlay/Panel/Controls/Close";
        const string CancelPath = "Overlay/Panel/Confirmation/Cancel";
        const string ConfirmPath = "Overlay/Panel/Confirmation/Confirm";

        readonly struct Capsule
        {
            public readonly string Path, Border, Face, SelectedFace, Caption;
            // 面の縮み（枠の太さの2倍）と、ふだん・選択中の影の幅
            public readonly float Shrink, Shadow, SelectedShadow;

            public Capsule(string path, string border, string face, string selectedFace, string caption, float shrink, float shadow,
                float selectedShadow)
            {
                Path = path;
                Border = border;
                Face = face;
                SelectedFace = selectedFace;
                Caption = caption;
                Shrink = shrink;
                Shadow = shadow;
                SelectedShadow = selectedShadow;
            }
        }

        static readonly Capsule Reset = new Capsule(ResetPath, "#D63348", "#FFF7F7", "#FFFFFF", "#C4243B", 18f, 10f, 18f);
        static readonly Capsule Close = new Capsule(ClosePath, "#8F88C7", "#FAF8FF", "#FFFFFF", "#554B8F", 16f, 8f, 16f);
        static readonly Capsule Cancel = new Capsule(CancelPath, "#8F88C7", "#FAF8FF", "#FFFFFF", "#554B8F", 16f, 8f, 16f);
        static readonly Capsule Confirm = new Capsule(ConfirmPath, "#3A22A6", "#D93848", "#DF5663", "#FFFFFF", 24f, 16f, 24f);
        // 確認の2つ（Cancel・Confirm）は後ろに置く。確認を開いてから調べる
        static readonly Capsule[] Capsules = { Reset, Close, Cancel, Confirm };

        // 押している間の色（W86・W88）。元の RGB に 0.85 を掛け、透明度は変えない（白を混ぜない）。面の元は選択中の面、文字と ⚠ の元はふだんの色。shade は掛ける倍率（ふだんは 1）
        static Color Shaded(Color color, float shade) => new Color(color.r * shade, color.g * shade, color.b * shade, color.a);

        // face は面の色、shade は文字と ⚠ に掛ける倍率（押している間は 0.85、ほかは 1）
        void AssertPose(Capsule capsule, float lift, float minScale, float maxScale, float shadow, Color face, float shade, string what)
        {
            string path = capsule.Path;
            what = path + " " + what;
            float scale = Rect(path + "/Face").localScale.x;
            Assert.That(scale, Is.InRange(minScale - 0.0001f, maxScale + 0.0001f), what + " の大きさ");
            var parts = new List<(string, Vector2)> { ("Border", Vector2.zero), ("Face", Vector2.zero), ("Caption", Vector2.zero) };
            if (path == ResetPath)
            {
                parts[2] = ("Caption", new Vector2(36f, 0f));
                parts.Add(("Warning", new Vector2(-262f, 1f)));
            }
            foreach (var (name, rest) in parts)
            {
                var part = Rect(path + "/" + name);
                Assert.That(part.localScale.x, Is.EqualTo(scale).Within(0.0001f), what + " " + name + " の大きさ");
                Assert.That(part.localScale.y, Is.EqualTo(scale).Within(0.0001f), what + " " + name + " の縦の大きさ");
                // ボタンの中心から広がるので、中心から離れた部品ほど外へ動く
                Assert.That(part.anchoredPosition.x, Is.EqualTo(rest.x * scale).Within(0.01f), what + " " + name + " の横");
                Assert.That(part.anchoredPosition.y, Is.EqualTo(rest.y * scale + lift).Within(0.01f), what + " " + name + " の高さ");
            }
            var below = Rect(path + "/Shadow");
            Assert.That(below.localScale.x, Is.EqualTo(scale).Within(0.0001f), what + " 影の大きさ");
            Assert.That((lift - below.anchoredPosition.y) / scale, Is.EqualTo(shadow).Within(0.01f), what + " 影の幅");
            AssertColor(Picture(path + "/Face").color, face, what + " の面");
            AssertColor(Part(path + "/Caption").GetComponent<TMP_Text>().color, Shaded(Hex(capsule.Caption), shade), what + " の文字");
            if (path == ResetPath)
                AssertColor(Picture(path + "/Warning").color, Shaded(Color.white, shade), what + " の ⚠");
            // 枠の色と太さは、どの状態でもふだんのまま
            AssertColor(Picture(path + "/Border").color, Hex(capsule.Border), what + " の枠");
            AssertVector(Rect(path + "/Face").sizeDelta, -capsule.Shrink, -capsule.Shrink, what + " の枠の太さ");
            // 当たり判定を持つボタン自身は動かさない
            Assert.That(Part(path).localScale, Is.EqualTo(Vector3.one), what + " ボタン自身");
        }

        void AssertLifted(Capsule capsule, string what) =>
            AssertPose(capsule, 12f, 1.05f * 0.985f, 1.05f * 1.015f, capsule.SelectedShadow, Hex(capsule.SelectedFace), 1f, what);

        void AssertAtRest(Capsule capsule, string what) =>
            AssertPose(capsule, 0f, 1f, 1f, capsule.Shadow, Hex(capsule.Face), 1f, what);

        // PlayMode の試験は DOTween を参照しないので、名前で呼ぶ
        static bool HasTween(Component owner)
        {
            var type = Type.GetType("DG.Tweening.DOTween, DOTween");
            Assert.That(type, Is.Not.Null);
            var method = type.GetMethod("IsTweening", new[] { typeof(object), typeof(bool) });
            Assert.That(method, Is.Not.Null);
            return (bool)method.Invoke(null, new object[] { owner, false });
        }

        // W86・W88（#218）：押している間、面を選択中の面の 85%、文字・⚠ をその色の 85% の明るさにする。外れても押している間は保ち、離す・画面を閉じると元に戻る
        [UnityTest, Description("W86-06"), Category("W86")]
        public IEnumerator W86_PressedSettingsButtonsAreEightyFivePercentAndTheColorComesBack()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            PointerEventData Pointer() => new PointerEventData(null) { button = PointerEventData.InputButton.Left };

            foreach (var capsule in Capsules)
            {
                if (capsule.Path == CancelPath) Click("Reset");
                var go = Part(capsule.Path).gameObject;
                AssertAtRest(capsule, "ふだん");

                // ホバーも選択も無いまま押しても、押した色は同じ（選択中の面の 85%）。離すとふだんに戻る
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
                AssertColor(Picture(capsule.Path + "/Face").color, Shaded(Hex(capsule.SelectedFace), 0.85f), capsule.Path + " 何も無いまま押した面");
                AssertPose(capsule, -12f, 1f, 1f, 4f, Shaded(Hex(capsule.SelectedFace), 0.85f), 0.85f, "何も無いまま押した直後");
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertAtRest(capsule, "何も無いまま離した後");

                // 面は選択中の面の 85%（ふだんの面からではない）で、押すその場で替わる。白にならない
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
                yield return new WaitForSecondsRealtime(0.3f);
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
                var pressedFace = Picture(capsule.Path + "/Face").color;
                AssertColor(pressedFace, Shaded(Hex(capsule.SelectedFace), 0.85f), capsule.Path + " 押した面");
                Assert.That(Mathf.Min(pressedFace.r, Mathf.Min(pressedFace.g, pressedFace.b)), Is.LessThan(0.96f), capsule.Path + " 押した面は白にならない");
                AssertPose(capsule, -12f, 1f, 1f, 4f, Shaded(Hex(capsule.SelectedFace), 0.85f), 0.85f, "押した直後");

                // 押したまま外れても、離すまでは押した色と高さを保つ。押したまま戻っても同じ。外で離すと元に戻る
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerExitHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertPose(capsule, -12f, 1f, 1f, 4f, Shaded(Hex(capsule.SelectedFace), 0.85f), 0.85f, "押したまま外れた後");
                var held = Pointer();
                held.pointerPress = go;
                ExecuteEvents.Execute(go, held, ExecuteEvents.pointerEnterHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertPose(capsule, -12f, 1f, 1f, 4f, Shaded(Hex(capsule.SelectedFace), 0.85f), 0.85f, "押したまま戻ったとき");
                ExecuteEvents.Execute(go, held, ExecuteEvents.pointerExitHandler);
                ExecuteEvents.Execute(go, held, ExecuteEvents.pointerUpHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertAtRest(capsule, "外れて離した後");

                // 押して離すと、載せたままなら選択中の色、外せばふだんの色
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertLifted(capsule, "離した後");
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerExitHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertAtRest(capsule, "離して外した後");

                // ここまでの押す操作で Button が選んだ状態（ポインターで選ばれた）を、いったん外す
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                yield return null;
                // キーボードなどで選ぶ → 押す → 離す。選んだままなので選択中に戻り（Button が押すたびにポインターつきで選び直しても、選び方は変わらない）、選択を外すとふだんに戻る
                ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.selectHandler);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertLifted(capsule, "選んだとき");
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
                AssertPose(capsule, -12f, 1f, 1f, 4f, Shaded(Hex(capsule.SelectedFace), 0.85f), 0.85f, "選んでから押した直後");
                ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerUpHandler);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertLifted(capsule, "選んだまま離した後");
                ExecuteEvents.Execute(go, new BaseEventData(EventSystem.current), ExecuteEvents.deselectHandler);
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                yield return new WaitForSecondsRealtime(0.25f);
                AssertAtRest(capsule, "選択を外したとき");
            }
            Click("Cancel");

            // 押している間に画面を閉じて開き直すと、ふだんの色から始まる
            var close = Part(ClosePath).gameObject;
            ExecuteEvents.Execute(close, Pointer(), ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(close, Pointer(), ExecuteEvents.pointerDownHandler);
            AssertColor(Picture(ClosePath + "/Face").color, Shaded(Hex(Close.SelectedFace), 0.85f), "押している間の閉じる");
            Click("Close");
            handler.Open();
            AssertAtRest(Close, "押したまま閉じて開き直した後");
        }

        [UnityTest, Description("W85-08"), Category("W85")]
        public IEnumerator W85_SettingsButtonsBreatheWhileTimeIsStopped()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            // 営業を止めて開いたとき。時間倍率は TearDown が戻す
            Time.timeScale = 0f;
            handler.Open();
            ExecuteEvents.Execute(Part(ClosePath).gameObject, new BaseEventData(null), ExecuteEvents.selectHandler);
            yield return new WaitForSecondsRealtime(0.3f);
            float min = float.MaxValue, max = float.MinValue, end = Time.realtimeSinceStartup + 1.4f;
            while (Time.realtimeSinceStartup < end)
            {
                AssertLifted(Close, "呼吸");
                float scale = Rect(ClosePath + "/Face").localScale.x;
                min = Mathf.Min(min, scale);
                max = Mathf.Max(max, scale);
                yield return null;
            }
            Assert.That(max - min, Is.GreaterThan(0.02f), "呼吸の幅");
        }

        [UnityTest, Description("W85-09"), Category("W85")]
        public IEnumerator W85_DisabledSettingsButtonDoesNotMove()
        {
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            var go = Part(ClosePath).gameObject;
            go.GetComponent<Button>().interactable = false;
            yield return null;
            PointerEventData Pointer() => new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(go, new BaseEventData(null), ExecuteEvents.selectHandler);
            ExecuteEvents.Execute(go, Pointer(), ExecuteEvents.pointerDownHandler);
            AssertAtRest(Close, "無効（イベントの直後）");
            yield return new WaitForSecondsRealtime(0.3f);
            AssertAtRest(Close, "無効");
            Assert.That(go.GetComponent<CanvasGroup>().alpha, Is.EqualTo(0.6f).Within(1e-4f), "無効は薄くする");
            Assert.That(HasTween(go.GetComponent<PopFeedback>()), Is.False);
        }

        // view の中の座標（Canvas の単位）での矩形
        Rect Area(string path)
        {
            var corners = new Vector3[4];
            Rect(path).GetWorldCorners(corners);
            var a = view.transform.InverseTransformPoint(corners[0]);
            var b = view.transform.InverseTransformPoint(corners[2]);
            return UnityEngine.Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        // いちばん大きい姿（1.05×1.015 倍、上へ 12）が占める矩形。影の分も含む
        Rect Largest(Capsule capsule)
        {
            const float scale = 1.05f * 1.015f;
            var rest = Area(capsule.Path);
            float halfWidth = rest.width * 0.5f * scale, halfHeight = rest.height * 0.5f * scale;
            return UnityEngine.Rect.MinMaxRect(rest.center.x - halfWidth, rest.center.y + 12f - halfHeight - capsule.SelectedShadow * scale,
                rest.center.x + halfWidth, rest.center.y + 12f + halfHeight);
        }

        static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin && inner.xMax <= outer.xMax && inner.yMin >= outer.yMin && inner.yMax <= outer.yMax;

        // 見えている字のいちばん下（view の中の座標）。textBounds は行の余白を含むので使わない
        float GlyphBottom(TMP_Text label)
        {
            label.ForceMeshUpdate();
            float bottom = float.MaxValue;
            for (int i = 0; i < label.textInfo.characterCount; i++)
            {
                var info = label.textInfo.characterInfo[i];
                if (!info.isVisible) continue;
                var metrics = info.textElement.glyph.metrics;
                float y = info.baseLine + (metrics.horizontalBearingY - metrics.height) * info.scale;
                bottom = Mathf.Min(bottom, view.transform.InverseTransformPoint(label.transform.TransformPoint(new Vector3(0f, y, 0f))).y);
            }
            Assert.That(bottom, Is.LessThan(float.MaxValue), label.text);
            return bottom;
        }

        IEnumerator AssertCaptionFitsWhileSelected(Capsule capsule)
        {
            var go = Part(capsule.Path).gameObject;
            ExecuteEvents.Execute(go, new BaseEventData(null), ExecuteEvents.selectHandler);
            yield return new WaitForSecondsRealtime(0.3f);
            AssertLifted(capsule, "選択中");
            var caption = Part(capsule.Path + "/Caption").GetComponent<TMP_Text>();
            caption.ForceMeshUpdate();
            Assert.That(caption.textInfo.lineCount, Is.EqualTo(1), capsule.Path);
            var face = Rect(capsule.Path + "/Face");
            float left = face.InverseTransformPoint(caption.transform.TransformPoint(caption.textBounds.min)).x;
            float right = face.InverseTransformPoint(caption.transform.TransformPoint(caption.textBounds.max)).x;
            Assert.That(left, Is.GreaterThanOrEqualTo(face.rect.xMin), capsule.Path + " の文字の左");
            Assert.That(right, Is.LessThanOrEqualTo(face.rect.xMax), capsule.Path + " の文字の右");
            ExecuteEvents.Execute(go, new BaseEventData(null), ExecuteEvents.deselectHandler);
        }

        [UnityTest, Description("W85-10"), Category("W85")]
        public IEnumerator W85_SettingsButtonsStayClearOfNeighborsAtTheLargestPose()
        {
            // 実際の文言（text.json）
            texts.Fixed[CommonUiTextKeys.ResetHighScore] = "最高得点をリセット";
            texts.Fixed[CommonUiTextKeys.Close] = "閉じる";
            texts.Fixed[CommonUiTextKeys.Cancel] = "キャンセル";
            texts.Fixed[CommonUiTextKeys.Confirm] = "決定";
            texts.Fixed[CommonUiTextKeys.ResetFailed] = "最高得点をリセットできませんでした";
            texts.Fixed[CommonUiTextKeys.SaveFailed] = "設定を保存できませんでした";
            using var handler = new Handler();
            using var scope = Connect(handler);
            scope.Resolve<SettingsPresenter>().Initialize();
            handler.Open();
            yield return null;
            Canvas.ForceUpdateCanvases();
            var panel = Area("Overlay/Panel/Face");
            Assert.That(Largest(Reset).Overlaps(Largest(Close)), Is.False, "最高得点をリセットと閉じる");
            Assert.That(Contains(panel, Largest(Reset)), Is.True, "最高得点をリセットとパネルの枠");
            Assert.That(Contains(panel, Largest(Close)), Is.True, "閉じるとパネルの枠");
            yield return AssertCaptionFitsWhileSelected(Reset);
            yield return AssertCaptionFitsWhileSelected(Close);

            Click("Reset");
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(Largest(Cancel).Overlaps(Largest(Confirm)), Is.False, "キャンセルと決定");
            Assert.That(Contains(panel, Largest(Cancel)), Is.True, "キャンセルとパネルの枠");
            Assert.That(Contains(panel, Largest(Confirm)), Is.True, "決定とパネルの枠");
            yield return AssertCaptionFitsWhileSelected(Cancel);
            yield return AssertCaptionFitsWhileSelected(Confirm);

            // 失敗の文が出ているときも、文の字に重ならない
            void AssertBelowTheError(string expected)
            {
                Canvas.ForceUpdateCanvases();
                var error = Find<TMP_Text>("Error");
                Assert.That(error.text, Is.EqualTo(expected));
                float bottom = GlyphBottom(error);
                Assert.That(Largest(Reset).yMax, Is.LessThan(bottom), expected + "と最高得点をリセット");
                Assert.That(Largest(Close).yMax, Is.LessThan(bottom), expected + "と閉じる");
            }
            Click("Confirm");
            yield return null;
            AssertBelowTheError("最高得点をリセットできませんでした");
            handler.FailSave = true;
            Click("Close");
            yield return null;
            AssertBelowTheError("設定を保存できませんでした");
        }

        [UnityTest, Description("W85-11"), Category("W85")]
        public IEnumerator W85_ReopeningTheSettingsStartsFromRestWithoutTweens()
        {
            // リスナー不在のログで、ログの検査を妨げない
            var listener = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Any(item => item.isActiveAndEnabled)
                ? null : new GameObject("Settings Test Listener", typeof(AudioListener));
            try
            {
                using var handler = new Handler();
                using var scope = Connect(handler);
                scope.Resolve<SettingsPresenter>().Initialize();
                handler.Open();
                var feedbacks = Capsules.Select(capsule => Part(capsule.Path).GetComponent<PopFeedback>()).ToArray();
                void AssertAllAtRest(string what)
                {
                    foreach (var capsule in Capsules) AssertAtRest(capsule, what);
                    foreach (var feedback in feedbacks) Assert.That(HasTween(feedback), Is.False, feedback.name + " " + what);
                }
                void Select(Capsule capsule) =>
                    ExecuteEvents.Execute(Part(capsule.Path).gameObject, new BaseEventData(null), ExecuteEvents.selectHandler);

                Select(Close);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertLifted(Close, "閉じる前");
                Assert.That(HasTween(feedbacks[1]), Is.True, "呼吸している");
                Click("Close");
                AssertAllAtRest("閉じた直後");
                handler.Open();
                AssertAllAtRest("開き直した直後");

                Select(Reset);
                yield return new WaitForSecondsRealtime(0.3f);
                AssertLifted(Reset, "確認へ進む前");
                Click("Reset");
                AssertAllAtRest("確認へ進んだ直後");
                Click("Cancel");
                yield return null;
                AssertAllAtRest("確認から戻った後");

                Select(Close);
                yield return null;
                Assert.That(HasTween(feedbacks[1]), Is.True, "破棄する前");
                Object.Destroy(view.gameObject);
                yield return null;
                yield return null;
                foreach (var feedback in feedbacks) Assert.That(HasTween(feedback), Is.False, "破棄した後");
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (listener != null) Object.Destroy(listener);
            }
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
                builder.RegisterInstance<IAudioPlayer>(new RecordingSePlayer());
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

                // W76：右上の × も、閉じるボタンと同じに閉じる（タイトル役・停止役のどちらでも）
                // 押す前に BGM を選んでおく。× は選ぶ順番に入らないので、押すと選択は空になり、× には残らない
                start.Open(screen);
                yield return null;
                EventSystem.current.SetSelectedGameObject(Find<Slider>("Bgm").gameObject);
                yield return ClickClose(mouse, module, "CloseX");
                Assert.That((start.Closed, pause.Closed, storage.Saves), Is.EqualTo((2, 1, 3)));
                pause.Open(screen);
                yield return null;
                EventSystem.current.SetSelectedGameObject(Find<Slider>("Bgm").gameObject);
                yield return ClickClose(mouse, module, "CloseX");
                Assert.That((start.Closed, pause.Closed, storage.Saves), Is.EqualTo((2, 2, 4)));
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

        IEnumerator ClickClose(Mouse mouse, InputSystemUIInputModule module, string name = "Close")
        {
            var close = Find<Button>(name);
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
            // × は選ぶ順番に入れない。押した次のフレームで、選択が × に移らず空になっている
            if (name == "CloseX")
                Assert.That(IsNothing(EventSystem.current.currentSelectedGameObject), Is.True, "× を押しても × を選択中にしない");
            InputState.Change(mouse, state.WithButton(MouseButton.Left, false), InputUpdateType.Dynamic);
            yield return null;
            Assert.That(close.gameObject.activeInHierarchy, Is.False);
            if (name == "CloseX")
                Assert.That(IsNothing(EventSystem.current.currentSelectedGameObject), Is.True, "閉じた後も × は選択中でない");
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
