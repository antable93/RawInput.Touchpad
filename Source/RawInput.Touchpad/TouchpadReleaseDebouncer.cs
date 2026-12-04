using System;

namespace RawInput.Touchpad
{
	internal sealed class TouchpadReleaseDebouncer
	{
		public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(500);

		private TimeSpan? _releasedAt;
		private bool _releaseShown;

		public bool Release(TimeSpan now, bool suppress = false)
		{
			if (_releasedAt.HasValue || _releaseShown)
				return false;

			if (suppress)
			{
				_releaseShown = true;
				return false;
			}

			_releasedAt = now;
			return true;
		}

		public void Touch()
		{
			_releasedAt = null;
			_releaseShown = false;
		}

		public TimeSpan? Remaining(TimeSpan now)
		{
			if (!_releasedAt.HasValue)
				return null;
			return Delay - (now - _releasedAt.Value);
		}

		public bool Complete(TimeSpan now)
		{
			var remaining = Remaining(now);
			if (!remaining.HasValue || remaining.Value > TimeSpan.Zero)
				return false;

			_releasedAt = null;
			_releaseShown = true;
			return true;
		}

		public void Reset()
		{
			_releasedAt = null;
			_releaseShown = false;
		}
	}
}
