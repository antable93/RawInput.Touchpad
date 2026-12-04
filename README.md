# RawInput Touchpad

Sample to capture inputs from Precision Touchpad by [Raw Input](https://docs.microsoft.com/en-us/windows/win32/inputdev/raw-input) API. This is C# implementation which basically follows C++ function of [TouchpadGestures Advanced][1] by @kamektx to parse inputs from Touchpad including each contact point. Also, [RawInput.Sharp][2] by @mfakane is well sophisticated C# implementation and great help to understand this API. Many thanks!

- [kamektx/TouchpadGestures_Advanced][1]
- [mfakane/rawinput-sharp][2]

## Requirements

- .NET 10.0

## Example

When five fingers are touching the touchpad of Surface Pro 4 Type Cover, five contacts appear with each coordinates.
The display shows "Fingers Released" after no reported contacts have their tip switch set for 0.5 seconds; a new touch during that interval cancels the release.
Whenever this message appears, including while another app is focused, the app sends a 500 ms press of the physical `` ` `` / ~ key (scan code 0x29, without adding Shift) to the foreground application. The character depends on the active keyboard layout and modifiers. If that key is already held, the app reports an error instead of releasing the existing press.
The release is suppressed if any mouse button has been held for more than one second at the time the fingers are released, including a long press completed during the touch gesture. A new touch starts a new gesture.
The mouse-down timer shows the longest current button hold and resets when all buttons are released.
Reports split across multiple HID packets are assembled into complete frames before updating the display.
While the application is running, one finger held stationary for one second presses and holds the left mouse button; lifting the finger releases it. Movement within 0.5% of each touchpad's reported coordinate range is treated as jitter. The gesture is canceled by additional fingers, input errors, or device removal. It will not start if the left mouse button is already down; if that button is pressed during the gesture, its physical release ends the drag.
Touchpad reports are received globally while the application is running.
The window stays on top without taking focus. The clipboard log retains approximately 10,000 recent entries.
While the application is running, a low-level mouse hook applies an 8x multiplier to cursor movement for physical mouse and touchpad input across the desktop. It does not change the Windows pointer-speed setting, and injected mouse input is left unchanged.

Run the frame-assembly regression tests with `dotnet run --project Source\RawInput.Touchpad.Tests\RawInput.Touchpad.Tests.csproj`.

![Screenshot](Images/Screenshot.png)

## License

- MIT License

[1]: https://github.com/kamektx/TouchpadGestures_Advanced
[2]: https://github.com/mfakane/rawinput-sharp