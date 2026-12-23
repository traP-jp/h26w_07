using System.Collections.Generic;
using System.Runtime.InteropServices;
using Hackathon26Win07.Contracts.Game;
using Hackathon26Win07.Game.Core;
using Hackathon26Win07.Game.Session;
using Hackathon26Win07.Game.TypeI;
using NUnit.Framework;
using R3;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using VContainer;

namespace Hackathon26Win07.Tests.EditMode
{
    public sealed class GameInputViewTests : InputTestFixture
    {
        [Test]
        public void W09_05_再接続の分割報告中に受付を再開しても押しっぱなしを通知しない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            presenter.Start();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1));
            InputSystem.RemoveDevice(keyboard);
            InputSystem.Update();
            InputSystem.AddDevice(keyboard);
            QueueKeyByteDelta(keyboard, Key.RightArrow);
            InputSystem.Update();
            Assert.That(keyboard.leftShiftKey.CheckStateIsAtDefault(), Is.True);
            view.Disable();
            view.Enable();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1), "Reconnected held Shift must not trigger a second interaction");
            Release(keyboard.leftShiftKey);
            Press(keyboard.leftShiftKey);
            Assert.That(handler.Interacts, Is.EqualTo(2));
        }

        [Test]
        public void W09_05_分割報告の途中でScopeを作り直しても最初の押下を区別する()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var original = TestInputActions.Create();
            using var source = new GameInputView(original, null);
            using var history = new KnobReportHistory(original.FindAction("Fire/Knob", true));
            using (var first = new GameInputView(Object.Instantiate(original), history))
            using (var presenter = new GameInputPresenter(first, handler))
            {
                presenter.Start();
                Press(keyboard.leftShiftKey);
                Assert.That(handler.Interacts, Is.EqualTo(1));
                InputSystem.RemoveDevice(keyboard);
                InputSystem.Update();
            }
            InputSystem.AddDevice(keyboard);
            QueueKeyByteDelta(keyboard, Key.RightArrow);
            InputSystem.Update();
            using var next = new GameInputView(Object.Instantiate(original), history);
            using var again = new GameInputPresenter(next, handler);
            again.Start();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1));
            next.Disable();
            Release(keyboard.leftShiftKey);
            next.Enable();
            Press(keyboard.leftShiftKey);
            Assert.That(handler.Interacts, Is.EqualTo(2));
        }

        [Test]
        public void 入力の記録を破棄すると_自分の複製だけを破棄し_渡した入力設定は残る()
        {
            var original = TestInputActions.Create();
            try
            {
                var before = CountActionAssets();
                var history = new KnobReportHistory(original.FindAction("Fire/Knob", true));
                Assert.That(CountActionAssets(), Is.EqualTo(before + 1));

                history.Dispose();
                Assert.That(CountActionAssets(), Is.EqualTo(before));
                Assert.That(original != null, Is.True, "渡した入力設定は破棄しない");
                Assert.DoesNotThrow(history.Dispose);
            }
            finally
            {
                Object.DestroyImmediate(original);
            }
        }

        static void QueueRemoval(InputDevice device)
        {
            var removal = DeviceRemoveEvent.Create(device.deviceId);
            InputSystem.QueueEvent(ref removal);
        }

        [TestCase(0, -2)]
        [TestCase(2, 0)]
        [TestCase(2, -2)]
        [TestCase(1, 2)]
        public void H01_同じ更新でも切断後のホイールだけを火力に加える(int before, int after)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var game = new GameInputHandlerTests.RecordingGame();
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, game.Handler);
            var mouse = InputSystem.AddDevice<Mouse>();
            var pico = AddPico();
            presenter.Start();
            Report(pico, 3276);
            Assert.That(game.Targets[0], Is.EqualTo(0.8f).Within(Tolerance));

            if (before != 0) QueueScroll(mouse, before);
            QueueRemoval(pico);
            if (after != 0) QueueScroll(mouse, after);
            InputSystem.Update();
            Assert.That(game.Targets, Has.Count.EqualTo(2));
            Assert.That(game.Targets[1], Is.Null);
            Assert.That(game.Deltas, Has.Count.EqualTo(after == 0 ? 0 : 1));
            Assert.That(Sum(game.Deltas), Is.EqualTo(after * 0.05f).Within(Tolerance));
            QueueScroll(mouse, -1);
            InputSystem.Update();
            Assert.That(Sum(game.Deltas), Is.EqualTo((after - 1) * 0.05f).Within(Tolerance));
        }

#if UNITY_EDITOR_WIN
        [TestCase(true)]
        [TestCase(false)]
        public void H01_初押下と切断が同じ更新でも切断前の矢印だけ保留する(bool pressFirst)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = AddSystemKeyboard();
            var pico = AddPico();
            presenter.Start();
            Report(pico, 3276);
            if (!pressFirst) QueueRemoval(pico);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow, Key.W));
            if (pressFirst) QueueRemoval(pico);
            InputSystem.Update();
            InputSystem.Update();
            Assert.That(pico.added, Is.False);
            Assert.That(keyboard.rightArrowKey.isPressed, Is.True);
            AssertDirections(handler.PotMoves, new Vector2F(0, 1));
            var right = new Vector2F(1, 0);
            if (pressFirst) AssertDirections(handler.FireMoves);
            else AssertDirections(handler.FireMoves, right);
            Release(keyboard.rightArrowKey);
            Press(keyboard.rightArrowKey);
            AssertDirections(handler.FireMoves, pressFirst ? new[] { right } : new[] { right, default, right });
        }
