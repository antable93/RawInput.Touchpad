using System;

namespace RawInput.Touchpad
{
	internal sealed class KeyPressSequencer
	{
		private static readonly TimeSpan HoldDuration = TimeSpan.FromMilliseconds(500);
		private readonly Action<bool> _setKey;
		private readonly Action<TimeSpan> _schedule;
		private readonly Func<TimeSpan> _now;
		private int _pending;
		private bool _held;
		private TimeSpan _pressedAt;
		public bool IsHeld => _held;

		public KeyPressSequencer(Action<bool> setKey, Action<TimeSpan> schedule, Func<TimeSpan> now)
		{
			_setKey = setKey;
			_schedule = schedule;
			_now = now;
		}

		public void Request()
		{
			if (_held)
				_pending++;
			else
				Start();
		}

		private void Start()
		{
			_setKey(true);
			_held = true;
			_pressedAt = _now();
			_schedule(HoldDuration);
		}

		public void TimerElapsed()
		{
			if (!_held)
				return;

			var remaining = HoldDuration - (_now() - _pressedAt);
			if (remaining > TimeSpan.Zero)
			{
				_schedule(remaining);
				return;
			}

			_setKey(false);
			_held = false;
			if (_pending > 0)
			{
				_pending--;
				Start();
			}
		}

		public void Stop()
		{
			_pending = 0;
			if (_held)
			{
				_setKey(false);
				_held = false;
			}
		}
	}
}
