"""Pico H: keep the keyboard and add a joystick for the heat knob."""
import usb_hid

# Generic Desktop / Joystick. Use ID 4 after the standard IDs 1, 2, 3.
# Two unsigned little-endian axes and one byte for button 1 + padding.
descriptor = bytes((
    0x05, 0x01,        # Generic Desktop
    0x09, 0x04,        # Joystick
    0xA1, 0x01,        # Application
    0x85, 0x04,        # Report ID
    0x09, 0x30,        # X: heat
    0x09, 0x31,        # Y: centered
    0x15, 0x00,        # Logical minimum 0
    0x26, 0xFF, 0x0F,  # Logical maximum 4095
    0x75, 0x10,        # 16 bits per axis
    0x95, 0x02,
    0x81, 0x02,        # Data, Variable, Absolute
    0x05, 0x09,        # Button
    0x09, 0x01,        # Button 1: always released
    0x25, 0x01,
    0x75, 0x01,
    0x95, 0x01,
    0x81, 0x02,
    0x75, 0x07,
    0x95, 0x01,
    0x81, 0x03,        # Constant padding
    0xC0,
))

joystick = usb_hid.Device(
    report_descriptor=descriptor, usage_page=1, usage=4,
    report_ids=(4,), in_report_lengths=(5,), out_report_lengths=(0,),
)
usb_hid.enable((
    joystick, usb_hid.Device.KEYBOARD, usb_hid.Device.MOUSE,
    usb_hid.Device.CONSUMER_CONTROL,
))