#endif

        [TestCase(false)]
        [TestCase(true)]
        public void H01_軸のリセット後は再報告まで既定の中央を採用しない(bool reenter)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var pico = AddPico();
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            Report(pico, 3276);
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.8f).Within(Tolerance));
            if (reenter) view.Disable();
            InputSystem.ResetDevice(pico, alsoResetDontResetControls: true);
            using var next = reenter ? new GameInputView(Object.Instantiate(source), history) : null;
            using var again = reenter ? new GameInputPresenter(next, handler) : null;
            again?.Start();
            InputSystem.Update();
            if (reenter) Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            else
            {
                Assert.That(handler.KnobPositions, Has.Count.EqualTo(2));
                Assert.That(handler.KnobPositions[1], Is.Null);
            }
            Report(pico, 0);
            Assert.That(handler.KnobPositions[handler.KnobPositions.Count - 1], Is.Zero);
        }

        [Test]
        public void H01_別のマウスの切断前の累積値を引かない()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var game = new GameInputHandlerTests.RecordingGame();
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, game.Handler);
            var first = InputSystem.AddDevice<Mouse>();
            var second = InputSystem.AddDevice<Mouse>();
            var pico = AddPico();
            presenter.Start();
            Report(pico, 3276);
            QueueScroll(first, 2);
            QueueRemoval(pico);
            QueueScroll(second, -1);
            InputSystem.Update();
            Assert.That(game.Deltas, Is.EqualTo(new[] { -0.05f }));
        }

        [Test]
        public void H01_切断直後に別の軸が有効になれば未消費の差分は捨てる()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var game = new GameInputHandlerTests.RecordingGame();
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, game.Handler);
            var mouse = InputSystem.AddDevice<Mouse>();
            var first = AddPico();
            var second = AddPico();
            presenter.Start();
            Report(first, 3276);
            QueueRemoval(first);
            QueueScroll(mouse, -2);
            Report(second, 1229);
            Assert.That(game.Targets[1], Is.EqualTo(1229f / 4095f).Within(Tolerance));
            Assert.That(game.Deltas, Is.Empty);
            InputSystem.RemoveDevice(second);
            InputSystem.Update();
            Assert.That(game.Targets[2], Is.Null);
            Assert.That(game.Deltas, Is.Empty);
        }

        [TestCase(false, 3, true)]
        [TestCase(true, 3, true)]
        [TestCase(false, 1, true)]
        [TestCase(true, 1, true)]
        [TestCase(false, 1, false)]
        public void H01_リセット前の古い軸報告を現在値にも入場履歴にも使わない(bool reenter, int firstTime, bool track)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = track ? new KnobReportHistory(source.FindAction("Fire/Knob")) : null;
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            var mouse = InputSystem.AddDevice<Mouse>();
            var pico = AddPico();
            presenter.Start();
            currentTime = firstTime;
            Report(pico, 3276);
            currentTime = 3;
            InputSystem.ResetDevice(pico, alsoResetDontResetControls: true);
            InputSystem.Update();
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(handler.KnobPositions[1], Is.Null);
            if (reenter) view.Disable();
            if (!reenter) QueueScroll(mouse, 1);
            InputSystem.QueueStateEvent(pico, new PicoReport { id = 4, x = 1229, y = 2048 }, time: 2);
            InputSystem.Update();
            if (reenter) view.Enable();
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(2));
            if (!reenter)
                Assert.That(Sum(handler.Wheels), Is.EqualTo(GameInputPresenter.PowerPerWheelNotch).Within(Tolerance));
            // 同時刻でもリセット後の報告なら受け付ける。
            Report(pico, 0);
            Assert.That(handler.KnobPositions[2], Is.Zero);
        }

        [TestCase(0, 0, 0)]
        [TestCase(3276, 0, -1)]
        [TestCase(0, 2, 0)]
        [TestCase(3276, 2, -1)]
        public void H01_初報と切断が同じ更新でもSessionには切断後の差分だけ残る(int x, int before, int after)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            var builder = new ContainerBuilder();
            builder.RegisterSession();
            using var scope = builder.Build();
            var reader = scope.Resolve<IInputSessionReader>();
            using var game = new GameInputHandlerTests.RecordingGame();
            var input = new GameInputUseCase(scope.Resolve<IInputSessionWriter>(), game);
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var positions = view.KnobChanged.Subscribe(handler.OnKnobPosition);
            using var presenter = new GameInputPresenter(view, new GameInputHandler(input, game, game, game));
            var mouse = InputSystem.AddDevice<Mouse>();
            var pico = AddPico();
            presenter.Start();
            QueueScroll(mouse, 2);
            InputSystem.Update();
            // 前の更新で未消費の差分と、この更新の初報前に保留した差分はどちらも捨てる。
            if (before != 0) QueueScroll(mouse, before);
            InputSystem.QueueStateEvent(pico, new PicoReport { id = 4, x = (ushort)x, y = 2048 });
            QueueRemoval(pico);
            if (after != 0) QueueScroll(mouse, after);
            InputSystem.Update();
            Assert.That(reader.TryTake(out var frame), Is.True);
            Assert.That(frame.Fire.PowerTarget, Is.Null);
            Assert.That(frame.Fire.PowerDelta, Is.EqualTo(after * 0.05f).Within(Tolerance));
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(2));
            Assert.That(handler.KnobPositions[0], Is.EqualTo(x / 4095f).Within(Tolerance));
            Assert.That(handler.KnobPositions[1], Is.Null);
            Assert.That(reader.TryTake(out var next), Is.True);
            Assert.That(next.Fire.PowerDelta, Is.Zero);
        }

#if UNITY_EDITOR_WIN
        [TestCase(false)]
        [TestCase(true)]
        public void H01_入場前に報告済みの別のPicoへ切り替えた後は未使用機器の切断で矢印を止めない(bool repeat)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var keys = AddSystemKeyboard();
            var first = AddPico();
            var second = AddPico();
            Report(first, 3276);
            Report(second, 1229);
            InputSystem.RemoveDevice(first);
            if (repeat) Report(second, 1229);
            InputSystem.AddDevice(first);
            Press(keys.rightArrowKey);
            InputSystem.RemoveDevice(first);

            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            InputSystem.Update();
            Assert.That(handler.KnobPositions[0], Is.EqualTo(1229f / 4095).Within(Tolerance));
            var right = new Vector2F(1, 0);
            AssertDirections(handler.FireMoves, right);
            InputSystem.RemoveDevice(second);
            InputSystem.Update();
            AssertDirections(handler.FireMoves, right, default);
        }

        [Test]
        public void H01_古い解放報告では切断時の矢印を再開しない()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, handler);
            var keys = AddSystemKeyboard();
            var pico = AddPico();
            presenter.Start();
            currentTime = 3;
            Report(pico, 3276);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.RightArrow), time: 3);
            InputSystem.Update();
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            InputSystem.QueueStateEvent(keys, new KeyboardState(), time: 2);
            InputSystem.Update();
            Assert.That(keys.rightArrowKey.isPressed, Is.True);
            var right = new Vector2F(1, 0);
            AssertDirections(handler.FireMoves, right, default);
            // 同時刻の解放と押し直しはどちらも有効。
            InputSystem.QueueStateEvent(keys, new KeyboardState(), time: 3);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.RightArrow), time: 3);
            InputSystem.Update();
            AssertDirections(handler.FireMoves, right, default, right);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void H01_初報と同じ更新や入場前に別のPicoを外しても矢印を保つ(bool removeFirst, bool beforeScope)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = beforeScope ? new KnobReportHistory(source.FindAction("Fire/Knob")) : null;
            var keys = AddSystemKeyboard();
            var first = AddPico();
            var second = AddPico();
            var active = removeFirst ? second : first;
            var unused = removeFirst ? first : second;
            if (beforeScope)
            {
                Report(active, 3276);
                Press(keys.rightArrowKey);
                InputSystem.RemoveDevice(unused);
            }
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            if (!beforeScope)
            {
                InputSystem.QueueStateEvent(active, new PicoReport { id = 4, x = 3276, y = 2048 });
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.RightArrow));
                QueueRemoval(unused);
            }
            InputSystem.Update();
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.8f).Within(Tolerance));
            var right = new Vector2F(1, 0);
            AssertDirections(handler.FireMoves, right);
            InputSystem.Update();
            AssertDirections(handler.FireMoves, right);
            InputSystem.RemoveDevice(active);
            InputSystem.Update();
            AssertDirections(handler.FireMoves, right, default);
        }
