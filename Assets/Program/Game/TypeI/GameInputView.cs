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
    internal static class PicoKnob
    {
        // #81 で実測した HID の X 軸。汎用 Joystick やマウスには割り当てない。
        internal const string Path = "<HID::Raspberry Pi CircuitPython HID>/stick/x";

        // 履歴と Game の各複製で同じ軸を使い、既存の割り当てには触れない。
        internal static bool BindIfEmpty(InputAction action)
        {
            if (action.bindings.Count != 0) return false;
            action.AddBinding(Path);
            return true;
        }

        internal static float Read(AxisControl axis)
        {
            // HID の正規化は残し、中央付近 (1792〜2303) を消す axisDeadzone だけを通さない。
            return Mathf.Clamp01((axis.ReadUnprocessedValue() + 1f) * 0.5f);
        }
    }

    // Game Scope の外で届く、同期要求に応じない機器の初回報告も記録する。
    // 値は保持せず、現在の接続で実際に報告された軸だけを覚える。
    public sealed class KnobReportHistory : IDisposable
    {
        readonly InputAction knob;
        InputActionAsset ownedActions;
        readonly InputAction fallback;
        readonly HashSet<InputControl> reported = new HashSet<InputControl>();
        internal ButtonReportHistory Buttons { get; }
        internal static KnobReportHistory Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Current?.Dispose();
            var action = InputSystem.actions?.FindAction("Fire/Knob");
            if (action == null) return;
            Current = new KnobReportHistory(action);
            Application.quitting += Current.Dispose;
        }

        public KnobReportHistory(InputAction knob)
        {
            if (knob == null) throw new ArgumentNullException(nameof(knob));
            // controls を読むと設定全体が機器に結び付く。共有設定には触れず、
            // Game 入場前の報告も専用の複製だけで受け取る。渡された設定は破棄しない。
            var source = knob.actionMap?.asset;
            if (source)
            {
                ownedActions = Object.Instantiate(source);
                var map = ownedActions.FindActionMap(knob.actionMap.name, true);
                this.knob = map.FindAction(knob.name, true);
                PicoKnob.BindIfEmpty(this.knob);
                var interact = ownedActions.FindAction("Pot/Interact");
                var pause = ownedActions.FindAction("Control/TogglePause");
                if (interact != null && pause != null) Buttons = new ButtonReportHistory(interact, pause);
            }
            else
            {
                // 単独の Action も呼び出し側の所有物なので、未割当なら監視用に別途作る。
                if (knob.bindings.Count == 0) fallback = new InputAction(binding: PicoKnob.Path);
                this.knob = fallback ?? knob;
            }
            InputSystem.onEvent += Observe;
            InputSystem.onDeviceChange += Forget;
        }

        void Observe(InputEventPtr input, InputDevice device)
        {
            if (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>()) return;
            foreach (var control in knob.controls)
                if (control.device == device && control is InputControl<float> axis &&
                    !reported.Contains(control) && axis.ReadValueFromEvent(input, out _))
                    reported.Add(control);
        }

        void Forget(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.HardReset ||
                change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
                reported.RemoveWhere(control => control.device == device);
        }

        internal bool Contains(InputControl axis) => reported.Contains(axis);

        public void Dispose()
        {
            InputSystem.onDeviceChange -= Forget;
            InputSystem.onEvent -= Observe;
            Application.quitting -= Dispose;
            Buttons?.Dispose();
            fallback?.Dispose();
            reported.Clear();
            if (Current == this) Current = null;
            if (ownedActions)
            {
                if (Application.isPlaying) Object.Destroy(ownedActions);
                else Object.DestroyImmediate(ownedActions);
                ownedActions = null;
            }
        }
    }

    // 受付中かどうかと機器の接続状態は別。Scope をまたいでも、未報告のボタンだけ初回報告を待つ。
    internal sealed class ButtonReportHistory : IDisposable
    {
        readonly InputAction interact;
        readonly InputAction togglePause;
        // 接続後に、押下のボタンをまだすべて確かめていない機器。確かめる前に押されていたボタンを押下にしない。
        readonly HashSet<InputDevice> devicesCheckingButtons = new HashSet<InputDevice>();
        // 接続後の報告で、押されているかを確かめたボタン。報告が分かれて届いても、ボタンごとに最初に読めた値で決める。
        readonly HashSet<InputControl> checkedSinceConnect = new HashSet<InputControl>();
        // 接続した時点で押されていたボタン。一度離されるまで押下にしない。
        readonly HashSet<ButtonControl> heldSinceConnect = new HashSet<ButtonControl>();

        public ButtonReportHistory(InputAction interact, InputAction togglePause)
        {
            this.interact = interact;
            this.togglePause = togglePause;
            InputSystem.onDeviceChange += OnDeviceChange;
            InputSystem.onEvent += OnEvent;
        }

        public bool IsHeld(InputControl button) => button is ButtonControl key && heldSinceConnect.Contains(key);

        public void Dispose()
        {
            InputSystem.onEvent -= OnEvent;
            InputSystem.onDeviceChange -= OnDeviceChange;
            devicesCheckingButtons.Clear();
            checkedSinceConnect.Clear();
            heldSinceConnect.Clear();
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Reconnected:
                    devicesCheckingButtons.Add(device);
                    checkedSinceConnect.RemoveWhere(control => control.device == device);
                    break;
                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                    devicesCheckingButtons.Remove(device);
                    checkedSinceConnect.RemoveWhere(control => control.device == device);
                    heldSinceConnect.RemoveWhere(control => control.device == device);
                    break;
                case InputDeviceChange.SoftReset:
                case InputDeviceChange.HardReset:
                    // リセットは状態を既定値に戻すが、この書き込みは onEvent を通らず、離したことが報告で届かない。
                    // 印を残すと、その後の本当の押下が1回捨てられる。確かめ中のボタンはそのまま確かめを続ける。
                    heldSinceConnect.RemoveWhere(control => control.device == device);
                    break;
            }
        }

        // 状態が書き込まれる前に呼ばれる。接続後に、押下のボタンの値が初めて届いた報告を見分けるために使う。
        void OnEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;

            if (heldSinceConnect.Count != 0)
                heldSinceConnect.RemoveWhere(button => button.device == device &&
                    button.ReadValueFromEvent(eventPtr, out var value) && !button.IsValueConsideredPressed(value));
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
                if (button.IsValueConsideredPressed(value)) heldSinceConnect.Add(button);
            }
            return allChecked;
        }
    }

    // Input System の Action と機器の接続を見張り、生の値を Presenter へ流す。
    // 受け取った InputActionAsset は、この View が破棄する。そのため Object.Instantiate で作った複製を渡す。
    // 元のアセット（InputSystem.actions など）を渡してはいけない（Edit モードではアセットを破棄できず例外になる）。
    public sealed class GameInputView : IDisposable
    {
        readonly InputActionAsset actions;
        readonly InputActionMap[] maps;
        readonly InputAction potMove;
        readonly InputAction fireMove;
        readonly InputAction interact;
        readonly InputAction knob;
        readonly bool usePico;
        Keyboard lastArrowDevice;
        Keyboard disconnectedArrows;
        bool blockUp, blockDown, blockLeft, blockRight;
        readonly InputAction wheel;
        readonly InputAction togglePause;

        readonly Subject<Vector2> potMoved = new Subject<Vector2>();
        readonly Subject<Vector2> fireMoved = new Subject<Vector2>();
        readonly Subject<Unit> interacted = new Subject<Unit>();
        readonly Subject<float?> knobChanged = new Subject<float?>();
        readonly Subject<float> wheelTurned = new Subject<float>();
        readonly Subject<Unit> pauseToggled = new Subject<Unit>();

        // 接続後につまみの軸を含む報告が届いた機器。ここにある間だけ、つまみの値を有効値として扱う。
        readonly HashSet<InputDevice> reportedKnobDevices = new HashSet<InputDevice>();
        readonly Action<InputAction.CallbackContext> onInteract;
        readonly Action<InputAction.CallbackContext> onTogglePause;
        readonly Action<InputAction.CallbackContext> onWheel;
        readonly Action<InputEventPtr, InputDevice> onEvent;
        readonly Action<InputDevice, InputDeviceChange> onDeviceChange;
        readonly Action onAfterUpdate;

        Vector2 lastPotMove;
        Vector2 lastFireMove;
        float? lastKnob;
        // scroll の累積値はマウスごとに更新の先頭でゼロに戻る。
        readonly Dictionary<InputControl, float> wheelTotals = new Dictionary<InputControl, float>();
        float pendingWheel;
        bool enabled;
        bool disposed;

        readonly KnobReportHistory history;
        ButtonReportHistory localButtons;
        ButtonReportHistory Buttons => history?.Buttons ?? localButtons;

        public GameInputView(InputActionAsset actions) : this(actions, KnobReportHistory.Current) { }

        public GameInputView(InputActionAsset actions, KnobReportHistory history)
        {
            this.history = history;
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
                // Game Scope 所有の複製だけに追加し、設定済みの入力には従来の読み方を使う。
                usePico = PicoKnob.BindIfEmpty(knob);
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
            if (history?.Buttons == null) localButtons ??= new ButtonReportHistory(interact, togglePause);

            interact.performed += onInteract;
            togglePause.performed += onTogglePause;
            wheel.performed += onWheel;
            fireMove.performed += RememberArrowDevice;
            InputSystem.onEvent += onEvent;
            InputSystem.onDeviceChange += onDeviceChange;
            InputSystem.onAfterUpdate += onAfterUpdate;
            foreach (var map in maps) map.Enable();

            // 有効化の前から繋がっているつまみの機器は、今の位置を送るよう頼み、届くまで指定なしとする。
            // 同期に応じない場合だけ、接続後にその軸を受信していれば現在値を採用する。
            var unsynced = new HashSet<InputDevice>();
            var visited = new HashSet<InputDevice>();
            foreach (var control in knob.controls)
            {
                var device = control.device;
                if (visited.Add(device) && !InputSystem.TrySyncDevice(device)) unsynced.Add(device);
                if (unsynced.Contains(device) && history?.Contains(control) == true)
                    reportedKnobDevices.Add(device);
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
            fireMove.performed -= RememberArrowDevice;
            togglePause.performed -= onTogglePause;
            interact.performed -= onInteract;

            reportedKnobDevices.Clear();
            wheelTotals.Clear();
            pendingWheel = 0;
            // 前回の値は Handler に最後に送った値のまま残す。止めている間に離した方向や外したつまみは、
            // 有効化し直した後の最初の更新で、今の値との差として送る。
        }

        public void Dispose()
        {
            if (disposed) return;
            Disable();
            disposed = true;
            localButtons?.Dispose();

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
            if (Buttons.IsHeld(context.control)) return;
            pressed.OnNext(Unit.Default);
        }

        // 切断前の累積分を引くため、つまみ優先中も直前の値だけは覚える。
        void OnWheel(InputAction.CallbackContext context)
        {
            var total = context.ReadValue<float>();
            wheelTotals.TryGetValue(context.control, out var previous);
            wheelTotals[context.control] = total;
            if (reportedKnobDevices.Count == 0) pendingWheel += total - previous;
        }

        // 機器の取り外しで activeControl が再解決される前に、同じ更新内の初押下も記録する。
        void RememberArrowDevice(InputAction.CallbackContext context)
        {
            lastArrowDevice = context.control.device as Keyboard;
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            // Windows の Pico はつまみだけが外れ、共通 Keyboard には矢印が残ることがある。
            // 他の Action や Keyboard 自体はリセットせず、Fire で最後に使った方向だけを保留する。
            if (usePico && reportedKnobDevices.Contains(device) &&
                (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected) &&
                lastArrowDevice != null && lastArrowDevice.added)
            {
                disconnectedArrows = lastArrowDevice;
                blockUp = disconnectedArrows.upArrowKey.isPressed;
                blockDown = disconnectedArrows.downArrowKey.isPressed;
                blockLeft = disconnectedArrows.leftArrowKey.isPressed;
                blockRight = disconnectedArrows.rightArrowKey.isPressed;
            }
            // HardReset で書かれた既定の中央は、新しい位置の報告ではない。
            if (change == InputDeviceChange.HardReset ||
                change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
                reportedKnobDevices.Remove(device);
        }

        void OnEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;
            if (ContainsKnobValue(eventPtr, device))
            {
                reportedKnobDevices.Add(device);
                pendingWheel = 0;
            }
        }

        // 方向とつまみは State なので、更新のたびに今の値を読み、変わったときだけ流す。
        // 機器の着脱でActionの状態が組み直されても、今の値から取り直せる。
        void OnAfterUpdate()
        {
            // 更新の途中で受付を止めても、Input System は呼び出しの解除を更新の後まで遅らせるので、この更新では呼ばれる。
            // 止めた後は何も渡さない（止めたことで Action が既定値になった分を、方向の解除やつまみの指定なしとして流さない）。
            if (!enabled) return;

            Publish(potMove.ReadValue<Vector2>(), ref lastPotMove, potMoved);
            Publish(ReadFireMove(), ref lastFireMove, fireMoved);

            // 切断後に届いた差分は、Handler の絶対指定を解除してから渡す。
            wheelTotals.Clear();
            float? position = ReadKnob();
            if (position != lastKnob)
            {
                lastKnob = position;
                knobChanged.OnNext(position);
            }
            var delta = pendingWheel;
            pendingWheel = 0;
            if (!position.HasValue && delta != 0) wheelTurned.OnNext(delta);
        }

        Vector2 ReadFireMove()
        {
            var value = fireMove.ReadValue<Vector2>();
            lastArrowDevice = fireMove.activeControl?.device as Keyboard;
            var keys = disconnectedArrows;
            if (keys == null) return value;
            if (!keys.added)
            {
                disconnectedArrows = null;
                return value;
            }

            // 片方だけ離した斜め入力や、残留した右と新しい左の同時押しにも対応する。
            blockUp &= keys.upArrowKey.isPressed;
            blockDown &= keys.downArrowKey.isPressed;
            blockLeft &= keys.leftArrowKey.isPressed;
            blockRight &= keys.rightArrowKey.isPressed;
            if (!(blockUp || blockDown || blockLeft || blockRight))
            {
                disconnectedArrows = null;
                return value;
            }
            if (fireMove.activeControl != null && lastArrowDevice != keys) return value;
            int x = (keys.rightArrowKey.isPressed && !blockRight ? 1 : 0)
                  - (keys.leftArrowKey.isPressed && !blockLeft ? 1 : 0);
            int y = (keys.upArrowKey.isPressed && !blockUp ? 1 : 0)
                  - (keys.downArrowKey.isPressed && !blockDown ? 1 : 0);
            return new Vector2(x, y).normalized;
        }

        float? ReadKnob()
        {
            foreach (var control in knob.controls)
            {
                if (!reportedKnobDevices.Contains(control.device)) continue;
                if (!usePico) return knob.ReadValue<float>();
                if (control is AxisControl axis) return PicoKnob.Read(axis);
            }
            return null;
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
