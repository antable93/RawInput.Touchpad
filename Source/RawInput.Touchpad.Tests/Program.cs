using System;
using System.Collections.Generic;
using System.Linq;
using RawInput.Touchpad;

static class Program
{
	static void Check(bool condition, string message)
	{
		if (!condition) throw new Exception(message);
	}

	static void Main()
	{
		var batches = TouchpadFrameAssembler.SplitReports(new byte[] { 1, 2, 3, 4, 5, 6 }, 2, 3);
		Check(batches.Count == 3 && batches[0].SequenceEqual(new byte[] { 1, 2 }) &&
			batches[2].SequenceEqual(new byte[] { 5, 6 }), "HID reports must be split at report boundaries");

		var a = new TouchpadFrameAssembler();
		var d1 = new IntPtr(1);
		var d2 = new IntPtr(2);
		var c1 = new TouchpadReportContact(new TouchpadContact(1, 10, 20), true);
		var c2 = new TouchpadReportContact(new TouchpadContact(2, 30, 40), true);
		var up = new TouchpadReportContact(new TouchpadContact(1, 10, 20), false);
		TouchpadContact[] frame;
		Check(!a.Add(d1, 7, 2, new[] { c1 }, out frame), "hybrid first packet must remain pending");
		Check(a.Add(d2, 8, 1, new[] { up }, out frame) && frame.Length == 0, "devices must not share state; lift means release");
		Check(a.Add(d1, 7, 0, new[] { c2, up }, out frame) &&
			frame.Length == 2 && frame[0].ContactId == 1 && frame[1].ContactId == 2,
			"hybrid continuation must complete the original frame and ignore padding");
		Check(a.Add(d1, 9, 0, Array.Empty<TouchpadReportContact>(), out frame) && frame.Length == 0,
			"zero count without a pending frame must release");
		Check(a.Add(d1, 10, 2, new[] { up, c2 }, out frame) &&
			frame.Length == 1 && frame[0].ContactId == 2, "released contacts must not count as touching");

		Check(!a.Add(d1, 11, 2, new[] { c1 }, out frame), "expected incomplete frame");
		try
		{
			a.Add(d1, 12, 0, new[] { c2 }, out frame);
			throw new Exception("mismatched scan time must fail");
		}
		catch (InvalidOperationException) { }
		Check(a.Add(d1, 13, 1, new[] { c2 }, out frame) && frame.Length == 1,
			"assembler must recover after an invalid frame");

		var batchAssembler = new TouchpadFrameAssembler();
		var completed = new List<TouchpadContact[]>();
		foreach (var report in TouchpadFrameAssembler.SplitReports(new byte[] { 1, 2, 3 }, 1, 3))
		{
			bool complete = report[0] switch
			{
				1 => batchAssembler.Add(d1, 20, 2, new[] { c1 }, out frame),
				2 => batchAssembler.Add(d1, 20, 0, new[] { c2 }, out frame),
				3 => batchAssembler.Add(d1, 21, 1, new[] { up }, out frame),
				_ => throw new Exception("Unexpected report")
			};
			if (complete) completed.Add(frame);
		}
		Check(completed.Count == 2 && completed[0].Length == 2 && completed[1].Length == 0,
			"one HID batch must preserve complete frames and release in order");
		try
		{
			TouchpadFrameAssembler.SplitReports(new byte[] { 1, 2, 3 }, 2, 2);
			throw new Exception("invalid batch length must fail");
		}
		catch (InvalidOperationException) { }
		Check(!a.Add(d1, 22, 2, new[] { c1 }, out frame), "expected incomplete frame");
		try
		{
			a.Add(d1, 22, 0, new[] { c1 }, out frame);
			throw new Exception("duplicate contact must fail");
		}
		catch (InvalidOperationException) { }
		Check(!a.Add(d1, 23, 2, new[] { c1 }, out frame), "expected incomplete frame before focus loss");
		a.Clear();
		Check(a.Add(d1, 24, 1, new[] { c2 }, out frame) && frame.Length == 1,
			"clearing pending frames must permit a new frame");

		var release = new TouchpadReleaseDebouncer();
		Check(release.Release(TimeSpan.Zero), "first release must start the delay");
		Check(!release.Release(TimeSpan.FromMilliseconds(200)), "repeated release must not restart the delay");
		Check(!release.Complete(TimeSpan.FromMilliseconds(499)), "release must not appear before 500 ms");
		Check(release.Complete(TimeSpan.FromMilliseconds(500)), "release must appear at 500 ms");
		Check(!release.Complete(TimeSpan.FromMilliseconds(501)) &&
			!release.Release(TimeSpan.FromMilliseconds(502)), "one release must only appear once");
		release.Touch();
		Check(release.Release(TimeSpan.FromMilliseconds(600)), "a new touch permits a new release");
		release.Touch();
		Check(!release.Complete(TimeSpan.FromMilliseconds(1100)), "a touch during the delay cancels release");
		Check(release.Release(TimeSpan.FromMilliseconds(1200)), "release after a cancelled delay must start again");
		release.Reset();
		Check(!release.Complete(TimeSpan.FromMilliseconds(1700)), "reset must cancel a pending release");

		var buttons = new MouseButtonHoldTracker();
		buttons.StartGesture();
		buttons.ButtonDown(1, TimeSpan.Zero);
		Check(!buttons.HasLongPress(TimeSpan.FromMilliseconds(1000)), "exactly one second is not a long press");
		Check(buttons.HasLongPress(TimeSpan.FromMilliseconds(1001)), "held button over one second must suppress release");
		buttons.ButtonUp(1, TimeSpan.FromMilliseconds(1001));
		Check(buttons.HasLongPress(TimeSpan.FromMilliseconds(1100)), "completed long press must remain associated with the gesture");
		Check(!release.Release(TimeSpan.FromMilliseconds(1100), buttons.HasLongPress(TimeSpan.FromMilliseconds(1100))) &&
			!release.Release(TimeSpan.FromMilliseconds(1200)) &&
			!release.Complete(TimeSpan.FromMilliseconds(1600)), "suppressed release must not reappear from a repeated empty frame");
		buttons.StartGesture();
		release.Touch();
		Check(!buttons.HasLongPress(TimeSpan.FromMilliseconds(1200)), "new gesture must clear completed long presses");
		buttons.ButtonDown(2, TimeSpan.FromMilliseconds(1200));
		buttons.ButtonDown(3, TimeSpan.FromMilliseconds(1300));
		buttons.ButtonUp(3, TimeSpan.FromMilliseconds(1400));
		Check(!buttons.HasLongPress(TimeSpan.FromMilliseconds(2200)), "short press must not hide another button's threshold");
		Check(buttons.HasLongPress(TimeSpan.FromMilliseconds(2201)), "buttons must be tracked independently");
		buttons.StartGesture();
		Check(buttons.HasLongPress(TimeSpan.FromMilliseconds(2201)), "held buttons must remain tracked across gestures");
		buttons.ButtonUp(2, TimeSpan.FromMilliseconds(2201));
		buttons.StartGesture();
		Check(!buttons.HasLongPress(TimeSpan.FromMilliseconds(2300)), "completed long press must reset on new gesture");

		var timerButtons = new MouseButtonHoldTracker();
		Check(!timerButtons.LongestHold(TimeSpan.Zero).HasValue, "timer must be idle when no button is held");
		timerButtons.ButtonDown(1, TimeSpan.FromMilliseconds(100));
		timerButtons.ButtonDown(2, TimeSpan.FromMilliseconds(300));
		Check(timerButtons.LongestHold(TimeSpan.FromMilliseconds(600)) == TimeSpan.FromMilliseconds(500),
			"timer must show the longest current hold");
		timerButtons.ButtonUp(1, TimeSpan.FromMilliseconds(600));
		Check(timerButtons.LongestHold(TimeSpan.FromMilliseconds(700)) == TimeSpan.FromMilliseconds(400),
			"timer must continue for a remaining held button");
		timerButtons.ButtonUp(2, TimeSpan.FromMilliseconds(700));
		Check(!timerButtons.LongestHold(TimeSpan.FromMilliseconds(800)).HasValue,
			"timer must reset after the last button is released");

		var gesture = new StationaryTouchGesture();
		var origin = new TouchpadContact(7, 1000, 1000);
		var jitter = new TouchpadContact(7, 1005, 996);
		var moved = new TouchpadContact(7, 1011, 1000);
		Check(!gesture.Update(d1, new[] { origin }, 10, 10, TimeSpan.Zero), "new contact starts waiting");
		Check(!gesture.RemoveDevice(d2) && gesture.Waiting, "removing another device must not cancel the gesture");
		gesture.Update(d1, new[] { jitter }, 10, 10, TimeSpan.FromMilliseconds(400));
		Check(!gesture.ShouldPress(TimeSpan.FromMilliseconds(999)), "stationary hold must not trigger early");
		Check(gesture.ShouldPress(TimeSpan.FromMilliseconds(1000)), "jitter must not restart the one-second delay");
		gesture.Update(d1, new[] { moved }, 10, 10, TimeSpan.FromMilliseconds(1000));
		Check(!gesture.ShouldPress(TimeSpan.FromMilliseconds(1999)) &&
			gesture.ShouldPress(TimeSpan.FromMilliseconds(2000)), "larger movement must restart the delay");
		gesture.MarkTriggered();
		Check(!gesture.Update(d1, new[] { origin }, 10, 10, TimeSpan.FromMilliseconds(2100)),
			"movement after press must continue the drag");
		Check(!gesture.Update(d2, Array.Empty<TouchpadContact>(), 10, 10, TimeSpan.FromMilliseconds(2200)),
			"another device must not release the drag");
		Check(gesture.Update(d1, Array.Empty<TouchpadContact>(), 10, 10, TimeSpan.FromMilliseconds(2300)),
			"finger lift must release the drag");
		Check(!gesture.Update(d1, Array.Empty<TouchpadContact>(), 10, 10, TimeSpan.FromMilliseconds(2400)),
			"repeated lift must not release twice");
		gesture.Update(d1, new[] { origin }, 10, 10, TimeSpan.FromMilliseconds(2500));
		gesture.MarkTriggered();
		Check(gesture.Update(d1, new[] { origin, new TouchpadContact(8, 1, 1) }, 10, 10, TimeSpan.FromMilliseconds(2600)),
			"additional fingers must release the drag");
		gesture.Update(d1, new[] { origin }, 10, 10, TimeSpan.FromMilliseconds(2700));
		gesture.MarkTriggered();
		Check(gesture.RemoveDevice(d1), "device removal must release the drag");
		Check(!gesture.Waiting && !gesture.ShouldPress(TimeSpan.FromMilliseconds(4000)), "removed device must not trigger");
		gesture.Update(d1, new[] { origin }, 0, 10, TimeSpan.FromMilliseconds(4000));
		Check(!gesture.Waiting, "missing coordinate range must disable the gesture");
		gesture.Update(d1, new[] { origin }, 10, 10, TimeSpan.FromMilliseconds(4100));
		Check(!gesture.Update(d1, Array.Empty<TouchpadContact>(), 10, 10, TimeSpan.FromMilliseconds(4500)) &&
			!gesture.ShouldPress(TimeSpan.FromMilliseconds(5100)), "lifting early must cancel the pending press");
		gesture.Update(d1, new[] { origin }, 10, 10, TimeSpan.FromMilliseconds(5200));
		gesture.MarkTriggered();
		Check(gesture.Update(d1, new[] { new TouchpadContact(8, 1000, 1000) }, 10, 10, TimeSpan.FromMilliseconds(5300)),
			"replacing the finger must release the previous drag");
		Check(!gesture.ShouldPress(TimeSpan.FromMilliseconds(6299)), "replacement finger must start a fresh delay");

		var keyEvents = new List<bool>();
		var scheduled = new List<TimeSpan>();
		var now = TimeSpan.Zero;
		var keys = new KeyPressSequencer(keyEvents.Add, scheduled.Add, () => now);
		keys.Request();
		Check(keyEvents.SequenceEqual(new[] { true }) && scheduled.Last() == TimeSpan.FromMilliseconds(500),
			"release must press the key and schedule a 500 ms hold");
		keys.Request();
		now = TimeSpan.FromMilliseconds(499);
		keys.TimerElapsed();
		Check(keyEvents.SequenceEqual(new[] { true }) && scheduled.Last() == TimeSpan.FromMilliseconds(1),
			"an early timer must not release the key");
		now = TimeSpan.FromMilliseconds(500);
		keys.TimerElapsed();
		Check(keyEvents.SequenceEqual(new[] { true, false, true }) && scheduled.Last() == TimeSpan.FromMilliseconds(500),
			"overlapping requests must produce separate 500 ms presses");
		now = TimeSpan.FromMilliseconds(999);
		keys.TimerElapsed();
		Check(keyEvents.Count == 3, "a queued press must receive its own full hold");
		now = TimeSpan.FromMilliseconds(1000);
		keys.TimerElapsed();
		Check(keyEvents.SequenceEqual(new[] { true, false, true, false }), "queued press must end with key up");
		keys.Request();
		keys.Request();
		keys.Stop();
		Check(keyEvents.SequenceEqual(new[] { true, false, true, false, true, false }),
			"shutdown must release a held key and discard queued presses");
		keys.TimerElapsed();
		Check(keyEvents.Count == 6, "shutdown must not produce further key events");

		bool failRelease = true;
		var retryEvents = new List<bool>();
		var retryKeys = new KeyPressSequencer(down =>
		{
			if (!down && failRelease) throw new InvalidOperationException("Simulated key-up failure");
			retryEvents.Add(down);
		}, _ => { }, () => now);
		retryKeys.Request();
		now += TimeSpan.FromMilliseconds(500);
		try
		{
			retryKeys.TimerElapsed();
			throw new Exception("key-up failure must be surfaced");
		}
		catch (InvalidOperationException) { }
		failRelease = false;
		retryKeys.Stop();
		Check(retryEvents.SequenceEqual(new[] { true, false }), "shutdown must retry a failed key release");
		Console.WriteLine("All touchpad frame tests passed.");
	}
}