#endif

        static int CountActionAssets() => Resources.FindObjectsOfTypeAll<InputActionAsset>().Length;

        static void QueueScroll(Mouse mouse, float y) =>
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, y) });

        static float Sum(List<float> values)
        {
            var total = 0f;
            foreach (var value in values) total += value;
            return total;
        }

        const float Tolerance = 1e-6f;

        RecordingInputHandler handler;

        // Windows で実測した #81 の HID と同じ X / Y / ボタンの並び。
        static InputDevice AddPico(string product = "CircuitPython HID")
        {
            var descriptor = new HID.HIDDeviceDescriptorBuilder(HID.GenericDesktop.Joystick)
                .StartReport(HID.HIDReportType.Input, 4)
                .AddElement(HID.GenericDesktop.X, 16).WithLogicalMinMax(0, 4095)
                .AddElement(HID.GenericDesktop.Y, 16).WithLogicalMinMax(0, 4095)
                .AddElement(HID.UsagePage.Button, 1, 1).Finish();
            descriptor.vendorId = 0x239a;
            descriptor.productId = 0x80f4;
            descriptor.inputReportSize = 6;
            return InputSystem.AddDevice(new InputDeviceDescription
            {
                interfaceName = "HID", manufacturer = "Raspberry Pi", product = product,
                capabilities = descriptor.ToJson()
            });
        }

        [StructLayout(LayoutKind.Explicit, Size = 6)]
        struct PicoReport : IInputStateTypeInfo
        {
            [FieldOffset(0)] public byte id;
            [FieldOffset(1)] public ushort x;
            [FieldOffset(3)] public ushort y;
            public FourCC format => new FourCC('H', 'I', 'D');
        }

        static void Report(InputDevice pico, ushort x)
        {
            InputSystem.QueueStateEvent(pico, new PicoReport { id = 4, x = x, y = 2048 });
            InputSystem.Update();
        }

        // macOS では Pico が "Raspberry Pi Pico" の製品名になるので、Mac でだけ別の割り当てを足す（#248）。
        // どの OS でも走らせ、期待値だけを切り替える。Mac 以外の CI でも、ほかの OS に Mac の割り当てが漏れたら落ちる（事後審査 M17 B1）
        [Test]
        public void H01_Macの製品名のPicoはMacのEditorでだけ割り当てる()
        {
            const string WindowsPath = "<HID::Raspberry Pi CircuitPython HID>/stick/x";
            const string MacPath = "<HID::Raspberry Pi Pico>/stick/x";
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            var actions = Object.Instantiate(source);
            using var view = new GameInputView(actions, null);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            AddPico("Pico");
            InputSystem.Update();
#if UNITY_EDITOR_OSX
            const bool mac = true;
#else
            const bool mac = false;
#endif
            var knob = actions.FindAction("Fire/Knob");
            var paths = new List<string>();
            foreach (var binding in knob.bindings) paths.Add(binding.path);
            Assert.That(source.FindAction("Fire/Knob").bindings.Count, Is.Zero, "元の Asset には割り当てを書き込まない");
            Assert.That(paths, Does.Contain(WindowsPath), "CircuitPython の製品名は OS を問わず割り当てる");
            Assert.That(paths.Contains(MacPath), Is.EqualTo(mac), "Mac の製品名の割り当ては Mac の Editor でだけ");
            Assert.That(knob.controls, Has.Count.EqualTo(mac ? 1 : 0), "製品名が Pico の機器は Mac でだけつまみとして読む");
        }

        [TestCase("CircuitPython HID")]
#if UNITY_EDITOR_OSX
        [TestCase("Pico")]
#endif
        public void H01_Picoだけを複製に割り当てて中央を含む全域を読み直す(string product)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            var actions = Object.Instantiate(source);
            using var view = new GameInputView(actions, null);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            var other = InputSystem.AddDevice<Joystick>();
            Set(other.stick, Vector2.right);
            var pico = AddPico(product);
            InputSystem.Update();
            Assert.That(source.FindAction("Fire/Knob").bindings.Count, Is.Zero);
            Assert.That(actions.FindAction("Fire/Knob").controls, Has.Count.EqualTo(1));
            Assert.That(handler.KnobPositions, Is.Empty);
            foreach (ushort x in new ushort[] { 0, 1229, 1792, 2047, 2048, 2088, 2303, 2867, 4095 })
            {
                Report(pico, x);
                Assert.That(handler.KnobPositions[handler.KnobPositions.Count - 1],
                    Is.EqualTo(x / 4095f).Within(Tolerance), $"X={x}");
            }
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            InputSystem.AddDevice(pico);
            InputSystem.Update();
            Assert.That(handler.KnobPositions[handler.KnobPositions.Count - 1], Is.Null);
            Report(pico, 0);
            Assert.That(handler.KnobPositions[handler.KnobPositions.Count - 1], Is.EqualTo(0f));
        }

        // AddDevice<Keyboard>() は仮想の別 Keyboard。OS の共通 Keyboard はテスト用ランタイムに列挙させる。
        Keyboard AddSystemKeyboard()
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var runtime = typeof(InputTestFixture).GetProperty("runtime", flags).GetValue(this);
            var report = runtime.GetType().GetMethod("ReportNewInputDevice", new[] { typeof(string), typeof(int) });
            var description = new InputDeviceDescription { deviceClass = "Keyboard", interfaceName = "Test" };
            int id = (int)report.Invoke(runtime, new object[] { description.ToJson(), 0 });
            InputSystem.Update();
            var keyboard = (Keyboard)InputSystem.GetDeviceById(id);
            Assert.That(keyboard.native, Is.True);
            return keyboard;
        }

        [Test]
        public void H01_分離されたKeyboardの押下はPicoを抜いても残す()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, handler);
            AddSystemKeyboard();
            var other = InputSystem.AddDevice<Keyboard>();
            var pico = AddPico();
            presenter.Start();
            Report(pico, 3276);
            Press(other.rightArrowKey);
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            InputSystem.Update();
            AssertDirections(handler.FireMoves, new Vector2F(1, 0));
        }

