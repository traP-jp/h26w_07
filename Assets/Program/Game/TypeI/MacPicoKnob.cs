#if UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace Hackathon26Win07.Game.TypeI
{
    // macOS では Keyboard が先頭の複合 HID として届く。最長の報告は9バイト。
    [StructLayout(LayoutKind.Explicit, Size = 9)]
    internal struct MacPicoState : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('H', 'I', 'D');

        [FieldOffset(0), InputControl(layout = "Integer", format = "BYTE")]
        public byte reportId;

        [FieldOffset(1), InputControl(layout = "Axis", format = "USHT")]
        public ushort knob;
    }

    [InputControlLayout(stateType = typeof(MacPicoState), displayName = "Pico Heat Knob")]
    internal sealed class MacPicoKnob : InputDevice, IInputStateCallbackReceiver
    {
        IntegerControl reportId;
        AxisControl knob;
        internal float Position { get; private set; }

#if UNITY_EDITOR_OSX
        [UnityEditor.InitializeOnLoadMethod]
#endif
        internal static void Register()
        {
            if (InputSystem.LoadLayout(nameof(MacPicoKnob)) != null) return;
            InputSystem.RegisterLayout<MacPicoKnob>(matches: new InputDeviceMatcher()
                .WithInterface("HID").WithManufacturer("Raspberry Pi").WithProduct("Pico")
                .WithCapability("vendorId", 0x239a).WithCapability("productId", 0x80f4)
                .WithCapability("usagePage", 1).WithCapability("usage", 6)
                .WithCapability("inputReportSize", 9));
        }

        protected override void FinishSetup()
        {
            base.FinishSetup();
            reportId = GetChildControl<IntegerControl>("reportId");
            knob = GetChildControl<AxisControl>("knob");
            // USHT の 0〜65535 を実機の 0〜4095 に合わせて正規化する。
            knob.scale = true;
            knob.scaleFactor = ushort.MaxValue / 4095f;
        }

        // onEvent は OnStateEvent より先に呼ばれる。履歴・View・機器状態で同じ判定を使う。
        internal bool TryReadPosition(InputEventPtr input, out float position)
        {
            position = 0;
            return input.IsA<StateEvent>() && reportId.ReadValueFromEvent(input, out int id) &&
                id == 4 && knob.ReadValueFromEvent(input, out position);
        }

        void IInputStateCallbackReceiver.OnStateEvent(InputEventPtr input)
        {
            if (!TryReadPosition(input, out float position)) return;
            // 再接続直後は軸のキャッシュに切断前の値が残るため、報告から直接読む。
            Position = Mathf.Clamp01(position);
            InputState.Change(this, input);
        }

        void IInputStateCallbackReceiver.OnNextUpdate() { }

        bool IInputStateCallbackReceiver.GetStateOffsetForEvent(InputControl control,
            InputEventPtr input, ref uint offset) => false;
    }
}
#endif
