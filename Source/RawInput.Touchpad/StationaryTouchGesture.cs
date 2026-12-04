using System;

namespace RawInput.Touchpad
{
	internal sealed class StationaryTouchGesture
	{
		public static readonly TimeSpan HoldDelay = TimeSpan.FromSeconds(1);
		private IntPtr _device;
		private TouchpadContact _anchor;
		private TimeSpan _stationarySince;
		private bool _tracking;
		private bool _triggered;
		public bool Waiting => _tracking && !_triggered;

		public bool Update(IntPtr device, TouchpadContact[] contacts, double xTolerance, double yTolerance, TimeSpan now)
		{
			if (_tracking && device != _device)
				return false;

			if (contacts.Length != 1 || xTolerance <= 0 || yTolerance <= 0)
				return Reset();

			var contact = contacts[0];
			if (!_tracking || contact.ContactId != _anchor.ContactId)
			{
				bool release = Reset();
				_device = device;
				_anchor = contact;
				_stationarySince = now;
				_tracking = true;
				return release;
			}

			if (!_triggered &&
				(Math.Abs((long)contact.X - _anchor.X) > xTolerance ||
				 Math.Abs((long)contact.Y - _anchor.Y) > yTolerance))
			{
				_anchor = contact;
				_stationarySince = now;
			}
			return false;
		}

		public bool ShouldPress(TimeSpan now) =>
			_tracking && !_triggered && now - _stationarySince >= HoldDelay;

		public void MarkTriggered() => _triggered = true;

		public bool RemoveDevice(IntPtr device) => _tracking && _device == device && Reset();

		public bool Reset()
		{
			bool release = _triggered;
			_tracking = false;
			_triggered = false;
			return release;
		}
	}
}
