using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace Hackathon26Win07.Game.TypeI
{
    // Input System の Action と機器の接続を見張り、生の値を Presenter へ流す。
    // 受け取った InputActionAsset は、この View が破棄する。
    public sealed class GameInputView : IDisposable
    {
        readonly InputActionAsset actions;
        readonly InputActionMap[] maps;
        readonly InputAction potMove;
        readonly InputAction fireMove;
        readonly InputAction interact;
        readonly InputAction knob;
        readonly InputAction wheel;
        readonly InputAction togglePause;

        readonly Subject<Vector2> potMoved = new Subject<Vector2>();
        readonly Subject<Vector2> fireMoved = new Subject<Vector2>();
        readonly Subject<Unit> interacted = new Subject<Unit>();
        readonly Subject<float?> knobChanged = new Subject<float?>();
        readonly Subject<float> wheelTurned = new Subject<float>();
        readonly Subject<Unit> pauseToggled = new Subject<Unit>();

        // 接続後に、押下のボタンをまだすべて確かめていない機器。確かめる前に押されていたボタンを押下にしない。
        readonly HashSet<InputDevice> devicesCheckingButtons = new HashSet<InputDevice>();
        // 接続後の報告で、押されているかを確かめたボタン。報告が分かれて届いても、ボタンごとに最初に読めた値で決める。
        readonly HashSet<InputControl> checkedSinceConnect = new HashSet<InputControl>();
        // 接続後につまみの軸を含む報告が届いた機器。ここにある間だけ、つまみの値を有効値として扱う。
        readonly HashSet<InputDevice> reportedKnobDevices = new HashSet<InputDevice>();
        // 有効化のときに同期を頼んだ、つまみの機器。同じ機器に二度頼まないために使う。
        readonly HashSet<InputDevice> awaitingKnobSync = new HashSet<InputDevice>();
        // 接続した時点で押されていたボタン。一度離されるまで押下にしない。
        readonly HashSet<InputControl> heldSinceConnect = new HashSet<InputControl>();

        readonly Action<InputAction.CallbackContext> onInteract;
        readonly Action<InputAction.CallbackContext> onTogglePause;
        readonly Action<InputAction.CallbackContext> onButtonReleased;
        readonly Action<InputAction.CallbackContext> onWheel;
        readonly Action<InputEventPtr, InputDevice> onEvent;
        readonly Action<InputDevice, InputDeviceChange> onDeviceChange;
        readonly Action onAfterUpdate;

        Vector2 lastPotMove;
        Vector2 lastFireMove;
        float? lastKnob;
        bool enabled;
        bool disposed;

        public GameInputView(InputActionAsset actions)
        {
            this.actions = actions ? actions : throw new ArgumentNullException(nameof(actions));
            // Map や Action が見つからず作れないときも、受け取った入力設定はこの View が破棄する。
            // 作れなければ Dispose が呼ばれず、RegisterTypeI で複製した入力設定が残るため。
            try
            {
                maps = new[]
                {
                    actions.FindActionMap("Pot", true),
                    actions.FindActionMap("Fire", true),
                    actions.FindActionMap("Control", true),
                };
                potMove = actions.FindAction("Pot/Move", true);
                interact = actions.FindAction("Pot/Interact", true);
                fireMove = actions.FindAction("Fire/Move", true);
                knob = actions.FindAction("Fire/Knob", true);
                wheel = actions.FindAction("Fire/Wheel", true);
                togglePause = actions.FindAction("Control/TogglePause", true);
            }
            catch
            {
                DestroyActions();
                throw;
            }

            onInteract = context => Press(context, interacted);
            onTogglePause = context => Press(context, pauseToggled);
            onButtonReleased = context => heldSinceConnect.Remove(context.control);
            onWheel = OnWheel;
            onEvent = OnEvent;
            onDeviceChange = OnDeviceChange;
            onAfterUpdate = OnAfterUpdate;
        }

        public Observable<Vector2> PotMoved => potMoved;
        public Observable<Vector2> FireMoved => fireMoved;
        public Observable<Unit> Interacted => interacted;
        // 有効値を得たら位置を、つまみの機器が外れたら null を流す。
        public Observable<float?> KnobChanged => knobChanged;
        // Input System が OS をまたいでそろえたスクロール量（1目盛りでおよそ ±1）。
        public Observable<float> WheelTurned => wheelTurned;
        public Observable<Unit> PauseToggled => pauseToggled;

        // 一時停止中も止めない。停止中の押下・差分は Session が捨てる。
        public void Enable()
        {
            if (disposed) throw new ObjectDisposedException(nameof(GameInputView));
            if (enabled) return;
            enabled = true;

            interact.performed += onInteract;
            interact.canceled += onButtonReleased;
            togglePause.performed += onTogglePause;
            togglePause.canceled += onButtonReleased;
            wheel.performed += onWheel;
            InputSystem.onEvent += onEvent;
            InputSystem.onDeviceChange += onDeviceChange;
            InputSystem.onAfterUpdate += onAfterUpdate;
            foreach (var map in maps) map.Enable();

            // 有効化の前から繋がっているつまみの機器は、今の位置を送るよう頼み、届くまで指定なしとする。
            // lastUpdateTime は付け直しても戻らず、付け直した直後の既定値0を有効値と取り違えるため。
            // 同期に応じない機器だけは、状態が届いたことがあれば今の位置を有効値とする
            // （H01 #81 で見直す。PR #141 の「残り」を参照）。
            foreach (var control in knob.controls)
            {
                var device = control.device;
                if (reportedKnobDevices.Contains(device) || awaitingKnobSync.Contains(device)) continue;
                if (InputSystem.TrySyncDevice(device)) awaitingKnobSync.Add(device);
                else if (device.lastUpdateTime > 0) reportedKnobDevices.Add(device);
            }
        }

        public void Disable()
        {
            if (!enabled) return;
            enabled = false;

            foreach (var map in maps) map.Disable();
            InputSystem.onAfterUpdate -= onAfterUpdate;
            InputSystem.onDeviceChange -= onDeviceChange;
            InputSystem.onEvent -= onEvent;
            wheel.performed -= onWheel;
            togglePause.canceled -= onButtonReleased;
            togglePause.performed -= onTogglePause;
            interact.canceled -= onButtonReleased;
            interact.performed -= onInteract;

            devicesCheckingButtons.Clear();
            checkedSinceConnect.Clear();
            reportedKnobDevices.Clear();
            awaitingKnobSync.Clear();
            heldSinceConnect.Clear();
            // 前回の値は Handler に最後に送った値のまま残す。止めている間に離した方向や外したつまみは、
            // 有効化し直した後の最初の更新で、今の値との差として送る。
        }

        public void Dispose()
        {
            if (disposed) return;
            Disable();
            disposed = true;

            potMoved.Dispose();
            fireMoved.Dispose();
            interacted.Dispose();
            knobChanged.Dispose();
            wheelTurned.Dispose();
            pauseToggled.Dispose();

            DestroyActions();
        }

        void DestroyActions()
        {
            if (Application.isPlaying) Object.Destroy(actions);
            else Object.DestroyImmediate(actions);
        }

        void Press(InputAction.CallbackContext context, Subject<Unit> pressed)
        {
            if (heldSinceConnect.Contains(context.control)) return;
            pressed.OnNext(Unit.Default);
        }

        void OnWheel(InputAction.CallbackContext context)
        {
            var delta = context.ReadValue<float>();
            if (delta != 0) wheelTurned.OnNext(delta);
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Reconnected:
                    devicesCheckingButtons.Add(device);
                    checkedSinceConnect.RemoveWhere(control => control.device == device);
                    reportedKnobDevices.Remove(device);
                    break;
                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                    devicesCheckingButtons.Remove(device);
                    checkedSinceConnect.RemoveWhere(control => control.device == device);
                    reportedKnobDevices.Remove(device);
                    heldSinceConnect.RemoveWhere(control => control.device == device);
                    break;
            }
        }

        // 状態が書き込まれる前に呼ばれる。接続後に、押下のボタンの値が初めて届いた報告を見分けるために使う。
        void OnEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;

            if (ContainsKnobValue(eventPtr, device)) reportedKnobDevices.Add(device);
            if (!devicesCheckingButtons.Contains(device)) return;

            // 報告に値が無いボタン（そのバイトを含まない差分など）は、値が届く報告まで待たせる。
            var allChecked = HoldIfPressed(interact, device, eventPtr);
            allChecked &= HoldIfPressed(togglePause, device, eventPtr);
            if (!allChecked) return;

            devicesCheckingButtons.Remove(device);
            checkedSinceConnect.RemoveWhere(control => control.device == device);
        }

        // その機器のボタンのうち、この報告で初めて値を読めたものを確かめ、押されていれば離すまで押下にしない。
        // その機器のボタンをすべて確かめ終えたら true。
        bool HoldIfPressed(InputAction action, InputDevice device, InputEventPtr eventPtr)
        {
            var allChecked = true;
            foreach (var control in action.controls)
            {
                if (control.device != device || !(control is ButtonControl button)) continue;
                if (checkedSinceConnect.Contains(control)) continue;
                if (!button.ReadValueFromEvent(eventPtr, out var value))
                {
                    allChecked = false;
                    continue;
                }

                checkedSinceConnect.Add(control);
                if (button.IsValueConsideredPressed(value)) heldSinceConnect.Add(control);
            }
            return allChecked;
        }

        // 方向とつまみは State なので、更新のたびに今の値を読み、変わったときだけ流す。
        // 機器の着脱でActionの状態が組み直されても、今の値から取り直せる。
        void OnAfterUpdate()
        {
            Publish(potMove.ReadValue<Vector2>(), ref lastPotMove, potMoved);
            Publish(fireMove.ReadValue<Vector2>(), ref lastFireMove, fireMoved);

            float? position = HasReportedKnob() ? knob.ReadValue<float>() : (float?)null;
            if (position != lastKnob)
            {
                lastKnob = position;
                knobChanged.OnNext(position);
            }
        }

        bool HasReportedKnob()
        {
            foreach (var control in knob.controls)
                if (reportedKnobDevices.Contains(control.device)) return true;
            return false;
        }

        // その報告がつまみの軸の範囲を含むときだけ true。方向キーだけの差分などは、つまみの報告に数えない。
        bool ContainsKnobValue(InputEventPtr eventPtr, InputDevice device)
        {
            foreach (var control in knob.controls)
            {
                if (control.device != device || !(control is InputControl<float> axis)) continue;
                if (axis.ReadValueFromEvent(eventPtr, out _)) return true;
            }
            return false;
        }

        static void Publish(Vector2 value, ref Vector2 last, Subject<Vector2> subject)
        {
            if (value == last) return;
            last = value;
            subject.OnNext(value);
        }
    }
}
