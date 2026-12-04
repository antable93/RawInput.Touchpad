using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RawInput.Touchpad
{
	internal static class TouchpadHelper
	{
		#region Win32

		[DllImport("User32", SetLastError = true)]
		private static extern uint GetRawInputDeviceList(
			[Out] RAWINPUTDEVICELIST[] pRawInputDeviceList,
			ref uint puiNumDevices,
			uint cbSize);

		[StructLayout(LayoutKind.Sequential)]
		private struct RAWINPUTDEVICELIST
		{
			public IntPtr hDevice;
			public uint dwType; // RIM_TYPEMOUSE or RIM_TYPEKEYBOARD or RIM_TYPEHID
		}

		private const uint RIM_TYPEMOUSE = 0;
		private const uint RIM_TYPEKEYBOARD = 1;
		private const uint RIM_TYPEHID = 2;

		[DllImport("User32.dll", SetLastError = true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool RegisterRawInputDevices(
			RAWINPUTDEVICE[] pRawInputDevices,
			uint uiNumDevices,
			uint cbSize);

		[StructLayout(LayoutKind.Sequential)]
		private struct RAWINPUTDEVICE
		{
			public ushort usUsagePage;
			public ushort usUsage;
			public uint dwFlags; // RIDEV_INPUTSINK
			public IntPtr hwndTarget;
		}

		private const uint RIDEV_INPUTSINK = 0x00000100;
		private const uint RIDEV_DEVNOTIFY = 0x00002000;

		[DllImport("User32.dll", SetLastError = true)]
		private static extern uint GetRawInputData(
			IntPtr hRawInput, // lParam in WM_INPUT
			uint uiCommand, // RID_HEADER
			IntPtr pData,
			ref uint pcbSize,
			uint cbSizeHeader);

		private const uint RID_INPUT = 0x10000003;

		[StructLayout(LayoutKind.Sequential)]
		private struct RAWINPUT
		{
			public RAWINPUTHEADER Header;
			public RAWHID Hid;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct RAWINPUTHEADER
		{
			public uint dwType; // RIM_TYPEMOUSE or RIM_TYPEKEYBOARD or RIM_TYPEHID
			public uint dwSize;
			public IntPtr hDevice;
			public IntPtr wParam; // wParam in WM_INPUT
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct RAWHID
		{
			public uint dwSizeHid;
			public uint dwCount;
			public IntPtr bRawData; // This is not for use.
		}

		[DllImport("User32.dll", SetLastError = true)]
		private static extern uint GetRawInputDeviceInfo(
			IntPtr hDevice, // hDevice by RAWINPUTHEADER
			uint uiCommand, // RIDI_PREPARSEDDATA
			IntPtr pData,
			ref uint pcbSize);

		[DllImport("User32.dll", SetLastError = true)]
		private static extern uint GetRawInputDeviceInfo(
			IntPtr hDevice, // hDevice by RAWINPUTDEVICELIST
			uint uiCommand, // RIDI_DEVICEINFO
			ref RID_DEVICE_INFO pData,
			ref uint pcbSize);

		private const uint RIDI_PREPARSEDDATA = 0x20000005;
		private const uint RIDI_DEVICEINFO = 0x2000000b;

		[StructLayout(LayoutKind.Sequential)]
		private struct RID_DEVICE_INFO
		{
			public uint cbSize; // This is determined to accommodate RID_DEVICE_INFO_KEYBOARD.
			public uint dwType;
			public RID_DEVICE_INFO_HID hid;
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct RID_DEVICE_INFO_HID
		{
			public uint dwVendorId;
			public uint dwProductId;
			public uint dwVersionNumber;
			public ushort usUsagePage;
			public ushort usUsage;
		}

		[DllImport("Hid.dll", SetLastError = true)]
		private static extern uint HidP_GetCaps(
			IntPtr PreparsedData,
			out HIDP_CAPS Capabilities);

		private const uint HIDP_STATUS_SUCCESS = 0x00110000;

		[StructLayout(LayoutKind.Sequential)]
		private struct HIDP_CAPS
		{
			public ushort Usage;
			public ushort UsagePage;
			public ushort InputReportByteLength;
			public ushort OutputReportByteLength;
			public ushort FeatureReportByteLength;

			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
			public ushort[] Reserved;

			public ushort NumberLinkCollectionNodes;
			public ushort NumberInputButtonCaps;
			public ushort NumberInputValueCaps;
			public ushort NumberInputDataIndices;
			public ushort NumberOutputButtonCaps;
			public ushort NumberOutputValueCaps;
			public ushort NumberOutputDataIndices;
			public ushort NumberFeatureButtonCaps;
			public ushort NumberFeatureValueCaps;
			public ushort NumberFeatureDataIndices;
		}

		[DllImport("Hid.dll", CharSet = CharSet.Auto)]
		private static extern uint HidP_GetValueCaps(
			HIDP_REPORT_TYPE ReportType,
			[Out] HIDP_VALUE_CAPS[] ValueCaps,
			ref ushort ValueCapsLength,
			IntPtr PreparsedData);

		private enum HIDP_REPORT_TYPE
		{
			HidP_Input,
			HidP_Output,
			HidP_Feature
		}

		[StructLayout(LayoutKind.Sequential)]
		private struct HIDP_VALUE_CAPS
		{
			public ushort UsagePage;
			public byte ReportID;

			[MarshalAs(UnmanagedType.U1)]
			public bool IsAlias;

			public ushort BitField;
			public ushort LinkCollection;
			public ushort LinkUsage;
			public ushort LinkUsagePage;

			[MarshalAs(UnmanagedType.U1)]
			public bool IsRange;
			[MarshalAs(UnmanagedType.U1)]
			public bool IsStringRange;
			[MarshalAs(UnmanagedType.U1)]
			public bool IsDesignatorRange;
			[MarshalAs(UnmanagedType.U1)]
			public bool IsAbsolute;
			[MarshalAs(UnmanagedType.U1)]
			public bool HasNull;

			public byte Reserved;
			public ushort BitSize;
			public ushort ReportCount;

			[MarshalAs(UnmanagedType.ByValArray, SizeConst = 5)]
			public ushort[] Reserved2;

			public uint UnitsExp;
			public uint Units;
			public int LogicalMin;
			public int LogicalMax;
			public int PhysicalMin;
			public int PhysicalMax;

			// Range
			public ushort UsageMin;
			public ushort UsageMax;
			public ushort StringMin;
			public ushort StringMax;
			public ushort DesignatorMin;
			public ushort DesignatorMax;
			public ushort DataIndexMin;
			public ushort DataIndexMax;

			// NotRange
			public ushort Usage => UsageMin;
			// ushort Reserved1;
			public ushort StringIndex => StringMin;
			// ushort Reserved2;
			public ushort DesignatorIndex => DesignatorMin;
			// ushort Reserved3;
			public ushort DataIndex => DataIndexMin;
			// ushort Reserved4;
		}

		[DllImport("Hid.dll", CharSet = CharSet.Auto)]
		private static extern uint HidP_GetUsageValue(
			HIDP_REPORT_TYPE ReportType,
			ushort UsagePage,
			ushort LinkCollection,
			ushort Usage,
			out uint UsageValue,
			IntPtr PreparsedData,
			IntPtr Report,
			uint ReportLength);

		[DllImport("Hid.dll")]
		private static extern uint HidP_MaxUsageListLength(
			HIDP_REPORT_TYPE ReportType,
			ushort UsagePage,
			IntPtr PreparsedData);

		[DllImport("Hid.dll")]
		private static extern uint HidP_GetUsages(
			HIDP_REPORT_TYPE ReportType,
			ushort UsagePage,
			ushort LinkCollection,
			[Out] ushort[] UsageList,
			ref uint UsageLength,
			IntPtr PreparsedData,
			IntPtr Report,
			uint ReportLength);

		#endregion

		public static bool Exists()
		{
			uint deviceListCount = 0;
			uint rawInputDeviceListSize = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();

			if (GetRawInputDeviceList(
				null,
				ref deviceListCount,
				rawInputDeviceListSize) != 0)
			{
				return false;
			}

			var devices = new RAWINPUTDEVICELIST[deviceListCount];

			if (GetRawInputDeviceList(
				devices,
				ref deviceListCount,
				rawInputDeviceListSize) != deviceListCount)
			{
				return false;
			}

			foreach (var device in devices.Where(x => x.dwType == RIM_TYPEHID))
			{
				uint deviceInfoSize = 0;

				if (GetRawInputDeviceInfo(
					device.hDevice,
					RIDI_DEVICEINFO,
					IntPtr.Zero,
					ref deviceInfoSize) != 0)
				{
					continue;
				}

				var deviceInfo = new RID_DEVICE_INFO { cbSize = deviceInfoSize };

				if (GetRawInputDeviceInfo(
					device.hDevice,
					RIDI_DEVICEINFO,
					ref deviceInfo,
					ref deviceInfoSize) == unchecked((uint)-1))
				{
					continue;
				}

				if ((deviceInfo.hid.usUsagePage == 0x000D) &&
					(deviceInfo.hid.usUsage == 0x0005))
				{
					return true;
				}
			}
			return false;
		}

		public static bool RegisterInput(IntPtr windowHandle)
		{
			// Precision Touchpad (PTP) in HID Clients Supported in Windows
			// https://docs.microsoft.com/en-us/windows-hardware/drivers/hid/hid-architecture#hid-clients-supported-in-windows
			var device = new RAWINPUTDEVICE
			{
				usUsagePage = 0x000D,
				usUsage = 0x0005,
				dwFlags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY,
				hwndTarget = windowHandle
			};

			return RegisterRawInputDevices(new[] { device }, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
		}

		public const int WM_INPUT = 0x00FF;
		public const int WM_INPUT_DEVICE_CHANGE = 0x00FE;
		public const int GIDC_REMOVAL = 2;
		public const int RIM_INPUT = 0;
		public const int RIM_INPUTSINK = 1;

		public static TouchpadContact[][] ParseInput(IntPtr lParam, TouchpadFrameAssembler assembler,
			out IntPtr device, out double xTolerance, out double yTolerance)
		{
			device = IntPtr.Zero;
			xTolerance = 0;
			yTolerance = 0;
			// Get RAWINPUT.
			uint rawInputSize = 0;
			uint rawInputHeaderSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();

			if (GetRawInputData(
				lParam,
				RID_INPUT,
				IntPtr.Zero,
				ref rawInputSize,
				rawInputHeaderSize) != 0)
			{
				return null;
			}

			RAWINPUT rawInput;
			byte[] rawHidRawData;

			IntPtr rawInputPointer = IntPtr.Zero;
			try
			{
				rawInputPointer = Marshal.AllocHGlobal((int)rawInputSize);

				if (GetRawInputData(
					lParam,
					RID_INPUT,
					rawInputPointer,
					ref rawInputSize,
					rawInputHeaderSize) != rawInputSize)
				{
					return null;
				}

				int hidOffset = Marshal.SizeOf<RAWINPUTHEADER>();
				if (rawInputSize < hidOffset + 8)
					return null;

				rawInput = new RAWINPUT
				{
					Header = Marshal.PtrToStructure<RAWINPUTHEADER>(rawInputPointer),
					Hid = new RAWHID
					{
						dwSizeHid = unchecked((uint)Marshal.ReadInt32(rawInputPointer, hidOffset)),
						dwCount = unchecked((uint)Marshal.ReadInt32(rawInputPointer, hidOffset + 4))
					}
				};
				device = rawInput.Header.hDevice;
				ulong dataLength = (ulong)rawInput.Hid.dwSizeHid * rawInput.Hid.dwCount;
				if (rawInput.Header.dwType != RIM_TYPEHID || dataLength == 0 ||
					dataLength > int.MaxValue || dataLength > rawInputSize - (uint)(hidOffset + 8))
				{
					assembler.Reset(rawInput.Header.hDevice);
					return null;
				}
				rawHidRawData = new byte[(int)dataLength];
				Marshal.Copy(IntPtr.Add(rawInputPointer, hidOffset + 8), rawHidRawData, 0, rawHidRawData.Length);
			}
			finally
			{
				Marshal.FreeHGlobal(rawInputPointer);
			}

			IntPtr preparsedDataPointer = IntPtr.Zero;
			bool success = false;
			try
			{
				uint preparsedDataSize = 0;

				if (GetRawInputDeviceInfo(
					rawInput.Header.hDevice,
					RIDI_PREPARSEDDATA,
					IntPtr.Zero,
					ref preparsedDataSize) != 0)
				{
					return null;
				}

				preparsedDataPointer = Marshal.AllocHGlobal((int)preparsedDataSize);

				if (GetRawInputDeviceInfo(
					rawInput.Header.hDevice,
					RIDI_PREPARSEDDATA,
					preparsedDataPointer,
					ref preparsedDataSize) != preparsedDataSize)
				{
					return null;
				}

				if (HidP_GetCaps(
					preparsedDataPointer,
					out HIDP_CAPS caps) != HIDP_STATUS_SUCCESS)
				{
					return null;
				}

				ushort valueCapsLength = caps.NumberInputValueCaps;
				var valueCaps = new HIDP_VALUE_CAPS[valueCapsLength];

				if (HidP_GetValueCaps(
					HIDP_REPORT_TYPE.HidP_Input,
					valueCaps,
					ref valueCapsLength,
					preparsedDataPointer) != HIDP_STATUS_SUCCESS)
				{
					return null;
				}

				double AxisTolerance(ushort usage)
				{
					var axis = valueCaps.Take(valueCapsLength).FirstOrDefault(x =>
						x.LinkCollection != 0 && x.UsagePage == 0x01 &&
						(x.IsRange ? x.UsageMin <= usage && x.UsageMax >= usage : x.Usage == usage));
					return Math.Max(0, ((long)axis.LogicalMax - axis.LogicalMin) * 0.005);
				}
				xTolerance = AxisTolerance(0x30);
				yTolerance = AxisTolerance(0x31);

				uint maxUsageCount = HidP_MaxUsageListLength(
					HIDP_REPORT_TYPE.HidP_Input, 0x0D, preparsedDataPointer);
				if (maxUsageCount == 0)
					return null;
				var usages = new ushort[maxUsageCount];
				var frames = new List<TouchpadContact[]>();
				foreach (var report in TouchpadFrameAssembler.SplitReports(
					rawHidRawData, rawInput.Hid.dwSizeHid, rawInput.Hid.dwCount))
				{
					IntPtr reportPointer = Marshal.AllocHGlobal(report.Length);
					try
					{
						Marshal.Copy(report, 0, reportPointer, report.Length);
						var reportCaps = valueCaps.Take(valueCapsLength)
							.Where(x => x.ReportID == report[0]).ToArray();

						bool GetValue(ushort page, ushort collection, ushort usage, out uint value) =>
							HidP_GetUsageValue(HIDP_REPORT_TYPE.HidP_Input, page, collection, usage,
								out value, preparsedDataPointer, reportPointer, (uint)report.Length) == HIDP_STATUS_SUCCESS;

						if (!GetValue(0x0D, 0, 0x54, out uint contactCount) ||
							!GetValue(0x0D, 0, 0x56, out uint scanTime))
							return null;

						uint needed = assembler.ContactsNeeded(rawInput.Header.hDevice, scanTime, contactCount);
						var collections = reportCaps.Where(x => x.LinkCollection != 0 &&
							x.UsagePage == 0x0D &&
							(x.IsRange ? x.UsageMin <= 0x51 && x.UsageMax >= 0x51 : x.Usage == 0x51))
							.Select(x => x.LinkCollection).Distinct().OrderBy(x => x);
						var contacts = new List<TouchpadReportContact>();
						foreach (ushort collection in collections)
						{
							if (contacts.Count >= needed)
								break;
							if (!GetValue(0x0D, collection, 0x51, out uint id) ||
								!GetValue(0x01, collection, 0x30, out uint x) ||
								!GetValue(0x01, collection, 0x31, out uint y))
								return null;

							uint usageCount = maxUsageCount;
							if (HidP_GetUsages(HIDP_REPORT_TYPE.HidP_Input, 0x0D, collection,
								usages, ref usageCount, preparsedDataPointer, reportPointer,
								(uint)report.Length) != HIDP_STATUS_SUCCESS)
								return null;

							contacts.Add(new TouchpadReportContact(new TouchpadContact((int)id, (int)x, (int)y),
								usages.Take((int)usageCount).Contains((ushort)0x42)));
						}

						if (assembler.Add(rawInput.Header.hDevice, scanTime, contactCount, contacts, out var frame))
							frames.Add(frame);
					}
					finally
					{
						Marshal.FreeHGlobal(reportPointer);
					}
				}
				success = true;
				return frames.ToArray();
			}
			catch (InvalidOperationException)
			{
				return null;
			}
			finally
			{
				if (!success)
					assembler.Reset(rawInput.Header.hDevice);
				Marshal.FreeHGlobal(preparsedDataPointer);
			}
		}
	}
}