#if UNITY_EDITOR_WIN
        [TestCase(false)]
        [TestCase(true)]
        public void H01_機器別に見えるKeyboardや未使用のPicoを外してもPCの矢印を保つ(bool separate)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, handler);
            var pc = AddSystemKeyboard();
            var pico = AddPico();
            var other = separate ? AddSystemKeyboard() : AddPico();
            presenter.Start();
            Report(pico, 3276);
            if (!separate) Report(other, 1229);
            Press(pc.rightArrowKey);
            InputSystem.RemoveDevice(other);
            if (separate) InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            InputSystem.Update();
            AssertDirections(handler.FireMoves, new Vector2F(1, 0));
        }

        // 切断時に Keyboard 自体が外れる場合と、同じ Keyboard が残る場合を分けて調べる。
        [TestCase("before", false)]
        [TestCase("before", true)]
        [TestCase("disabled", false)]
        [TestCase("disabled", true)]
        [TestCase("reenter", false)]
        [TestCase("reenter", true)]
        public void H01_初報前や停止中の切断と再入場で方向を残さない(string route, bool keyboardRemoved)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var pc = InputSystem.AddDevice<Keyboard>();
            var arrows = AddSystemKeyboard();
            var pico = AddPico();
            using (var view = new GameInputView(Object.Instantiate(source), history))
            using (var presenter = new GameInputPresenter(view, handler))
            {
                presenter.Start();
                if (route != "before") Report(pico, 3276);
                Press(pc.wKey);
                Press(arrows.rightArrowKey);
                AssertDirections(handler.FireMoves, new Vector2F(1, 0));
                if (route == "disabled") view.Disable();
                InputSystem.RemoveDevice(pico);
                if (keyboardRemoved) InputSystem.RemoveDevice(arrows);
                InputSystem.Update();
                if (route == "disabled") view.Enable();
                InputSystem.Update();
                InputSystem.Update();
                AssertDirections(handler.PotMoves, new Vector2F(0, 1));
                AssertDirections(handler.FireMoves, new Vector2F(1, 0), new Vector2F(0, 0));
            }
            if (route != "reenter") return;
            var next = new RecordingInputHandler();
            using var later = new GameInputView(Object.Instantiate(source), history);
            using var again = new GameInputPresenter(later, next);
            again.Start();
            InputSystem.Update();
            InputSystem.Update();
            AssertDirections(next.PotMoves, new Vector2F(0, 1));
            AssertDirections(next.FireMoves);
        }

        [Test]
        public void H01_Pico切断後も別のKeyboardの逆向きと同じ向きの入力を受け取る()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var first = AddSystemKeyboard();
            var second = InputSystem.AddDevice<Keyboard>();
            var pico = AddPico();
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            Report(pico, 3276);
            Press(first.rightArrowKey);
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            var right = new Vector2F(1, 0);
            var stop = new Vector2F(0, 0);
            var left = new Vector2F(-1, 0);
            AssertDirections(handler.FireMoves, right, stop);
            Press(second.leftArrowKey);
            AssertDirections(handler.FireMoves, right, stop, left);
            Release(second.leftArrowKey);
            Press(second.rightArrowKey);
            Release(second.rightArrowKey);
            Assert.That(first.rightArrowKey.isPressed, Is.True);
            AssertDirections(handler.FireMoves, right, stop, left, stop, right, stop);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void H01_保留中の矢印を離して押し直せば新しい入力を渡す(bool disabled, bool sameUpdate)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var keyboard = AddSystemKeyboard();
            var pico = AddPico();
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            Report(pico, 3276);
            Press(keyboard.rightArrowKey);
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            var right = new Vector2F(1, 0);
            var stop = new Vector2F(0, 0);
            AssertDirections(handler.FireMoves, right, stop);
            if (disabled) view.Disable();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            if (!sameUpdate) InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            InputSystem.Update();
            if (disabled) AssertDirections(handler.FireMoves, right, stop);
            if (disabled) view.Enable();
            InputSystem.Update();
            InputSystem.Update();
            AssertDirections(handler.FireMoves, right, stop, right);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void H01_受付停止中の再接続と同じキーの押し続けを区別する(bool reconnect)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var keyboard = AddSystemKeyboard();
            var pico = AddPico();
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            Report(pico, 3276);
            Press(keyboard.rightArrowKey);
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            view.Disable();
            if (reconnect)
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.AddDevice(keyboard);
            }
            else
            {
                // 矢印を含まない差分報告は右キーを離したことにはならない。
                QueueKeyByteDelta(keyboard, Key.W);
                InputSystem.Update();
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            InputSystem.Update();
            AssertDirections(handler.PotMoves);
            view.Enable();
            InputSystem.Update();
            InputSystem.Update();
            var right = new Vector2F(1, 0);
            var stop = new Vector2F(0, 0);
            if (reconnect) AssertDirections(handler.FireMoves, right, stop, right);
            else AssertDirections(handler.FireMoves, right, stop);
        }

        [Test]
        public void H01_Pico切断で共通Keyboardに残った方向だけを除き別の入力を受け取る()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = AddSystemKeyboard();
            var pico = AddPico();
            presenter.Start();
            Report(pico, 3276);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.RightArrow));
            InputSystem.Update();
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            var right = new Vector2F(1, 0);
            var up = new Vector2F(0, 1);
            var left = new Vector2F(-1, 0);
            var stop = new Vector2F(0, 0);
            Assert.That(keyboard.rightArrowKey.isPressed, Is.True);
            AssertDirections(handler.FireMoves, right, stop);
            Press(keyboard.leftArrowKey);
            Release(keyboard.leftArrowKey);
            AssertDirections(handler.FireMoves, right, stop, left, stop);
            InputSystem.AddDevice(pico);
            Report(pico, 1229);
            AssertDirections(handler.FireMoves, right, stop, left, stop);
            Release(keyboard.rightArrowKey);
            Press(keyboard.upArrowKey);
            Release(keyboard.upArrowKey);
            Press(keyboard.rightArrowKey);
            AssertDirections(handler.FireMoves, right, stop, left, stop, up, stop, right);
            AssertDirections(handler.PotMoves, up);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void H01_受付停止中の抜き挿しと再入場後も離した矢印だけを再び受け取る(bool reset)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var keys = AddSystemKeyboard();
            var pico = AddPico();
            using (var view = new GameInputView(Object.Instantiate(source), history))
            using (var presenter = new GameInputPresenter(view, handler))
            {
                presenter.Start();
                Report(pico, 3276);
                view.Disable();
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.RightArrow, Key.UpArrow, Key.W));
                InputSystem.Update();
                InputSystem.RemoveDevice(pico);
                InputSystem.AddDevice(pico);
                if (reset)
                {
                    InputSystem.ResetDevice(keys);
                    InputSystem.QueueStateEvent(keys, new KeyboardState(Key.RightArrow, Key.UpArrow, Key.W));
                    InputSystem.Update();
                }
                Report(pico, 1229);
                view.Enable();
                InputSystem.Update();
                AssertDirections(handler.FireMoves);
                AssertDirections(handler.PotMoves, new Vector2F(0, 1));
            }
            Release(keys.rightArrowKey);
            Press(keys.rightArrowKey);
            var next = new RecordingInputHandler();
            using var later = new GameInputView(Object.Instantiate(source), history);
            using var again = new GameInputPresenter(later, next);
            again.Start();
            InputSystem.Update();
            InputSystem.Update();
            AssertDirections(next.FireMoves, new Vector2F(1, 0));
        }
#else
        [Test]
        public void H01_Windows以外ではPicoを抜いてもPCの矢印を保留しない()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var view = new GameInputView(Object.Instantiate(source), null);
            using var presenter = new GameInputPresenter(view, handler);
            var keys = AddSystemKeyboard();
            var pico = AddPico();
            presenter.Start();
            Report(pico, 3276);
            Press(keys.rightArrowKey);
            InputSystem.RemoveDevice(pico);
            InputSystem.Update();
            InputSystem.Update();
            AssertDirections(handler.FireMoves, new Vector2F(1, 0));
        }
#endif

        [TestCase(0, "CircuitPython HID")]
        [TestCase(2867, "CircuitPython HID")]
#if UNITY_EDITOR_OSX
        [TestCase(0, "Pico")]
        [TestCase(2867, "Pico")]
