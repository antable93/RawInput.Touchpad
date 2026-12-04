using System;
using System.Collections.Generic;

namespace RawInput.Touchpad
{
	internal readonly struct TouchpadReportContact
	{
		public TouchpadContact Contact { get; }
		public bool IsTouching { get; }

		public TouchpadReportContact(TouchpadContact contact, bool isTouching) =>
			(Contact, IsTouching) = (contact, isTouching);
	}

	internal sealed class TouchpadFrameAssembler
	{
		private sealed class PendingFrame
		{
			public uint ScanTime;
			public uint Remaining;
			public readonly List<TouchpadContact> Contacts = new();
			public readonly HashSet<int> ContactIds = new();
		}

		private readonly Dictionary<IntPtr, PendingFrame> _pending = new();

		public static IReadOnlyList<byte[]> SplitReports(byte[] data, uint reportSize, uint reportCount)
		{
			if (reportSize == 0 || reportCount == 0 || (ulong)reportSize * reportCount != (ulong)data.Length)
				throw new InvalidOperationException("Invalid HID report batch dimensions.");

			var reports = new List<byte[]>();
			for (int offset = 0; offset < data.Length; offset += (int)reportSize)
			{
				var report = new byte[(int)reportSize];
				Buffer.BlockCopy(data, offset, report, 0, report.Length);
				reports.Add(report);
			}
			return reports;
		}

		public uint ContactsNeeded(IntPtr device, uint scanTime, uint contactCount)
		{
			if (!_pending.TryGetValue(device, out var pending))
				return contactCount;
			if (contactCount != 0 || pending.ScanTime != scanTime)
			{
				_pending.Remove(device);
				throw new InvalidOperationException("Incomplete touchpad frame was interrupted.");
			}
			return pending.Remaining;
		}

		public void Reset(IntPtr device) => _pending.Remove(device);

		public void Clear() => _pending.Clear();

		public bool Add(IntPtr device, uint scanTime, uint contactCount,
			IReadOnlyList<TouchpadReportContact> reported, out TouchpadContact[] contacts)
		{
			uint needed = ContactsNeeded(device, scanTime, contactCount);
			if (!_pending.TryGetValue(device, out var frame))
			{
				frame = new PendingFrame { ScanTime = scanTime, Remaining = needed };
				if (needed > 0)
					_pending.Add(device, frame);
			}
			if (needed > 0 && reported.Count == 0)
			{
				Reset(device);
				throw new InvalidOperationException("Touchpad report contains no contact data.");
			}

			int take = (int)Math.Min(needed, (uint)reported.Count);
			for (int i = 0; i < take; i++)
			{
				var item = reported[i];
				if (!frame.ContactIds.Add(item.Contact.ContactId))
				{
					Reset(device);
					throw new InvalidOperationException("Duplicate contact in touchpad frame.");
				}
				if (item.IsTouching)
					frame.Contacts.Add(item.Contact);
				frame.Remaining--;
			}

			if (frame.Remaining != 0)
			{
				contacts = null;
				return false;
			}
			Reset(device);
			contacts = frame.Contacts.ToArray();
			return true;
		}
	}
}
