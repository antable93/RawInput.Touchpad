using System;
using System.Collections.Generic;
using System.Linq;

namespace RawInput.Touchpad
{
	internal sealed class MouseButtonHoldTracker
	{
		private static readonly TimeSpan LongPressThreshold = TimeSpan.FromSeconds(1);
		private readonly Dictionary<int, TimeSpan> _pressedAt = new();
		private bool _longPress;

		public void ButtonDown(int button, TimeSpan now)
		{
			_pressedAt.TryAdd(button, now);
		}

		public void ButtonUp(int button, TimeSpan now)
		{
			if (_pressedAt.Remove(button, out var pressedAt) && now - pressedAt > LongPressThreshold)
				_longPress = true;
		}

		public bool HasLongPress(TimeSpan now) =>
			_longPress || _pressedAt.Values.Any(pressedAt => now - pressedAt > LongPressThreshold);

		public TimeSpan? LongestHold(TimeSpan now) =>
			_pressedAt.Count == 0 ? null : now - _pressedAt.Values.Min();

		public void StartGesture() => _longPress = false;
	}
}