#endif
        public void H01_Scopeの開始前に届いたPicoの静止位置を再送なしで取得する(int x, string product)
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            using var history = new KnobReportHistory(source.FindAction("Fire/Knob"));
            var pico = AddPico(product);
            Report(pico, (ushort)x);
            using var view = new GameInputView(Object.Instantiate(source), history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            Assert.That(handler.KnobPositions[0], Is.EqualTo(x / 4095f).Within(Tolerance));
            Assert.That(source.FindAction("Fire/Knob").bindings.Count, Is.Zero);
        }

        // View と Presenter は各テストで using を使って作り、InputTestFixture の後始末より先に破棄する。
        public override void Setup()
        {
            base.Setup();
            currentTime = 1;
            InputSystem.RegisterLayout<TestKnob>();
            InputSystem.RegisterLayout<TestKnobPad>();
            InputSystem.RegisterLayout<TestResetPad>();
            handler = new RecordingInputHandler();
        }

        [Test]
        public void W09_01_鍋と火の方向を分け_押し続けても押下は1回()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            presenter.Start();

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.RightArrow));
            InputSystem.Update();

            AssertDirections(handler.PotMoves, new Vector2F(0, 1));
            AssertDirections(handler.FireMoves, new Vector2F(1, 0));

            Press(keyboard.leftShiftKey);
            InputSystem.Update();
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1));

            Release(keyboard.leftShiftKey);
            Press(keyboard.leftShiftKey);
            Assert.That(handler.Interacts, Is.EqualTo(2));
        }

        [Test]
        public void W09_02_接続だけでは送らず最初の有効値0を渡す()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();

            var knob = InputSystem.AddDevice<TestKnob>();
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.Empty);

            InputSystem.QueueStateEvent(knob, new TestKnobState { position = 0 });
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.EqualTo(new float?[] { 0f }));
        }

        [Test]
        public void W09_02_切断した機器の方向だけ解除し_再接続で古い押下を出さない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var player1 = InputSystem.AddDevice<Keyboard>("Player1");
            var player2 = InputSystem.AddDevice<Keyboard>("Player2");
            presenter.Start();

            InputSystem.QueueStateEvent(player1, new KeyboardState(Key.W));
            InputSystem.QueueStateEvent(player2, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            AssertDirections(handler.PotMoves, new Vector2F(0, 1));
            AssertDirections(handler.FireMoves, new Vector2F(1, 0));
            Assert.That(handler.Interacts, Is.EqualTo(1));

            InputSystem.RemoveDevice(player2);
            InputSystem.Update();
            AssertDirections(handler.PotMoves, new Vector2F(0, 1));
            AssertDirections(handler.FireMoves, new Vector2F(1, 0), new Vector2F(0, 0));

            // 押したまま再接続する。方向は今の状態を取り直し、左Shift は新しい押下にしない。
            InputSystem.AddDevice(player2);
            InputSystem.QueueStateEvent(player2, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            AssertDirections(handler.FireMoves, new Vector2F(1, 0), new Vector2F(0, 0), new Vector2F(1, 0));
            Assert.That(handler.Interacts, Is.EqualTo(1));

            Release(player2.leftShiftKey);
            Press(player2.leftShiftKey);
            Assert.That(handler.Interacts, Is.EqualTo(2));
        }

        [Test]
        public void W09_02_再接続後の報告が分かれて届いても_押したままの左Shiftを押下にしない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            presenter.Start();

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1));

            InputSystem.RemoveDevice(keyboard);
            InputSystem.Update();

            // 押したまま付け直す。最初の報告は右矢印のバイトだけを含む差分で、左Shift を含まない。
            InputSystem.AddDevice(keyboard);
            QueueKeyByteDelta(keyboard, Key.RightArrow);
            InputSystem.Update();
            // 前提1：右矢印だけの差分が受け付けられた。
            AssertDirections(handler.FireMoves, new Vector2F(1, 0), new Vector2F(0, 0), new Vector2F(1, 0));
            // 前提2：付け直しで左Shift の状態は0に戻っている（1のままだと、前の実装でも押下が起きず確かめにならない）。
            // isPressed は付け直しの前の値のキャッシュを返しうるので、機器の状態を直接見る。
            Assert.That(keyboard.leftShiftKey.CheckStateIsAtDefault(), Is.True);
            Assert.That(handler.Interacts, Is.EqualTo(1));

            // 次の報告で、押したままの左Shift が届く。古い押下なので押下にしない。
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1));

            Release(keyboard.leftShiftKey);
            Press(keyboard.leftShiftKey);
            Assert.That(handler.Interacts, Is.EqualTo(2));
        }

        [Test]
        public void W09_02_再接続後の報告が分かれて届いても_離していたEscの本当の押下は捨てない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            presenter.Start();

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            InputSystem.RemoveDevice(keyboard);
            InputSystem.Update();

            // 左Shift を押したまま付け直す。最初の報告は右矢印のバイトだけの差分で、同じバイトの Esc は離している。
            InputSystem.AddDevice(keyboard);
            QueueKeyByteDelta(keyboard, Key.RightArrow);
            InputSystem.Update();
            Assert.That(keyboard.leftShiftKey.CheckStateIsAtDefault(), Is.True);
            Assert.That(handler.TogglePauses, Is.EqualTo(0));

            // 左Shift をまだ確かめていない間に、本当に Esc を押す。付け直した時点で離していたので、押下として届く。
            QueueKeyByteDelta(keyboard, Key.Escape, Key.RightArrow);
            InputSystem.Update();
            Assert.That(handler.TogglePauses, Is.EqualTo(1));
        }

        [Test]
        public void W09_02_機器をリセットしたら_押したままの印を外し_続く左Shiftの押下は1回届く()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            presenter.Start();

            Press(keyboard.leftShiftKey);
            Assert.That(handler.Interacts, Is.EqualTo(1));

            // 左Shift を押したまま付け直す。付け直した後の最初の報告で押されているので、押したままの印が付く。
            InputSystem.RemoveDevice(keyboard);
            InputSystem.Update();
            InputSystem.AddDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow, Key.LeftShift));
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1), "付け直した後に押したままの左Shiftは押下にしない");

            // 機器のリセット（キーボードは HardReset）は状態を既定値に戻す。この書き込みは onEvent を通らず、
            // 離したことが報告で届かない。
            InputSystem.ResetDevice(keyboard);
            InputSystem.Update();
            Assert.That(keyboard.leftShiftKey.CheckStateIsAtDefault(), Is.True);

            Press(keyboard.leftShiftKey);
            Assert.That(handler.Interacts, Is.EqualTo(2), "リセットの後の本当の押下は捨てない");
        }

        [Test]
        public void W09_02_一部を残すリセットでも_押したままの印を外し_続く押下は1回届く()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            // リセットで値を残すコントロール（dontReset）を持つ機器は、ResetDevice が SoftReset になる。
            var pad = InputSystem.AddDevice<TestResetPad>();
            presenter.Start();

            InputSystem.QueueStateEvent(pad, new TestResetPadState { button = 1 });
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1));

            // 押したまま付け直す。付け直した後の最初の報告で押されているので、押したままの印が付く。
            InputSystem.RemoveDevice(pad);
            InputSystem.Update();
            InputSystem.AddDevice(pad);
            InputSystem.QueueStateEvent(pad, new TestResetPadState { button = 1 });
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(1), "付け直した後に押したままのボタンは押下にしない");

            var changes = new List<InputDeviceChange>();
            System.Action<InputDevice, InputDeviceChange> record = (device, change) => changes.Add(change);
            InputSystem.onDeviceChange += record;
            try { InputSystem.ResetDevice(pad); }
            finally { InputSystem.onDeviceChange -= record; }
            InputSystem.Update();
            Assert.That(changes, Is.EqualTo(new[] { InputDeviceChange.SoftReset }));
            Assert.That(pad.button.CheckStateIsAtDefault(), Is.True);

            InputSystem.QueueStateEvent(pad, new TestResetPadState { button = 1 });
            InputSystem.Update();
            Assert.That(handler.Interacts, Is.EqualTo(2), "SoftReset の後の本当の押下は捨てない");
        }

        [Test]
        public void W09_04_静止したつまみの値を取り_切断でnull_再接続後は届いた値だけ渡す()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            // 0.70 で静止したつまみ。同期を頼まれたときだけ今の位置を送る。
            var knob = InputSystem.AddDevice<TestKnob>();
            knob.AcceptsSync = true;
            knob.SyncPosition = 0.70f;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            presenter.Start();
            Assert.That(knob.SyncRequests, Is.EqualTo(1));

            // 回さなくても、同期に答えて送られた静止中の位置を渡す。方向キーと同時に使える。
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.70f).Within(Tolerance));
            AssertDirections(handler.FireMoves, new Vector2F(1, 0));

            InputSystem.RemoveDevice(knob);
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(2));
            Assert.That(handler.KnobPositions[1], Is.Null);

            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, 1) });
            InputSystem.Update();
            Assert.That(handler.Wheels, Has.Count.EqualTo(1));
            Assert.That(handler.Wheels[0], Is.EqualTo(GameInputPresenter.PowerPerWheelNotch).Within(Tolerance));

            // 0.30 で静止したまま付け直す。接続の通知だけでは送らず、同期に答えて届いた位置を渡す。
            knob.SyncPosition = 0.30f;
            InputSystem.AddDevice(knob);
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(2));

            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(3));
            Assert.That(handler.KnobPositions[2], Is.EqualTo(0.30f).Within(Tolerance));
        }

        [Test]
        public void W09_04_同期に応じないつまみは_Scope前に届いた位置を渡す()
        {
            var actions = TestInputActions.Create();
            using var history = new KnobReportHistory(actions.FindAction("Fire/Knob", true));
            var knob = InputSystem.AddDevice<TestKnob>();
            InputSystem.QueueStateEvent(knob, new TestKnobState { position = 0.70f });
            InputSystem.Update();

            using var view = new GameInputView(actions, history);
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.70f).Within(Tolerance));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void W09_02_入場前の方向だけの報告と軸の0を区別する(bool axis, bool reconnect)
        {
            var actions = TestInputActions.Create();
            using var source = new GameInputView(actions);
            using var history = new KnobReportHistory(actions.FindAction("Fire/Knob", true));
            var pad = InputSystem.AddDevice<TestKnobPad>();
            var mouse = InputSystem.AddDevice<Mouse>();
            if (axis) InputSystem.QueueDeltaStateEvent(pad.position, 0f);
            else InputSystem.QueueDeltaStateEvent(pad.button, (byte)1);
            InputSystem.Update();
            if (reconnect)
            {
                InputSystem.RemoveDevice(pad);
                InputSystem.AddDevice(pad);
                InputSystem.QueueDeltaStateEvent(pad.button, (byte)1);
                InputSystem.Update();
            }

            using var game = new GameInputHandlerTests.RecordingGame();
            using var view = new GameInputView(Object.Instantiate(actions), history);
            using var presenter = new GameInputPresenter(view, game.Handler);
            presenter.Start();
            InputSystem.Update();
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, 1) });
            InputSystem.Update();
            if (axis && !reconnect)
            {
                Assert.That(game.Targets, Is.EqualTo(new float?[] { 0f }));
                Assert.That(game.Deltas, Is.Empty);
            }
            else
            {
                Assert.That(game.Targets, Is.Empty);
                Assert.That(game.Deltas, Is.EqualTo(new[] { GameInputPresenter.PowerPerWheelNotch }));
            }
        }

        [Test]
        public void W09_04_付け直してまだ報告の無いつまみは_Scopeを作り直しても0を送らない()
        {
            var knob = InputSystem.AddDevice<TestKnob>();
            InputSystem.QueueStateEvent(knob, new TestKnobState { position = 0.70f });
            InputSystem.Update();
            InputSystem.RemoveDevice(knob);
            InputSystem.AddDevice(knob);
            // 付け直した機器は、同期の要求に応じるが、まだ今の位置を送ってこない。
            knob.AcceptsSync = true;

            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.Empty);

            InputSystem.QueueStateEvent(knob, new TestKnobState { position = 0.30f });
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.30f).Within(Tolerance));
        }

        [Test]
        public void W09_02_方向とつまみが載った機器で_方向だけの報告では送らず軸の報告で0を渡す()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();

            var pad = InputSystem.AddDevice<TestKnobPad>();
            InputSystem.Update();

            // 方向キーの差分だけが先に届いても、つまみの値はまだ届いていない。
            InputSystem.QueueDeltaStateEvent(pad.button, (byte)1);
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.Empty);

            InputSystem.QueueStateEvent(pad, new TestKnobPadState { position = 0, button = 1 });
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.EqualTo(new float?[] { 0f }));
        }

        [Test]
        public void W09_02_方向とつまみが載った機器で_軸だけの差分でも有効値になる()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();

            var pad = InputSystem.AddDevice<TestKnobPad>();
            InputSystem.QueueDeltaStateEvent(pad.position, 0.30f);
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.30f).Within(Tolerance));
        }

        // W09-03（PlayMode）は Scope を作り直す流れを見る。ここでは同じ View の受付の止め直しと、購読の解除を見る。
        [Test]
        public void W09_03_同じViewで有効化し直してもEscの要求は1回()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            presenter.Start();

            // 重ねて有効化しても、Action への登録は1つのまま。
            view.Enable();
            view.Disable();
            view.Enable();

            Press(keyboard.escapeKey);
            Release(keyboard.escapeKey);
            Assert.That(handler.TogglePauses, Is.EqualTo(1));
        }

        [Test]
        public void W09_03_Presenterを破棄するとViewが動いていても要求しない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            var keyboard = InputSystem.AddDevice<Keyboard>();
            using (var presenter = new GameInputPresenter(view, handler))
            {
                presenter.Start();
            }

            // View を別の持ち主が有効化し直しても、破棄した Presenter の購読は残らない。
            view.Enable();
            Press(keyboard.escapeKey);
            Release(keyboard.escapeKey);
            Assert.That(handler.TogglePauses, Is.EqualTo(0));
        }

        [Test]
        public void 受付を止めている間に離した方向は_再開後に解除を渡す()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            presenter.Start();

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            AssertDirections(handler.PotMoves, new Vector2F(0, 1));

            view.Disable();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            view.Enable();
            InputSystem.Update();
            AssertDirections(handler.PotMoves, new Vector2F(0, 1), new Vector2F(0, 0));
        }

        [Test]
        public void 受付を止めている間に外したつまみは_再開後にnullを渡す()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            var knob = InputSystem.AddDevice<TestKnob>();
            InputSystem.QueueStateEvent(knob, new TestKnobState { position = 0.70f });
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            Assert.That(handler.KnobPositions[0], Is.EqualTo(0.70f).Within(Tolerance));

            // 止めている間に外して、報告の無いまま付け直す（同期には応じるが、まだ位置を送らない）。
            view.Disable();
            InputSystem.RemoveDevice(knob);
            knob.AcceptsSync = true;
            InputSystem.AddDevice(knob);
            view.Enable();
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Has.Count.EqualTo(2));
            Assert.That(handler.KnobPositions[1], Is.Null);
        }

        [Test]
        public void ホイール1目盛りを仮の量に換算する()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var mouse = InputSystem.AddDevice<Mouse>();
            presenter.Start();

            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0, -1) });
            InputSystem.Update();

            // 仮想の値を直接入れるので、OS ごとのスクロール量の差（ScrollDeltaBehavior）はここでは見ない。W30-06 の実機確認で見る。
            Assert.That(handler.Wheels, Has.Count.EqualTo(1));
            Assert.That(handler.Wheels[0], Is.EqualTo(-GameInputPresenter.PowerPerWheelNotch).Within(Tolerance));
        }

        [Test]
        public void 同じ更新でホイールの報告が分かれて届いても_量を二重に数えない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            presenter.Start();

            // マウスの scroll は更新の中で足し込まれる。間にキーボードの報告が挟まると、
            // Input System は2つのマウスの報告を1つにまとめず、1 と 2 の2回 performed になる。
            QueueScroll(mouse, 1);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            QueueScroll(mouse, 1);
            InputSystem.Update();

            Assert.That(handler.Wheels, Has.Count.EqualTo(1), "更新の最後に1回だけ渡す");
            Assert.That(handler.Wheels[0], Is.EqualTo(GameInputPresenter.PowerPerWheelNotch * 2).Within(Tolerance));
        }

        [Test]
        public void 同じ更新でホイールの正負が打ち消し合えば_何も渡さない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            presenter.Start();

            QueueScroll(mouse, 1);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            QueueScroll(mouse, -1);
            InputSystem.Update();

            Assert.That(handler.Wheels, Is.Empty);
        }

        [Test]
        public void ホイールの量は次の更新に持ち越さず_受付を止めている間の分は再開後に渡さない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var mouse = InputSystem.AddDevice<Mouse>();
            presenter.Start();

            QueueScroll(mouse, 1);
            InputSystem.Update();
            InputSystem.Update();
            Assert.That(Sum(handler.Wheels), Is.EqualTo(GameInputPresenter.PowerPerWheelNotch).Within(Tolerance));

            QueueScroll(mouse, 1);
            InputSystem.Update();
            Assert.That(Sum(handler.Wheels), Is.EqualTo(GameInputPresenter.PowerPerWheelNotch * 2).Within(Tolerance));

            // 受付を止めている間の分は、再開後に渡さない。
            view.Disable();
            QueueScroll(mouse, 1);
            InputSystem.Update();
            view.Enable();
            InputSystem.Update();
            Assert.That(Sum(handler.Wheels), Is.EqualTo(GameInputPresenter.PowerPerWheelNotch * 2).Within(Tolerance));
        }

        [Test]
        public void 更新の途中で受付を止めると_まだ渡していないホイールの量を捨てる()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var mouse = InputSystem.AddDevice<Mouse>();
            // View より先に登録した onAfterUpdate は、View の onAfterUpdate より先に呼ばれる。
            // ホイールを読んだ後、View が量を渡す前に受付を止める（View の呼び出しの解除は更新の後に反映されるため、
            // 止めた更新でも View の onAfterUpdate は呼ばれる。止めたときに量を捨てていなければ、ここで渡してしまう）。
            var stopped = false;
            System.Action stopOnce = () =>
            {
                if (stopped) return;
                stopped = true;
                view.Disable();
            };
            InputSystem.onAfterUpdate += stopOnce;
            try
            {
                presenter.Start();

                QueueScroll(mouse, 1);
                InputSystem.Update();
                Assert.That(stopped, Is.True);
                Assert.That(handler.Wheels, Is.Empty);

                view.Enable();
                InputSystem.Update();
                Assert.That(handler.Wheels, Is.Empty);
            }
            finally
            {
                InputSystem.onAfterUpdate -= stopOnce;
            }
        }

        [Test]
        public void 更新の途中で受付を止めると_その更新では方向とつまみを渡さない()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var knob = InputSystem.AddDevice<TestKnob>();
            // View より先に登録した onAfterUpdate は View より先に呼ばれる。止めた更新でも、
            // 呼び出しの解除は更新の後に反映されるので、View の onAfterUpdate は呼ばれる。
            var stopNext = false;
            System.Action stopOnce = () =>
            {
                if (!stopNext) return;
                stopNext = false;
                view.Disable();
            };
            InputSystem.onAfterUpdate += stopOnce;
            try
            {
                presenter.Start();

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.RightArrow));
                InputSystem.QueueStateEvent(knob, new TestKnobState { position = 0.5f });
                InputSystem.Update();
                AssertDirections(handler.PotMoves, new Vector2F(0, 1));
                AssertDirections(handler.FireMoves, new Vector2F(1, 0));
                Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));

                // 止めた更新では、方向の解除もつまみの指定なしも渡さない。
                stopNext = true;
                InputSystem.Update();
                Assert.That(stopNext, Is.False);
                AssertDirections(handler.PotMoves, new Vector2F(0, 1));
                AssertDirections(handler.FireMoves, new Vector2F(1, 0));
                Assert.That(handler.KnobPositions, Has.Count.EqualTo(1));
            }
            finally
            {
                InputSystem.onAfterUpdate -= stopOnce;
            }
        }

        [Test]
        public void つまみの範囲外の値は0から1に収める()
        {
            using var view = new GameInputView(TestInputActions.Create());
            using var presenter = new GameInputPresenter(view, handler);
            presenter.Start();
            var knob = InputSystem.AddDevice<TestKnob>();

            InputSystem.QueueStateEvent(knob, new TestKnobState { position = 1.2f });
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.EqualTo(new float?[] { 1f }));

            InputSystem.QueueStateEvent(knob, new TestKnobState { position = 1f });
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.EqualTo(new float?[] { 1f, 1f }));

            // Fire/Knob の Axis は既定で値を収めないので、0未満は Presenter の Clamp01 だけが下限で止める。
            InputSystem.QueueStateEvent(knob, new TestKnobState { position = -0.2f });
            InputSystem.Update();
            Assert.That(handler.KnobPositions, Is.EqualTo(new float?[] { 1f, 1f, 0f }));

            // NaN は Action が動いていない扱いにして0を返すので、機器からは Presenter の NaN の弾きまで届かない。ここでは見ない。
        }

        [Test]
        public void 入力設定にActionが無くViewを作れないときは_渡された入力設定を破棄する()
        {
            var actions = TestInputActions.Create();
            actions.RemoveActionMap("Control");

            Assert.Throws<System.ArgumentException>(() => new GameInputView(actions));
            Assert.That(actions == null, Is.True, "View が持ち主として破棄していない");
        }

        static void AssertDirections(List<Vector2F> actual, params Vector2F[] expected)
        {
            Assert.That(actual, Has.Count.EqualTo(expected.Length), Describe(actual));
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.That(actual[i].X, Is.EqualTo(expected[i].X).Within(Tolerance), Describe(actual));
                Assert.That(actual[i].Y, Is.EqualTo(expected[i].Y).Within(Tolerance), Describe(actual));
            }
        }

        static string Describe(List<Vector2F> moves)
        {
            var parts = new List<string>();
            foreach (var move in moves) parts.Add($"({move.X}, {move.Y})");
            return "実際: " + string.Join(" ", parts);
        }

        // first と rest を含む1バイトだけを書き換える差分の報告を送る。そのバイトでは渡したキーだけを押した状態にする。
        // キーはすべて同じバイトにあること。キーを1つも渡さずには呼べない。
        // InputSystem.QueueDeltaStateEvent はビットのコントロールを受け付けず、
        // DeltaStateEvent.From はバイト0から作るので、ほかのキーのバイトを含まないよう手で組む。
        static unsafe void QueueKeyByteDelta(Keyboard keyboard, Key first, params Key[] rest)
        {
            var keys = new List<Key> { first };
            keys.AddRange(rest);
            var byteOffset = KeyByteOffset(keyboard, first);
            Assert.That(byteOffset, Is.Not.EqualTo(KeyByteOffset(keyboard, Key.LeftShift)),
                "左Shift と同じバイトでは差分から外せない");

            byte bits = 0;
            foreach (var key in keys)
            {
                Assert.That(KeyByteOffset(keyboard, key), Is.EqualTo(byteOffset), "キーが同じバイトにない");
                bits |= (byte)(1 << (int)(keyboard[key].stateBlock.bitOffset % 8));
            }

            var payloadOffset = sizeof(InputEvent) + 8;
            var eventSize = payloadOffset + 1;
            var buffer = stackalloc byte[(eventSize + 3) / 4 * 4];
            var deltaEvent = (DeltaStateEvent*)buffer;
            deltaEvent->baseEvent = new InputEvent(DeltaStateEvent.Type, eventSize, keyboard.deviceId);
            deltaEvent->stateFormat = keyboard.stateBlock.format;
            deltaEvent->stateOffset = byteOffset;
            buffer[payloadOffset] = bits;
            InputSystem.QueueEvent(new InputEventPtr((InputEvent*)buffer));
        }

        static uint KeyByteOffset(Keyboard keyboard, Key key)
        {
            var block = keyboard[key].stateBlock;
            return block.byteOffset - keyboard.stateBlock.byteOffset + block.bitOffset / 8;
        }

        static class TestInputActions
        {
            // 本物の入力設定を複製し、未割り当ての Fire/Knob にだけテスト用のつまみを割り当てる。
            public static InputActionAsset Create()
            {
                var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
                var actions = Object.Instantiate(source);
                var knob = actions.FindAction("Fire/Knob", true);
                knob.AddBinding("<TestKnob>/position");
                knob.AddBinding("<TestKnobPad>/position");
                actions.FindAction("Pot/Interact", true).AddBinding("<TestResetPad>/button");
                return actions;
            }
        }

        sealed class RecordingInputHandler : IGameInputHandler
        {
            public List<Vector2F> PotMoves { get; } = new List<Vector2F>();
            public List<Vector2F> FireMoves { get; } = new List<Vector2F>();
            public List<float?> KnobPositions { get; } = new List<float?>();
            public List<float> Wheels { get; } = new List<float>();
            public int Interacts { get; private set; }
            public int TogglePauses { get; private set; }

            public void OnPotMove(Vector2F direction) => PotMoves.Add(direction);
            public void OnFireMove(Vector2F direction) => FireMoves.Add(direction);
            public void OnInteract() => Interacts++;
            public void OnKnobPosition(float? normalizedPosition) => KnobPositions.Add(normalizedPosition);
            public void OnWheel(float normalizedDelta) => Wheels.Add(normalizedDelta);
            public void OnTogglePause() => TogglePauses++;
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 4)]
    public struct TestKnobState : IInputStateTypeInfo
    {
        [InputControl(name = "position", layout = "Axis")]
        [FieldOffset(0)]
        public float position;

        public FourCC format => new FourCC('T', 'K', 'N', 'B');
    }

    // 自作つまみの代わり。実機の軸パスは H01 #81 で決まる。
    [InputControlLayout(stateType = typeof(TestKnobState))]
    public sealed class TestKnob : InputDevice
    {
        // 同期の要求に応じる機器として振る舞う。
        public bool AcceptsSync { get; set; }
        // 同期に応じたときに送る、静止中の位置。null なら応じても位置を送らない。
        public float? SyncPosition { get; set; }
        // 応じた同期の要求の数。
        public int SyncRequests { get; set; }

        protected override unsafe long ExecuteCommand(InputDeviceCommand* commandPtr)
        {
            if (AcceptsSync && commandPtr->type == RequestSyncCommand.Type)
            {
                SyncRequests++;
                if (SyncPosition.HasValue)
                    InputSystem.QueueStateEvent(this, new TestKnobState { position = SyncPosition.Value });
                return InputDeviceCommand.GenericSuccess;
            }
            return base.ExecuteCommand(commandPtr);
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 8)]
    public struct TestKnobPadState : IInputStateTypeInfo
    {
        [InputControl(name = "position", layout = "Axis")]
        [FieldOffset(0)]
        public float position;

        // 方向キーの代わり。軸とは別の場所に置き、差分の報告で軸を含まないようにする。
        [InputControl(name = "button", layout = "Button")]
        [FieldOffset(4)]
        public byte button;

        public FourCC format => new FourCC('T', 'K', 'N', 'P');
    }

    // 方向キーとつまみが1台に載った機器の代わり（D08 4節1）。
    [InputControlLayout(stateType = typeof(TestKnobPadState))]
    public sealed class TestKnobPad : InputDevice
    {
        public AxisControl position { get; private set; }
        public ButtonControl button { get; private set; }

        protected override void FinishSetup()
        {
            base.FinishSetup();
            position = GetChildControl<AxisControl>("position");
            button = GetChildControl<ButtonControl>("button");
        }
    }

    [StructLayout(LayoutKind.Explicit, Size = 2)]
    public struct TestResetPadState : IInputStateTypeInfo
    {
        [InputControl(name = "button", layout = "Button", format = "BIT")]
        [FieldOffset(0)]
        public byte button;

        // リセットで値を残すコントロール。これがあると、機器のリセットは SoftReset になる。
        [InputControl(name = "keep", layout = "Button", format = "BIT", dontReset = true)]
        [FieldOffset(1)]
        public byte keep;

        public FourCC format => new FourCC('T', 'R', 'S', 'T');
    }

    // リセットで SoftReset になる機器の代わり（キーボードにはリセットで残すコントロールが無く、常に HardReset になる）。
    [InputControlLayout(stateType = typeof(TestResetPadState))]
    public sealed class TestResetPad : InputDevice
    {
        public ButtonControl button { get; private set; }

        protected override void FinishSetup()
        {
            base.FinishSetup();
            button = GetChildControl<ButtonControl>("button");
        }
    }
}
