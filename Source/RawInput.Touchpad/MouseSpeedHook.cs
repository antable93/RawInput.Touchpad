using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace RawInput.Touchpad
{
	internal sealed class MouseSpeedHook : IDisposable
	{
		public const int MovementMultiplier = 8;
		private const int WH_MOUSE_LL = 14;
		private const int WM_MOUSEMOVE = 0x0200;
		private const int WM_LBUTTONDOWN = 0x0201;
		private const int WM_LBUTTONUP = 0x0202;
		private const int WM_RBUTTONDOWN = 0x0204;
		private const int WM_RBUTTONUP = 0x0205;
		private const int WM_MBUTTONDOWN = 0x0207;
		private const int WM_MBUTTONUP = 0x0208;
		private const int WM_XBUTTONDOWN = 0x020B;
		private const int WM_XBUTTONUP = 0x020C;
		private const uint LLMHF_INJECTED = 0x00000001;
		private const uint LLMHF_LOWER_IL_INJECTED = 0x00000002;
		private const uint MOUSEEVENTF_MOVE = 0x0001;
		private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
		private const uint MOUSEEVENTF_LEFTUP = 0x0004;
		private const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
		private const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
		private const int SM_XVIRTUALSCREEN = 76;
		private const int SM_YVIRTUALSCREEN = 77;
		private const int SM_CXVIRTUALSCREEN = 78;
		private const int SM_CYVIRTUALSCREEN = 79;
		private const int WM_QUIT = 0x0012;

		private readonly LowLevelMouseProc _callback;
		private readonly Action<int> _reportInputFailure;
		private readonly Action<int, bool> _onButton;
		private readonly Action<bool> _onPhysicalLeftButton;
		private readonly ManualResetEventSlim _started = new();
		private Thread _hookThread;
		private Exception _startupException;
		private IntPtr _hook;
		private uint _hookThreadId;
		private int _shutdownError;
		private POINT _lastPosition;
		private int _reportedInputFailure;

		private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

		[StructLayout(LayoutKind.Sequential)]
		private struct POINT
		{
			public int X;
			public int Y;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MSG
		{
			public IntPtr Window;
			public uint Message;
			public UIntPtr WParam;
			public IntPtr LParam;
			public uint Time;
			public POINT Point;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct MSLLHOOKSTRUCT
		{
			public POINT Point;
			public uint MouseData;
			public uint Flags;
			public uint Time;
			public UIntPtr ExtraInfo;
		}

		[DllImport("user32.dll", SetLastError = true)]
		private static extern IntPtr SetWindowsHookEx(
			int idHook, LowLevelMouseProc callback, IntPtr moduleHandle, uint threadId);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool UnhookWindowsHookEx(IntPtr hook);

		[DllImport("user32.dll")]
		private static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetCursorPos(out POINT point);

		[DllImport("user32.dll")]
		private static extern int GetSystemMetrics(int index);

		[DllImport("user32.dll")]
		private static extern short GetAsyncKeyState(int key);

		[DllImport("kernel32.dll")]
		private static extern uint GetCurrentThreadId();

		[DllImport("user32.dll")]
		private static extern int GetMessageW(out MSG message, IntPtr window, uint minimumMessage,
			uint maximumMessage);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool PeekMessageW(out MSG message, IntPtr window, uint minimumMessage,
			uint maximumMessage, uint removeMessage);

		[DllImport("user32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool PostThreadMessageW(uint threadId, uint message, UIntPtr wParam,
			IntPtr lParam);

		public static bool LeftButtonDown => (GetAsyncKeyState(0x01) & 0x8000) != 0;

		public static void SetLeftButton(bool down)
		{
			if (!NativeInput.SendMouse(0, 0, down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP))
				throw new Win32Exception(Marshal.GetLastWin32Error());
		}

		public MouseSpeedHook(Action<int> reportInputFailure, Action<int, bool> onButton,
			Action<bool> onPhysicalLeftButton)
		{
			_reportInputFailure = reportInputFailure;
			_onButton = onButton;
			_onPhysicalLeftButton = onPhysicalLeftButton;
			_callback = HookCallback;
			_hookThread = new Thread(RunMessageLoop)
			{
				IsBackground = true,
				Name = "Global mouse hook"
			};
			_hookThread.Start();
			_started.Wait();

			if (_startupException != null)
			{
				_hookThread.Join();
				ExceptionDispatchInfo.Capture(_startupException).Throw();
			}
		}

		private void RunMessageLoop()
		{
			try
			{
				if (!GetCursorPos(out _lastPosition))
					throw new Win32Exception(Marshal.GetLastWin32Error());

				_hookThreadId = GetCurrentThreadId();
				_hook = SetWindowsHookEx(WH_MOUSE_LL, _callback, IntPtr.Zero, 0);
				if (_hook == IntPtr.Zero)
					throw new Win32Exception(Marshal.GetLastWin32Error());

				PeekMessageW(out _, IntPtr.Zero, 0, 0, 0);
				_started.Set();

				int result;
				while ((result = GetMessageW(out _, IntPtr.Zero, 0, 0)) != 0)
				{
					if (result == -1)
					{
						_reportInputFailure(Marshal.GetLastWin32Error());
						return;
					}
				}
			}
			catch (Exception exception)
			{
				_startupException = exception;
			}
			finally
			{
				_started.Set();
				if (_hook != IntPtr.Zero)
				{
					IntPtr hook = _hook;
					_hook = IntPtr.Zero;
					if (!UnhookWindowsHookEx(hook))
						_shutdownError = Marshal.GetLastWin32Error();
				}
			}
		}

		private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
		{
			if (nCode < 0)
				return CallNextHookEx(_hook, nCode, wParam, lParam);

			var mouse = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
			bool injected =
				(mouse.Flags & (LLMHF_INJECTED | LLMHF_LOWER_IL_INJECTED)) != 0 ||
				mouse.ExtraInfo == NativeInput.MouseExtraInfoTag;
			if (!injected && wParam.ToInt32() == WM_LBUTTONDOWN)
				_onPhysicalLeftButton(true);
			else if (!injected && wParam.ToInt32() == WM_LBUTTONUP)
				_onPhysicalLeftButton(false);
			switch (wParam.ToInt32())
			{
				case WM_LBUTTONDOWN: _onButton(1, true); break;
				case WM_LBUTTONUP: _onButton(1, false); break;
				case WM_RBUTTONDOWN: _onButton(2, true); break;
				case WM_RBUTTONUP: _onButton(2, false); break;
				case WM_MBUTTONDOWN: _onButton(3, true); break;
				case WM_MBUTTONUP: _onButton(3, false); break;
				case WM_XBUTTONDOWN: _onButton(3 + (int)(mouse.MouseData >> 16), true); break;
				case WM_XBUTTONUP: _onButton(3 + (int)(mouse.MouseData >> 16), false); break;
			}
			if (injected)
			{
				_lastPosition = mouse.Point;
				return CallNextHookEx(_hook, nCode, wParam, lParam);
			}

			if (wParam.ToInt32() != WM_MOUSEMOVE)
			{
				_lastPosition = mouse.Point;
				return CallNextHookEx(_hook, nCode, wParam, lParam);
			}

			long deltaX = (long)mouse.Point.X - _lastPosition.X;
			long deltaY = (long)mouse.Point.Y - _lastPosition.Y;
			if (deltaX == 0 && deltaY == 0)
				return CallNextHookEx(_hook, nCode, wParam, lParam);

			long targetX = _lastPosition.X + MovementMultiplier * deltaX;
			long targetY = _lastPosition.Y + MovementMultiplier * deltaY;
			int left = GetSystemMetrics(SM_XVIRTUALSCREEN);
			int top = GetSystemMetrics(SM_YVIRTUALSCREEN);
			int width = GetSystemMetrics(SM_CXVIRTUALSCREEN);
			int height = GetSystemMetrics(SM_CYVIRTUALSCREEN);
			if (width <= 0 || height <= 0)
			{
				_lastPosition = mouse.Point;
				return CallNextHookEx(_hook, nCode, wParam, lParam);
			}

			targetX = Math.Max(left, Math.Min((long)left + width - 1, targetX));
			targetY = Math.Max(top, Math.Min((long)top + height - 1, targetY));
			if (NativeInput.SendMouse(Normalize((int)targetX, left, width),
				Normalize((int)targetY, top, height),
				MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK))
			{
				_lastPosition = new POINT { X = (int)targetX, Y = (int)targetY };
				return new IntPtr(1);
			}

			_lastPosition = mouse.Point;
			if (Interlocked.Exchange(ref _reportedInputFailure, 1) == 0)
				_reportInputFailure(Marshal.GetLastWin32Error());
			return CallNextHookEx(_hook, nCode, wParam, lParam);
		}

		private static int Normalize(int coordinate, int origin, int extent) =>
			extent <= 1 ? 0 : (int)((((long)coordinate - origin) * 65535) / (extent - 1));

		public void Dispose()
		{
			Thread hookThread = Interlocked.Exchange(ref _hookThread, null);
			if (hookThread == null)
				return;

			bool posted = PostThreadMessageW(_hookThreadId, WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
			int postError = posted ? 0 : Marshal.GetLastWin32Error();
			hookThread.Join();
			_started.Dispose();
			if (postError != 0)
				throw new Win32Exception(postError);
			if (_shutdownError != 0)
				throw new Win32Exception(_shutdownError);
		}
	}
}
