"""Pico の方向入力を USB 送信の失敗と再接続を含めて検証する。"""

import runpy
import sys
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

CODE = Path(__file__).resolve().parents[2] / "Assets" / "firmware" / "code.py"
UP, DOWN, LEFT, RIGHT = 82, 81, 80, 79


class EndOfInput(Exception):
    pass


def boot_devices():
    class Device(SimpleNamespace):
        KEYBOARD = SimpleNamespace(usage_page=1, usage=6)
        MOUSE = SimpleNamespace(usage_page=1, usage=2)
        CONSUMER_CONTROL = SimpleNamespace(usage_page=12, usage=1)

    devices = []
    hid = SimpleNamespace(Device=Device, enable=devices.extend)
    with patch.dict(sys.modules, {"usb_hid": hid}):
        runpy.run_path(str(CODE.with_name("boot.py")))
    return devices


class FirmwareTests(unittest.TestCase):
    def test_joystick_first_for_macos(self):
        usages = [(d.usage_page, d.usage) for d in boot_devices()]
        self.assertEqual(usages, [(1, 4), (1, 6), (1, 2), (12, 1)])

    def play(self, frames, *, busy=(), disconnected=()):
        """1フレームは10msの走査1回。終了時の全解除は観測から除く。"""
        pins = {pin: SimpleNamespace(switch_to_input=lambda pull: None)
                for pin in range(2, 6)}
        runtime = SimpleNamespace(serial_connected=False)
        reports = []
        frame = 0

        def send(data):
            if frame == len(frames):
                return
            self.assertTrue(runtime.usb_connected)
            self.assertEqual(len(data), 8)
            self.assertEqual(data[:2], bytes(2))
            if frame in busy:
                raise OSError("USB busy")
            reports.append((frame, tuple(filter(None, data[2:]))))

        def sample():
            runtime.usb_connected = frame not in disconnected
            for pin, button in pins.items():
                button.value = pin not in frames[frame]

        def advance(seconds):
            nonlocal frame
            self.assertEqual(seconds, 0.01)
            frame += 1
            if frame == len(frames):
                raise EndOfInput
            sample()

        def find_device(devices, *, usage_page, usage):
            return next(d for d in devices if (d.usage_page, d.usage) == (usage_page, usage))

        devices = boot_devices()
        find_device(devices, usage_page=1, usage=4).send_report = lambda data: None
        find_device(devices, usage_page=1, usage=6).send_report = send
        modules = {
            "board": SimpleNamespace(GP2=2, GP3=3, GP4=4, GP5=5, GP26=26, LED=25),
            "digitalio": SimpleNamespace(DigitalInOut=pins.__getitem__,
                                         Pull=SimpleNamespace(UP=1)),
            "analogio": SimpleNamespace(AnalogIn=lambda pin: SimpleNamespace(value=0)),
            "pwmio": SimpleNamespace(PWMOut=lambda pin, **kwargs: SimpleNamespace()),
            "supervisor": SimpleNamespace(runtime=runtime),
            "usb_hid": SimpleNamespace(devices=devices),
            "adafruit_hid": SimpleNamespace(find_device=find_device),
            "adafruit_hid.keycode": SimpleNamespace(Keycode=SimpleNamespace(
                UP_ARROW=UP, DOWN_ARROW=DOWN, LEFT_ARROW=LEFT, RIGHT_ARROW=RIGHT)),
        }
        sample()
        with patch.dict(sys.modules, modules), patch("time.sleep", advance), \
                self.assertRaises(EndOfInput):
            runpy.run_path(str(CODE))
        return reports

    def test_failed_press_then_release_and_right(self):
        frames = [(2,)] * 2 + [()] * 2 + [(5,)] * 2 + [()] * 20
        self.assertEqual(self.play(frames, busy={1}),
                         [(0, ()), (2, (UP,)), (3, ()), (5, (RIGHT,)), (7, ())])
        self.assertEqual(self.play(frames, busy={1, 2}),
                         [(0, ()), (3, ()), (5, (RIGHT,)), (7, ())])

    def test_failed_release_then_repress_with_neighbor(self):
        frames = [(2,)] * 2 + [()] * 2 + [(2, 5)] * 2 + [(2,)] * 2
        self.assertEqual(self.play(frames, busy={3, 4}),
                         [(0, ()), (1, (UP,)), (5, (UP, RIGHT)), (7, (UP,))])

    def test_release_all_retries_until_success(self):
        frames = [(3, 4)] * 2 + [()] * 6
        self.assertEqual(self.play(frames, busy={3, 4, 5}),
                         [(0, ()), (1, (DOWN, LEFT)), (6, ())])

    def test_debounce_and_diagonal_partial_release(self):
        frames = [(2,), ()] + [(2, 5)] * 3 + [(5,)] * 2 + [()] * 2
        self.assertEqual(self.play(frames),
                         [(0, ()), (3, (UP, RIGHT)), (6, (RIGHT,)), (8, ())])

    def test_reconnect_resends_held_keys_and_releases(self):
        frames = [(5,)] * 4 + [()] * 3
        self.assertEqual(self.play(frames, disconnected={2, 4, 5}),
                         [(0, ()), (1, (RIGHT,)), (3, (RIGHT,)), (6, ())])
