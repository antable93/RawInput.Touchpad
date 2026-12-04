using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace RawInput.Touchpad
{
	internal static class NativeInput
	{
		private const uint INPUT_MOUSE = 0;
		private const uint INPUT_KEYBOARD = 1;
		private static readonly UIntPtr MouseInputTag = (UIntPtr)0x5249544D;
		private const uint KEYEVENTF_KEYUP = 0x0002;
		private const uint KEYEVENTF_SCANCODE = 0x0008;
		private const ushort GraveScanCode = 0x29;

		public static UIntPtr MouseExtraInfoTag => MouseInputTag;

		[StructLayout(LayoutKind.Sequential)]
		private struct INPUT
		{
			public uint Type;
			public InputUnion Data;
		}

		[StructLayout(LayoutKind.Explicit)]
		private struct InputUnion
		{
			[FieldOffset(0)]
			public MOUSEINPUT Mouse;
			[FieldOffset(0)]
			public KEYBDINPUT Keyboard;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MOUSEINPUT
		{
			public int Dx;
			public int Dy;
			public uint MouseData;
			public uint Flags;
			public uint Time;
			public UIntPtr ExtraInfo;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct KEYBDINPUT
		{
			public ushort VirtualKey;
			public ushort ScanCode;
			public uint Flags;
			public uint Time;
			public UIntPtr ExtraInfo;
		}

		[DllImport("user32.dll", SetLastError = true)]
		private static extern uint SendInput(uint count, INPUT[] inputs, int inputSize);

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);

		[DllImport("user32.dll")]
		private static extern IntPtr GetKeyboardLayout(uint threadId);

		[DllImport("user32.dll")]
		private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr keyboardLayout);

		[DllImport("user32.dll")]
		private static extern short GetAsyncKeyState(int key);

		public static bool SendMouse(int dx, int dy, uint flags)
		{
			var input = new INPUT
			{
				Type = INPUT_MOUSE,
				Data = new InputUnion
				{
					Mouse = new MOUSEINPUT
					{
						Dx = dx,
						Dy = dy,
						Flags = flags,
						ExtraInfo = MouseInputTag
					}
				}
			};
			return SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>()) == 1;
		}

		public static void SetGraveKey(bool down)
		{
			if (down)
			{
				uint thread = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
				uint virtualKey = MapVirtualKeyEx(GraveScanCode, 3, GetKeyboardLayout(thread));
				if (virtualKey == 0)
					throw new InvalidOperationException("The grave key cannot be mapped in the active keyboard layout.");
				if ((GetAsyncKeyState((int)virtualKey) & 0x8000) != 0)
					throw new InvalidOperationException("The grave key is already held.");
			}

			var input = new INPUT
			{
				Type = INPUT_KEYBOARD,
				Data = new InputUnion
				{
					Keyboard = new KEYBDINPUT
					{
						ScanCode = GraveScanCode,
						Flags = KEYEVENTF_SCANCODE | (down ? 0u : KEYEVENTF_KEYUP)
					}
				}
			};
			if (SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>()) != 1)
				throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to send keyboard input; Windows may have blocked it.");
		}
	}
}
