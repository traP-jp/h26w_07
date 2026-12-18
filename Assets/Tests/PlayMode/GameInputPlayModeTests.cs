using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hackathon26Win07.Contracts.Common;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.TypeI;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Tests.PlayMode
{
    public sealed class GameInputPlayModeTests : InputTestFixture
    {
        // [UnityTest] では、Press で入れた入力は次のフレームの更新で処理される。
        InputActionAsset source;

        public override void Setup()
        {
            // base.Setup は、今の入力に結び付いた共通の入力設定の古い状態を残したまま、入力を入れ替える。
            // テストの後で機器が足され、どれかの Action（UI の入力モジュールや KnobReportHistory の複製も含む）が解決されると、
            // 残った状態も一緒に元の機器へ結び付き、後の InputTestFixture（W25-03 など）で例外になる。
            // 入れ替える側のここで、先に捨てておく。捨てた状態は、base.Setup が共通の入力設定を有効にするときに作り直される。
            // InputTestFixture を一度使うと元の入力の actions は null のままなので、働くのはその実行で最初の InputTestFixture のときだけ。
            // これより先に走る InputTestFixture のテストを足すなら、そちらにも同じ片付けが要る。
            if (InputSystem.actions != null)
                foreach (var map in InputSystem.actions.actionMaps) map.Dispose();
            base.Setup();
            source = TestInputActions.Load();
        }

        public override void TearDown()
        {
            Time.timeScale = 1;
            Object.Destroy(source);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator W09_03_作り直したScopeだけが一時停止を要求する()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();

            using var oldStatus = new StubGameStatus(GameStatus.Running);
            using var newStatus = new StubGameStatus(GameStatus.Running);
            var oldControl = new RecordingGameControl();
            var newControl = new RecordingGameControl();

            // LifetimeScope.Dispose は Container を破棄してから GameObject を Destroy する。
            using (LifetimeScope.Create(builder => Configure(builder, oldStatus, oldControl), "OldGame"))
            {
                yield return null;
                yield return null;
            }
            yield return null;

            using var newScope = LifetimeScope.Create(builder => Configure(builder, newStatus, newControl), "NewGame");
            yield return null;
            yield return null;

            Press(keyboard.escapeKey);
            yield return null;
            Release(keyboard.escapeKey);
            yield return null;

            Assert.That(newControl.Requests, Is.EqualTo(new[] { ControlRequest.Pause }));
            Assert.That(oldControl.Requests, Is.Empty);
        }

        [UnityTest]
        public IEnumerator W09_05_停止中に押したまま再開しても押下は増えず_再押下で1回()
        {
            // KnobReportHistory.Current は InputTestFixture が入力を作り直す前に作られ、このテストの機器の通知を受け取らない。
            // 実際のフレーム送りでも、付け直し後の押したままの追跡が働くことを確かめるため、
            // テスト用の入力設定から履歴を作って View に渡す。Scope をまたいだ履歴の共有は EditMode のテストの担当。
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob", true));
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var handler = new RecordingInputHandler();
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();

            // 実機のキーボードは接続後に全体の状態を報告する。Press が送る差分では、押下のボタンの確かめが終わらない。
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Time.timeScale = 0;
            yield return null;

            // View は停止を知らず、停止中も方向と押下を流し続ける。停止中の押下を捨てるのは Session（W10 で確かめる）。
            // 同じフレームで続けて押すと、後の入力が処理前の状態から作られて前の押下を消すので、1つずつ進める。
            Press(keyboard.dKey);
            yield return null;
            Press(keyboard.leftShiftKey);
            yield return null;
            Assert.That(handler.PotMoves, Has.Count.EqualTo(1));
            Assert.That(handler.PotMoves[0].X, Is.EqualTo(1));
            Assert.That(handler.Interacts, Is.EqualTo(1));

            // 左Shift を押したまま受付を止めて戻す（Disable→Enable）。Button の Action は有効化のときに押されているだけでは
            // performed しないので、押下は増えない。ここは押したままの印（IsHeld）の確認ではなく、再開しても押下が増えないことの確認。
            Time.timeScale = 1;
            view.Disable();
            yield return null;
            view.Enable();
            yield return null;
            yield return null;
            Assert.That(handler.Interacts, Is.EqualTo(1));

            Release(keyboard.leftShiftKey);
            yield return null;
            Press(keyboard.leftShiftKey);
            yield return null;
            Assert.That(handler.Interacts, Is.EqualTo(2));

            // 左Shift を押したまま機器を付け直す。付け直した後の最初の報告で押されている左Shift は押したままの扱いで、
            // 押下にしない。押したままの追跡（IsHeld）が働かないと、ここで押下が増える。
            InputSystem.RemoveDevice(keyboard);
            yield return null;
            InputSystem.AddDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
            yield return null;
            yield return null;
            Assert.That(handler.Interacts, Is.EqualTo(2));

            // 押したままの印が付いた状態で受付を止めて戻しても、押下は増えない。
            view.Disable();
            yield return null;
            view.Enable();
            yield return null;
            yield return null;
            Assert.That(handler.Interacts, Is.EqualTo(2));

            Release(keyboard.leftShiftKey);
            yield return null;
            Press(keyboard.leftShiftKey);
            yield return null;
            Assert.That(handler.Interacts, Is.EqualTo(3));
        }

        // W25-03 の失敗の回帰テスト。ここでは、この Fixture の入力を「テストの外の元の入力」に見立てる。
        // 記録が共通の入力設定の Action を読むと、その場で今の機器に結び付き、次の InputTestFixture まで残る。
        [Test]
        public void 入力の記録は共通の入力設定を解決せず_次のInputTestFixtureに古い機器を残さない()
        {
            var shared = InputSystem.actions;
            Assert.That(shared, Is.Not.Null);
            using var history = new KnobReportHistory(shared.FindAction("Fire/Knob", true));
            // マウスを2台目にする。次の Fixture の機器は1台なので、古いマウスを読むと状態のメモリが無く例外になる。
            InputSystem.AddDevice<Keyboard>();
            var oldMouse = InputSystem.AddDevice<Mouse>();

            var first = new InputTestFixture();
            first.Setup();
            first.TearDown();
            // 元の入力に戻った後に報告が届く。
            InputSystem.QueueStateEvent(oldMouse, new MouseState());
            InputSystem.Update();

            var next = new InputTestFixture();
            next.Setup();
            try
            {
                var mouse = InputSystem.AddDevice<Mouse>();
                InputSystem.Update();
                Assert.That(shared.FindAction("UI/Point", true).controls.Single(), Is.SameAs(mouse.position),
                    "共通の入力設定が、前の入力の古いマウスに結び付いたまま残っている");
            }
            finally
            {
                next.TearDown();
            }
        }

        // W25-03 の失敗の回帰テスト（Setup の片付け）。上と同じく、この Fixture の入力を「テストの外の元の入力」に見立てる。
        // 片付けが無いと、共通の入力設定の古い状態が残り、関係の無い Action の解決に巻き込まれて今の機器に結び付く。
        [Test]
        public void Setupは共通の入力設定の古い状態を捨て_次のInputTestFixtureに古い機器を残さない()
        {
            var shared = InputSystem.actions;
            Assert.That(shared, Is.Not.Null);

            // 素の InputTestFixture ではなく、片付けのある Setup を通す。
            var first = new GameInputPlayModeTests();
            first.Setup();
            first.TearDown();

            // 元の入力に戻った後に機器が足され、関係の無い Action が解決される。マウスを2台目にする理由は上のテストと同じ。
            InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            using var unrelated = new InputAction(binding: "<Mouse>/leftButton");
            unrelated.Enable();

            var next = new InputTestFixture();
            next.Setup();
            try
            {
                var mouse = InputSystem.AddDevice<Mouse>();
                InputSystem.Update();
                Assert.That(shared.FindAction("UI/Point", true).controls.Single(), Is.SameAs(mouse.position),
                    "共通の入力設定が、前の入力の古いマウスに結び付いたまま残っている");
            }
            finally
            {
                next.TearDown();
            }
        }

        void Configure(IContainerBuilder builder, StubGameStatus status, RecordingGameControl control)
        {
            builder.RegisterInstance<IInputSessionWriter>(new NullInputSessionWriter());
            builder.RegisterInstance<ISettingsReader>(new FixedSettings());
            builder.RegisterInstance<IGameStatusReader>(status);
            builder.RegisterInstance<ISettingsScreen>(status);
            builder.RegisterInstance<IGameControl>(control);
            builder.RegisterTypeI(source);
        }

        static class TestInputActions
        {
            public static InputActionAsset Load()
            {
#if UNITY_EDITOR
                var original = UnityEditor.AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
                return Object.Instantiate(original);
#else
                throw new NotSupportedException("Editor の PlayMode でだけ実行する。");
#endif
            }
        }

        sealed class StubGameStatus : IGameStatusReader, ISettingsScreen, IDisposable
        {
            readonly ReactiveProperty<GameStatus> status;

            public StubGameStatus(GameStatus initial) => status = new ReactiveProperty<GameStatus>(initial);

            public ReadOnlyReactiveProperty<GameStatus> Status => status;

            readonly ReactiveProperty<bool> open = new ReactiveProperty<bool>(false);
            public ReadOnlyReactiveProperty<bool> IsOpen => open;
            public void Open() => open.Value = true;

            public void Dispose()
            {
                open.Dispose();
                status.Dispose();
            }
        }

        sealed class RecordingGameControl : IGameControl
        {
            public List<ControlRequest> Requests { get; } = new List<ControlRequest>();
            public int Exits { get; private set; }

            public void Request(ControlRequest request) => Requests.Add(request);
            public void Exit() => Exits++;
        }

        sealed class NullInputSessionWriter : IInputSessionWriter
        {
            public void SetPotMove(Vector2F move) { }
            public void PressInteract() { }
            public void SetFireMove(Vector2F move) { }
            public void SetPowerTarget(float? target) { }
            public void AddPowerDelta(float delta) { }
        }

        sealed class FixedSettings : ISettingsReader
        {
            static readonly ReadOnlyReactiveProperty<float> One = new ReactiveProperty<float>(1f);

            public ReadOnlyReactiveProperty<float> WheelSensitivity => One;
            public ReadOnlyReactiveProperty<float> BgmVolume => One;
            public ReadOnlyReactiveProperty<float> SeVolume => One;
        }

        sealed class RecordingInputHandler : IGameInputHandler
        {
            public List<Vector2F> PotMoves { get; } = new List<Vector2F>();
            public int Interacts { get; private set; }

            public void OnPotMove(Vector2F direction) => PotMoves.Add(direction);
            public void OnFireMove(Vector2F direction) { }
            public void OnInteract() => Interacts++;
            public void OnKnobPosition(float? normalizedPosition) { }
            public void OnWheel(float normalizedDelta) { }
            public void OnTogglePause() { }
        }
    }
}
