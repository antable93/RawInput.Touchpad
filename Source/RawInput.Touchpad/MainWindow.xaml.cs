using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RawInput.Touchpad
{
	public partial class MainWindow : Window
	{
		private const int GWL_EXSTYLE = -20;
		private const int WS_EX_NOACTIVATE = 0x08000000;
		private const int MaxLogEntries = 10000;

		[DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
		private static extern int GetWindowLong(IntPtr window, int index);

		[DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
		private static extern int SetWindowLong(IntPtr window, int index, int value);

		public bool TouchpadExists
		{
			get { return (bool)GetValue(TouchpadExistsProperty); }
			set { SetValue(TouchpadExistsProperty, value); }
		}
		public static readonly DependencyProperty TouchpadExistsProperty =
			DependencyProperty.Register("TouchpadExists", typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

		public string TouchpadContacts
		{
			get { return (string)GetValue(TouchpadContactsProperty); }
			set { SetValue(TouchpadContactsProperty, value); }
		}
		public static readonly DependencyProperty TouchpadContactsProperty =
			DependencyProperty.Register("TouchpadContacts", typeof(string), typeof(MainWindow), new PropertyMetadata(null));

		public string MouseDownDuration
		{
			get { return (string)GetValue(MouseDownDurationProperty); }
			set { SetValue(MouseDownDurationProperty, value); }
		}
		public static readonly DependencyProperty MouseDownDurationProperty =
			DependencyProperty.Register("MouseDownDuration", typeof(string), typeof(MainWindow), new PropertyMetadata("0.00 s"));

		public MainWindow()
		{
			InitializeComponent();
			_releaseTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
			_releaseTimer.Tick += ReleaseTimer_Tick;
			_mouseDownTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
			{
				Interval = TimeSpan.FromMilliseconds(50)
			};
			_mouseDownTimer.Tick += MouseDownTimer_Tick;
			_stationaryTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
			{
				Interval = TimeSpan.FromMilliseconds(50)
			};
			_stationaryTimer.Tick += StationaryTimer_Tick;
			_keyTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher);
			_keyTimer.Tick += KeyTimer_Tick;
			_keyPresses = new KeyPressSequencer(NativeInput.SetGraveKey, ScheduleKeyRelease,
				() => _releaseClock.Elapsed);
		}

		private HwndSource _targetSource;
		private readonly List<string> _log = new();
		private readonly TouchpadFrameAssembler _frameAssembler = new();
		private readonly TouchpadReleaseDebouncer _releaseDebouncer = new();
		private readonly MouseButtonHoldTracker _mouseButtons = new();
		private readonly StationaryTouchGesture _stationaryTouch = new();
		private readonly Stopwatch _releaseClock = Stopwatch.StartNew();
		private readonly DispatcherTimer _releaseTimer;
		private readonly DispatcherTimer _mouseDownTimer;
		private readonly DispatcherTimer _stationaryTimer;
		private readonly DispatcherTimer _keyTimer;
		private readonly KeyPressSequencer _keyPresses;
		private bool _touchActive;
		private bool _physicalLeftDown;
		private bool _syntheticLeftDown;
		private bool _stationaryFeatureFailed;
		private bool _reportedMissingTouchpadRanges;
		private bool _keyboardFailed;
		private bool _logTruncated;
		private MouseSpeedHook _mouseSpeedHook;

		protected override void OnSourceInitialized(EventArgs e)
		{
			base.OnSourceInitialized(e);

			_targetSource = PresentationSource.FromVisual(this) as HwndSource;
			if (_targetSource == null)
				throw new InvalidOperationException("Unable to initialize the application window.");
			int style = GetWindowLong(_targetSource.Handle, GWL_EXSTYLE);
			int error = Marshal.GetLastWin32Error();
			if (style == 0 && error != 0)
				throw new Win32Exception(error, "Unable to read the window's extended style.");
			int previousStyle = SetWindowLong(_targetSource.Handle, GWL_EXSTYLE, style | WS_EX_NOACTIVATE);
			error = Marshal.GetLastWin32Error();
			if (previousStyle == 0 && error != 0)
				throw new Win32Exception(error, "Unable to set the window to non-activating.");
			_targetSource.AddHook(WndProc);

			try
			{
				_physicalLeftDown = MouseSpeedHook.LeftButtonDown;
				_mouseSpeedHook = new MouseSpeedHook(OnMouseSpeedHookFailure, OnMouseButton, OnPhysicalLeftButton);
				Title += $" - Global mouse speed {MouseSpeedHook.MovementMultiplier}x";
				_log.Add($"Global mouse movement multiplied by {MouseSpeedHook.MovementMultiplier} while this app is running.");
			}
			catch (Win32Exception exception)
			{
				_stationaryFeatureFailed = true;
				MouseDownDuration = "Unavailable";
				TouchpadContacts = $"Unable to enable global mouse speed: {exception.Message}";
				_log.Add(TouchpadContacts);
				MessageBox.Show(this, TouchpadContacts, Title, MessageBoxButton.OK, MessageBoxImage.Error);
			}

			TouchpadExists = TouchpadHelper.Exists();

			_log.Add($"Precision touchpad exists: {TouchpadExists}");

			var success = TouchpadHelper.RegisterInput(_targetSource.Handle);
			_log.Add($"Precision touchpad registered: {success}");
			if (!success)
			{
				_stationaryFeatureFailed = true;
				string message = $"Unable to register global touchpad input: {new Win32Exception(Marshal.GetLastWin32Error()).Message}";
				_log.Add(message);
				MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
			}
		}

		protected override void OnClosed(EventArgs e)
		{
			_releaseTimer.Stop();
			_mouseDownTimer.Stop();
			_stationaryTimer.Stop();
			_keyTimer.Stop();
			try
			{
				_keyPresses.Stop();
			}
			catch (Win32Exception exception)
			{
				ReportKeyboardFailure(exception);
			}
			_stationaryTouch.Reset();
			ReleaseSyntheticButton();
			_mouseSpeedHook?.Dispose();
			base.OnClosed(e);
		}

		private void StationaryTimer_Tick(object sender, EventArgs e)
		{
			if (_stationaryFeatureFailed)
			{
				_stationaryTimer.Stop();
				return;
			}
			if (!_stationaryTouch.ShouldPress(_releaseClock.Elapsed))
				return;

			_stationaryTimer.Stop();
			_stationaryTouch.MarkTriggered();
			if (_physicalLeftDown || MouseSpeedHook.LeftButtonDown || _syntheticLeftDown)
				return;

			try
			{
				MouseSpeedHook.SetLeftButton(true);
				_syntheticLeftDown = true;
			}
			catch (Win32Exception exception)
			{
				ReportStationaryFailure("press", exception);
			}
		}

		private void ReleaseSyntheticButton()
		{
			if (!_syntheticLeftDown || _physicalLeftDown)
				return;

			try
			{
				MouseSpeedHook.SetLeftButton(false);
				_syntheticLeftDown = false;
			}
			catch (Win32Exception exception)
			{
				ReportStationaryFailure("release", exception);
			}
		}

		private void ReportStationaryFailure(string action, Win32Exception exception)
		{
			_stationaryFeatureFailed = true;
			_stationaryTimer.Stop();
			string message = $"Unable to {action} the automatic left mouse button: {exception.Message}";
			_log.Add(message);
			MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
		}

		private void OnPhysicalLeftButton(bool down)
		{
			Dispatcher.BeginInvoke(new Action(() =>
			{
				_physicalLeftDown = down;
				if (!down && _syntheticLeftDown)
				{
					_syntheticLeftDown = false;
					_stationaryTouch.MarkTriggered();
				}
			}));
		}

		private void UpdateStationaryTouch(IntPtr device, TouchpadContact[] contacts, double xTolerance, double yTolerance)
		{
			if (_stationaryFeatureFailed)
				return;

			if (_stationaryTouch.Update(device, contacts, xTolerance, yTolerance, _releaseClock.Elapsed))
				ReleaseSyntheticButton();
			if (_stationaryTouch.Waiting)
				_stationaryTimer.Start();
			else
				_stationaryTimer.Stop();

			if ((xTolerance <= 0 || yTolerance <= 0) && !_reportedMissingTouchpadRanges)
			{
				_reportedMissingTouchpadRanges = true;
				string message = "Automatic mouse press unavailable: touchpad coordinate ranges are missing.";
				_log.Add(message);
				MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
			}
		}

		private void ReleaseTimer_Tick(object sender, EventArgs e)
		{
			_releaseTimer.Stop();
			if (_releaseDebouncer.Complete(_releaseClock.Elapsed))
			{
				ShowFingerReleased();
				return;
			}

			var remaining = _releaseDebouncer.Remaining(_releaseClock.Elapsed);
			if (remaining.HasValue)
			{
				_releaseTimer.Interval = remaining.Value > TimeSpan.Zero ? remaining.Value : TimeSpan.FromMilliseconds(1);
				_releaseTimer.Start();
			}
		}

		private void ShowContacts(string message)
		{
			TouchpadContacts = message;
			if (_log.Count + 2 > MaxLogEntries)
			{
				_log.RemoveRange(0, Math.Min(1000, _log.Count));
				_logTruncated = true;
			}
			_log.Add("---");
			_log.Add(message);
		}

		private void ShowFingerReleased()
		{
			ShowContacts("Fingers Released");
			if (_keyboardFailed)
				return;

			try
			{
				_keyPresses.Request();
			}
			catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException)
			{
				ReportKeyboardFailure(exception);
			}
		}

		private void ScheduleKeyRelease(TimeSpan delay)
		{
			_keyTimer.Interval = delay < TimeSpan.FromMilliseconds(1) ? TimeSpan.FromMilliseconds(1) : delay;
			_keyTimer.Start();
		}

		private void KeyTimer_Tick(object sender, EventArgs e)
		{
			_keyTimer.Stop();
			try
			{
				_keyPresses.TimerElapsed();
			}
			catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException)
			{
				ReportKeyboardFailure(exception);
			}
		}

		private void ReportKeyboardFailure(Exception exception)
		{
			_keyboardFailed = _keyPresses.IsHeld;
			_keyTimer.Stop();
			if (!_keyboardFailed)
				_keyPresses.Stop();
			string message = $"Unable to emulate the grave key: {exception.Message}" +
				(_keyboardFailed ? " The key may remain down; release it manually and close the app." : "");
			_log.Add(message);
			MessageBox.Show(this, message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
		}

		private void OnMouseButton(int button, bool isDown)
		{
			var now = _releaseClock.Elapsed;
			Dispatcher.BeginInvoke(new Action(() =>
			{
				if (isDown)
					_mouseButtons.ButtonDown(button, now);
				else
					_mouseButtons.ButtonUp(button, now);

				UpdateMouseDownDuration(now);
			}));
		}

		private void MouseDownTimer_Tick(object sender, EventArgs e) =>
			UpdateMouseDownDuration(_releaseClock.Elapsed);

		private void UpdateMouseDownDuration(TimeSpan now)
		{
			var duration = _mouseButtons.LongestHold(now);
			MouseDownDuration = $"{(duration ?? TimeSpan.Zero).TotalSeconds:F2} s";
			if (duration.HasValue)
				_mouseDownTimer.Start();
			else
				_mouseDownTimer.Stop();
		}

		private void OnMouseSpeedHookFailure(int errorCode)
		{
			Dispatcher.BeginInvoke(new Action(() =>
			{
				_mouseSpeedHook?.Dispose();
				_mouseSpeedHook = null;
				_mouseDownTimer.Stop();
				MouseDownDuration = "Unavailable";
				_stationaryFeatureFailed = true;
				_stationaryTimer.Stop();
				_stationaryTouch.Reset();
				ReleaseSyntheticButton();
				string message = new Win32Exception(errorCode).Message;
				_log.Add($"Unable to multiply global mouse movement: {message}");
				MessageBox.Show(this, $"Unable to multiply global mouse movement: {message}",
					Title, MessageBoxButton.OK, MessageBoxImage.Error);
			}));
		}

		private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
		{
			switch (msg)
			{
				case TouchpadHelper.WM_INPUT_DEVICE_CHANGE:
					if (wParam.ToInt32() == TouchpadHelper.GIDC_REMOVAL)
					{
						_frameAssembler.Reset(lParam);
						if (_stationaryTouch.RemoveDevice(lParam))
							ReleaseSyntheticButton();
						if (!_stationaryTouch.Waiting)
							_stationaryTimer.Stop();
					}
					break;
				case TouchpadHelper.WM_INPUT:
					var frames = TouchpadHelper.ParseInput(lParam, _frameAssembler,
						out var device, out var xTolerance, out var yTolerance);
					if (frames == null)
					{
						_frameAssembler.Clear();
						_stationaryTimer.Stop();
						_stationaryTouch.Reset();
						ReleaseSyntheticButton();
						_releaseTimer.Stop();
						_releaseDebouncer.Reset();
						_mouseButtons.StartGesture();
						_touchActive = false;
						ShowContacts("Unable to read touchpad contacts");
						break;
					}
					foreach (var contacts in frames)
					{
						UpdateStationaryTouch(device, contacts, xTolerance, yTolerance);
						if (contacts.Length == 0)
						{
							_touchActive = false;
							var now = _releaseClock.Elapsed;
							if (_releaseDebouncer.Release(now, _mouseButtons.HasLongPress(now)))
							{
								_releaseTimer.Interval = TouchpadReleaseDebouncer.Delay;
								_releaseTimer.Start();
							}
						}
						else
						{
							if (_releaseDebouncer.Complete(_releaseClock.Elapsed))
								ShowFingerReleased();
							_releaseTimer.Stop();
							_releaseDebouncer.Touch();
							if (!_touchActive)
							{
								_mouseButtons.StartGesture();
								_touchActive = true;
							}
							ShowContacts("Fingers Touching" + Environment.NewLine +
								string.Join(Environment.NewLine, contacts.Select(x => x.ToString())));
						}
					}
					break;
			}
			return IntPtr.Zero;
		}

		private void Copy_Click(object sender, RoutedEventArgs e)
		{
			var entries = _logTruncated ? new[] { "Earlier log entries omitted." }.Concat(_log) : _log;
			Clipboard.SetText(string.Join(Environment.NewLine, entries));
		}
	}
}