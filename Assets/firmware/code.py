"""Four keyboard arrows and an absolute USB joystick X axis."""
import time

import analogio
import board
import digitalio
import pwmio
import supervisor
import usb_hid
from adafruit_hid import find_device
from adafruit_hid.keycode import Keycode

# GP26 measured at the two stops on this Pico, with a small noise margin.
ADC_MIN = 320
ADC_MAX = 65152
AXIS_MAX = 4095
HYSTERESIS = 4
REVERSE = False


def heat_position(raw):
    span = ADC_MAX - ADC_MIN
    offset = min(span, max(0, raw - ADC_MIN))
    position = (offset * AXIS_MAX + span // 2) // span
    return AXIS_MAX - position if REVERSE else position


buttons = []
for pin, key in (
    (board.GP2, Keycode.UP_ARROW),
    (board.GP3, Keycode.DOWN_ARROW),
    (board.GP4, Keycode.LEFT_ARROW),
    (board.GP5, Keycode.RIGHT_ARROW),
):
    button = digitalio.DigitalInOut(pin)
    button.switch_to_input(pull=digitalio.Pull.UP)
    buttons.append((button, key))

knob = analogio.AnalogIn(board.GP26)
led = pwmio.PWMOut(board.LED, frequency=1000, duty_cycle=0)
keyboard = find_device(usb_hid.devices, usage_page=1, usage=6)
joystick = None
for device in usb_hid.devices:
    if device.usage_page == 1 and device.usage == 4:
        joystick = device
        break
if joystick is None:
    print("Joystick missing: install boot.py and reconnect USB.")

# CircuitPython adds the report ID. Y stays at 2048, button 1 stays up.
report = bytearray((0, 0, 0, 8, 0))
previous = [False] * len(buttons)
pressed = [False] * len(buttons)
# Standard keyboard report: modifiers, reserved, then six key slots.
key_report = bytearray(8)
keys_pending = True
filtered = None
position = None
last_sent = None
next_refresh = 0
next_log = 0
try:
    while True:
        now = time.monotonic()
        for i, (button, _) in enumerate(buttons):
            # Active low. Require two matching readings per switch.
            current = not button.value
            if current == previous[i] and current != pressed[i]:
                pressed[i] = current
                keys_pending = True
            previous[i] = current

        if not supervisor.runtime.usb_connected:
            keys_pending = True
        elif keys_pending:
            # Always retry the latest debounced state, including all keys up.
            for i, (_, key) in enumerate(buttons):
                key_report[2 + i] = key if pressed[i] else 0
            try:
                keyboard.send_report(key_report)
                keys_pending = False
            except OSError:
                keys_pending = True

        raw = (knob.value + knob.value + knob.value + knob.value) // 4
        # Start at the actual position, including on a stationary reconnect.
        if filtered is None or raw <= ADC_MIN or raw >= ADC_MAX:
            filtered = raw
        else:
            filtered = (3 * filtered + raw + 2) // 4
        target = heat_position(filtered)
        if position is None or target in (0, AXIS_MAX) or abs(target - position) > HYSTERESIS:
            position = target

        led.duty_cycle = 65535 if any(pressed) else raw * raw // 65535
        if not supervisor.runtime.usb_connected:
            last_sent = None
        elif joystick is not None and (position != last_sent or now >= next_refresh):
            # Refresh even while stationary so a newly opened reader gets X.
            report[0] = position & 0xFF
            report[1] = position >> 8
            try:
                joystick.send_report(report)
                last_sent = position
                next_refresh = now + 0.1
            except OSError:
                last_sent = None

        if supervisor.runtime.serial_connected and now >= next_log:
            print("GP26={}  X={}  HID={}  buttons={}".format(
                raw, position, last_sent, pressed))
            next_log = now + 0.2
        time.sleep(0.01)
finally:
    led.duty_cycle = 0
    try:
        keyboard.send_report(bytes(8))
    except OSError:
        pass  # USB may already be disconnected during shutdown.
