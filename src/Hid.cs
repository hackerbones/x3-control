using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace X3Control
{
    class HidInfo
    {
        public string Path = "", Product = "";
        public ushort Vid, Pid, UsagePage, Usage;
        public int InLen, OutLen, FeatLen;
        public List<byte> InIds = new List<byte>(), OutIds = new List<byte>();
        public bool IsVendor { get { return UsagePage >= 0xFF00; } }

        public override string ToString()
        {
            return string.Format("{0:X4}:{1:X4} page {2:X4} usage {3:X4} in/out/feat {4}/{5}/{6} ids in [{7}] out [{8}]",
                Vid, Pid, UsagePage, Usage, InLen, OutLen, FeatLen,
                string.Join(" ", InIds.Select(b => b.ToString("X2")).ToArray()), string.Join(" ", OutIds.Select(b => b.ToString("X2")).ToArray()));
        }
    }

    static class Hid
    {
        public static string Hex(byte[] b, int max)
        {
            if (b == null) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < Math.Min(max, b.Length); i++) sb.Append(b[i].ToString("x2")).Append(' ');
            return sb.ToString().Trim();
        }

        // Every HID collection whose vendor ID matches (opened without access just to read its descriptor).
        public static List<HidInfo> Find(Func<ushort, bool> vendorFilter)
        {
            var list = new List<HidInfo>();
            Guid g;
            Native.HidD_GetHidGuid(out g);
            IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == Native.INVALID_HANDLE) return list;
            try
            {
                var d = new Native.SP_DEVICE_INTERFACE_DATA();
                d.cbSize = Marshal.SizeOf(d);
                for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    string path = DevicePath(set, ref d);
                    if (path == null) continue;
                    HidInfo info = Describe(path, vendorFilter);
                    if (info != null) list.Add(info);
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        static string DevicePath(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA d)
        {
            int size;
            Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out size, IntPtr.Zero);
            if (size <= 0) return null;
            IntPtr buf = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref d, buf, size, out size, IntPtr.Zero)) return null;
                return Marshal.PtrToStringUni(buf + 4);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static HidInfo Describe(string path, Func<ushort, bool> vendorFilter)
        {
            IntPtr h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h == Native.INVALID_HANDLE) return null;
            try
            {
                var a = new Native.HIDD_ATTRIBUTES();
                a.Size = Marshal.SizeOf(a);
                if (!Native.HidD_GetAttributes(h, ref a) || !vendorFilter(a.VendorID)) return null;
                var info = new HidInfo { Path = path, Vid = a.VendorID, Pid = a.ProductID };
                var name = new byte[256];
                if (Native.HidD_GetProductString(h, name, name.Length)) info.Product = Encoding.Unicode.GetString(name).TrimEnd('\0');
                IntPtr pp;
                if (Native.HidD_GetPreparsedData(h, out pp))
                {
                    var c = new Native.HIDP_CAPS();
                    if (Native.HidP_GetCaps(pp, ref c) == Native.HIDP_STATUS_SUCCESS)
                    {
                        info.UsagePage = c.UsagePage; info.Usage = c.Usage;
                        info.InLen = c.InputReportByteLength; info.OutLen = c.OutputReportByteLength; info.FeatLen = c.FeatureReportByteLength;
                        try
                        {
                            info.InIds = ReportIds(pp, 0, c.NumberInputValueCaps, c.NumberInputButtonCaps);
                            info.OutIds = ReportIds(pp, 1, c.NumberOutputValueCaps, c.NumberOutputButtonCaps);
                        }
                        catch { }
                    }
                    Native.HidD_FreePreparsedData(pp);
                }
                return info;
            }
            finally { Native.CloseHandle(h); }
        }

        // HIDP_VALUE_CAPS / HIDP_BUTTON_CAPS are 72 bytes with the report ID at offset 2.
        static List<byte> ReportIds(IntPtr pp, int type, int valueCount, int buttonCount)
        {
            var ids = new List<byte>();
            for (int pass = 0; pass < 2; pass++)
            {
                int count = pass == 0 ? valueCount : buttonCount;
                if (count <= 0 || count > 512) continue;
                IntPtr buf = Marshal.AllocHGlobal(72 * count);
                try
                {
                    ushort len = (ushort)count;
                    int st = pass == 0 ? Native.HidP_GetValueCaps(type, buf, ref len, pp) : Native.HidP_GetButtonCaps(type, buf, ref len, pp);
                    if (st != Native.HIDP_STATUS_SUCCESS) continue;
                    for (int i = 0; i < len && i < count; i++)
                    {
                        byte id = Marshal.ReadByte(buf, i * 72 + 2);
                        if (!ids.Contains(id)) ids.Add(id);
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            return ids;
        }
    }

    // One open HID collection with overlapped (timed) reads and writes.
    class HidDevice : IDisposable
    {
        public readonly HidInfo Info;
        IntPtr h = Native.INVALID_HANDLE, ev = IntPtr.Zero, ov = IntPtr.Zero, rbuf = IntPtr.Zero;

        public HidDevice(HidInfo info) { Info = info; }
        public bool IsOpen { get { return h != Native.INVALID_HANDLE; } }

        public bool Open()
        {
            if (IsOpen) return true;
            h = Native.CreateFile(Info.Path, Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h == Native.INVALID_HANDLE) return false;
            ev = Native.CreateEvent(IntPtr.Zero, true, false, null);
            ov = Marshal.AllocHGlobal(64);
            rbuf = Marshal.AllocHGlobal(Math.Max(Info.InLen, 65));
            return true;
        }

        void ResetOv()
        {
            for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(ov, i, 0);
            Native.ResetEvent(ev);
            // OVERLAPPED.hEvent sits after Internal, InternalHigh (pointer-sized) and Offset, OffsetHigh (4 bytes each)
            Marshal.WriteIntPtr(ov, IntPtr.Size * 2 + 8, ev);
        }

        public void Flush() { if (IsOpen) Native.HidD_FlushQueue(h); }

        public bool Write(byte[] report, int timeoutMs)
        {
            if (!IsOpen) return false;
            ResetOv();
            if (!Native.WriteFile(h, report, report.Length, IntPtr.Zero, ov) && Marshal.GetLastWin32Error() != 997) return false;
            return Finish(timeoutMs) >= 0;
        }

        // Returns the input report (report ID first) or null on timeout/error.
        public byte[] Read(int timeoutMs)
        {
            if (!IsOpen || Info.InLen <= 0) return null;
            ResetOv();
            if (!Native.ReadFile(h, rbuf, Info.InLen, IntPtr.Zero, ov) && Marshal.GetLastWin32Error() != 997) return null;
            int n = Finish(timeoutMs);
            if (n <= 0) return null;
            var r = new byte[n];
            Marshal.Copy(rbuf, r, 0, n);
            return r;
        }

        int Finish(int timeoutMs)
        {
            if (Native.WaitForSingleObject(ev, (uint)Math.Max(1, timeoutMs)) != 0)
            {
                Native.CancelIo(h);
                int dummy;
                Native.GetOverlappedResult(h, ov, out dummy, true);
                return -1;
            }
            int got;
            return Native.GetOverlappedResult(h, ov, out got, false) ? got : -1;
        }

        public void Dispose()
        {
            if (h != Native.INVALID_HANDLE) { Native.CancelIo(h); Native.CloseHandle(h); h = Native.INVALID_HANDLE; }
            if (ev != IntPtr.Zero) { Native.CloseHandle(ev); ev = IntPtr.Zero; }
            if (ov != IntPtr.Zero) { Marshal.FreeHGlobal(ov); ov = IntPtr.Zero; }
            if (rbuf != IntPtr.Zero) { Marshal.FreeHGlobal(rbuf); rbuf = IntPtr.Zero; }
        }
    }
}
