using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;

namespace X3Control
{
    // Settings block as the mouse stores it. Field positions are for the "F0" format
    // (reply starts with the command byte); the "55" format has every field one byte later.
    class MouseConfig
    {
        public byte[] Raw;
        public int Light, Rate, Count, Index;
        public int[] Dpis = new int[6];
        public Color[] Colors = new Color[6];

        public int RateHz { get { return Yjx.Rates[Math.Max(0, Math.Min(3, Rate))]; } }
        public int CurrentDpi { get { return Index >= 0 && Index < 6 ? Dpis[Index] : 0; } }

        public static MouseConfig Parse(byte[] r, int off)
        {
            var c = new MouseConfig { Raw = (byte[])r.Clone() };
            c.Light = r[8 + off];
            c.Rate = Math.Max(0, Math.Min(3, r[9 + off] - 1));
            c.Count = r[10 + off];
            c.Index = Math.Max(0, r[11 + off] - 1);
            for (int k = 0; k < 6; k++)
            {
                c.Dpis[k] = r[12 + off + 2 * k] | (r[13 + off + 2 * k] << 8);
                int p = 24 + off + 3 * k;
                c.Colors[k] = Color.FromArgb(r[p], r[p + 1], r[p + 2]);
            }
            return c;
        }

        public bool Plausible
        {
            get
            {
                if (Count < 1 || Count > 6 || Index >= Count) return false;
                for (int k = 0; k < Count; k++) if (Dpis[k] < 50 || Dpis[k] > 30000) return false;
                return true;
            }
        }

        public bool SameAs(MouseConfig o)
        {
            if (o == null || Light != o.Light || Rate != o.Rate || Count != o.Count || Index != o.Index) return false;
            for (int k = 0; k < 6; k++) if (Dpis[k] != o.Dpis[k] || Colors[k].ToArgb() != o.Colors[k].ToArgb()) return false;
            return true;
        }
    }

    // Protocol of the YJX chip inside the T-WOLF X3 (USB A8A4:2255 cable, A8A5:2255 2.4G receiver).
    class Yjx : IDisposable
    {
        public static readonly int[] Rates = { 125, 250, 500, 1000 };
        const byte T_READ = 0xA5, T_WRITE = 0xAE;

        public readonly HidDevice Dev;
        public readonly bool F0;      // true: report 0xF0 + 63-byte body; false: 0x55 frames without report ID
        public byte OutId = 0xF0;
        public string Firmware = "";

        Yjx(HidInfo info, bool f0) { Dev = new HidDevice(info); F0 = f0; }
        int Off { get { return F0 ? 0 : 1; } }
        public bool Cable { get { return Dev.Info.Vid == 0xA8A4; } }
        public string Format { get { return F0 ? "F0" : "55"; } }

        static bool IsOurVendor(ushort vid) { return vid == 0xA8A4 || vid == 0xA8A5; }

        // Finds the mouse's settings channel and checks that it answers. log may be null.
        public static Yjx Detect(out string note, Action<string> log)
        {
            List<HidInfo> mine = Hid.Find(IsOurVendor);
            var tries = new List<Yjx>();
            foreach (HidInfo d in mine.OrderBy(d => d.Vid == 0xA8A4 ? 0 : 1))
            {
                if (d.UsagePage == 0xFF01 && d.Usage == 0x10 && d.InLen == 64 && d.OutLen == 64)
                {
                    var y = new Yjx(d, true);
                    if (!d.OutIds.Contains(0xF0) && d.OutIds.Count > 0) y.OutId = d.OutIds[0];
                    tries.Add(y);
                }
                else if (d.Pid == 0x2255 && d.IsVendor && d.InLen == 65 && d.OutLen == 65) tries.Add(new Yjx(d, false));
            }
            if (tries.Count == 0)
            {
                note = mine.Count > 0 ? "Mouse found, but not its settings channel" : "Mouse not found";
                if (mine.Count > 0 && log != null) log("Channels: " + string.Join(" || ", mine.Select(m => m.ToString()).ToArray()));
                return null;
            }
            Yjx found = null;
            foreach (Yjx y in tries)
            {
                if (found != null) { y.Dispose(); continue; }
                string err;
                if (y.ReadConfig(out err) != null) { y.ReadVersion(); found = y; continue; }
                if (log != null) log("Tried " + y.Format + " on " + y.Dev.Info + ": " + err);
                y.Dispose();
            }
            note = found == null ? "Mouse isn't answering - move it to wake it up" : null;
            return found;
        }

        // ---- framing
        static byte[] Frame55(byte cmd, byte type, byte[] payload)
        {
            var d = new byte[64];
            d[0] = 0x55; d[1] = cmd; d[2] = type;
            if (payload != null) Array.Copy(payload, 0, d, 4, Math.Min(payload.Length, 60));
            d[3] = Sum(d, 4);
            return d;
        }

        static byte[] BodyF0(byte[] head, byte[] data)
        {
            var p = new byte[63];
            Array.Copy(head, p, head.Length);
            if (data != null) Array.Copy(data, 0, p, 7, Math.Min(data.Length, 56));
            return p;
        }

        static byte Sum(byte[] d, int from)
        {
            int s = 0;
            for (int i = from; i < d.Length; i++) s += d[i];
            return (byte)(s & 0xFF);
        }

        byte[] ReqConfig()
        {
            return F0 ? BodyF0(new byte[] { 0x0E, T_READ, 0x0B, 0x2E, 1, 1, 1 }, null)
                      : Frame55(0x0E, T_READ, new byte[] { 0x2F, 1, 1, 0, 0 });
        }

        // Sends one command and waits for the reply that echoes it.
        public byte[] Xfer(byte[] frame, int timeoutMs, out string err)
        {
            err = null;
            if (!Dev.Open()) { err = "Couldn't open the mouse (another app may be using it)."; return null; }
            Dev.Flush();
            var outBuf = new byte[Dev.Info.OutLen];
            outBuf[0] = F0 ? OutId : (byte)0;
            Array.Copy(frame, 0, outBuf, 1, Math.Min(frame.Length, outBuf.Length - 1));
            if (!Dev.Write(outBuf, 1000)) { err = "Couldn't send to the mouse."; Dev.Dispose(); return null; }
            DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) break;
                byte[] r = Dev.Read(left);
                if (r == null || r.Length < 3) break;
                if (F0)
                {
                    if (r[1] == frame[0]) { var o = new byte[63]; Array.Copy(r, 1, o, 0, Math.Min(63, r.Length - 1)); return o; }
                }
                else if (r.Length >= 65 && r[1] == 0xAA && r[2] == frame[1])
                {
                    var o = new byte[64]; Array.Copy(r, 1, o, 0, 64); return o;
                }
            }
            err = "The mouse didn't answer. If it's wireless, move it to wake it up.";
            return null;
        }

        void ReadVersion()
        {
            string err;
            byte[] v = F0 ? Xfer(BodyF0(new byte[] { 0x04 }, null), 500, out err) : Xfer(Frame55(0x03, 0, null), 500, out err);
            if (v != null) Firmware = Ascii(v, F0 ? 1 : 23, F0 ? 62 : 41);
        }

        static string Ascii(byte[] r, int start, int len)
        {
            var sb = new StringBuilder();
            for (int i = start; i < Math.Min(r.Length, start + len); i++)
            {
                if (r[i] == 0) { if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' '); continue; }
                if (r[i] >= 32 && r[i] < 127) sb.Append((char)r[i]);
            }
            return sb.ToString().Trim();
        }

        public MouseConfig ReadConfig(out string err)
        {
            byte[] r = Xfer(ReqConfig(), 800, out err);
            if (r == null) return null;
            MouseConfig c = MouseConfig.Parse(r, Off);
            if (!c.Plausible) { err = "The mouse sent settings that don't look right: " + Hid.Hex(r, 24); return null; }
            return c;
        }

        // Returns {percent, charging} or null. raw gets the reply bytes (for the log).
        public int[] Battery(out string raw)
        {
            string err;
            byte[] r = F0 ? Xfer(BodyF0(new byte[] { 0x30, T_READ, 0x0B, 0x2E, 1, 1, 1 }, null), 800, out err)
                          : Xfer(Frame55(0x30, T_READ, new byte[] { 0x2E, 1, 1, 0, 0, 0 }), 800, out err);
            raw = r == null ? "no reply (" + err + ")" : Hid.Hex(r, 16);
            if (r == null) return null;
            int p = r[7 + Off], ch = r[8 + Off];
            if (p < 1 || p > 100) return null;
            return new[] { p, ch == 1 ? 1 : 0 };
        }

        // Read-modify-write of the settings block, then read back to confirm.
        string WriteBlock(Action<byte[], int> change, Func<MouseConfig, string> verify)
        {
            string err;
            byte[] cur = Xfer(ReqConfig(), 800, out err);
            if (cur == null) return err;
            if (!MouseConfig.Parse(cur, Off).Plausible) return "The mouse's current settings didn't look right, so nothing was changed.";
            byte[] d;
            if (F0)
            {
                d = BodyF0(new byte[] { 0x0F, T_WRITE, 0x0A, 0x2F, 1, 1, 1 }, null);
                Array.Copy(cur, 7, d, 7, 47);
            }
            else
            {
                d = (byte[])cur.Clone();
                d[0] = 0x55; d[1] = 0x0F; d[2] = T_WRITE;
                d[4] = 0x2F; d[5] = 1; d[6] = 1; d[7] = 0; d[8] = 0;
            }
            change(d, Off);
            if (!F0) d[3] = Sum(d, 4);
            Xfer(d, 800, out err); // some firmware doesn't answer writes; the read-back decides
            Thread.Sleep(40);
            MouseConfig back = ReadConfig(out err);
            return back == null ? err : verify(back);
        }

        // Pass -1 (or null) to keep a value.
        public string WriteConfig(int light, int rate, int count, int index, int[] dpis)
        {
            if (rate > 3 || count > 6 || (dpis != null && dpis.Length != 6)) return "Invalid setting.";
            return WriteBlock((d, o) =>
            {
                if (light >= 0) d[8 + o] = (byte)light;
                if (rate >= 0) d[9 + o] = (byte)(rate + 1);
                if (count > 0) d[10 + o] = (byte)count;
                int n = d[10 + o];
                if (index >= 0) d[11 + o] = (byte)(Math.Min(index, n - 1) + 1);
                else if (d[11 + o] > n) d[11 + o] = (byte)n;
                if (dpis != null)
                    for (int k = 0; k < 6; k++)
                    {
                        if (dpis[k] < 100 || dpis[k] > 12000) continue;
                        d[12 + o + 2 * k] = (byte)(dpis[k] & 255);
                        d[13 + o + 2 * k] = (byte)(dpis[k] >> 8);
                    }
            }, back =>
            {
                bool ok = (light < 0 || back.Light == light) && (rate < 0 || back.Rate == rate) && (count <= 0 || back.Count == count);
                if (index >= 0 && back.Index != Math.Min(index, back.Count - 1)) ok = false;
                if (dpis != null) for (int k = 0; k < back.Count; k++) if (dpis[k] >= 100 && dpis[k] <= 12000 && back.Dpis[k] != dpis[k]) ok = false;
                return ok ? null : "The mouse didn't keep the new settings.";
            });
        }

        public string SetEffect(int mode)
        {
            if (mode < 0 || mode > 15) return "Unknown effect.";
            if (!F0)
            {
                string err;
                Xfer(Frame55(0x21, 0, new byte[] { 3, 0, 0, 0, 0, 0, (byte)mode }), 800, out err);
                MouseConfig back = ReadConfig(out err);
                if (back != null && back.Light == mode) return null;
            }
            return WriteConfig(mode, -1, -1, -1, null) == null ? null : "The mouse didn't accept that effect.";
        }

        public string SetStageColor(int stage, Color c)
        {
            if (stage < 0 || stage > 5) return "Invalid stage.";
            return WriteBlock((d, o) =>
            {
                int p = 24 + o + 3 * stage;
                d[p] = c.R; d[p + 1] = c.G; d[p + 2] = c.B;
            }, back => back.Colors[stage].ToArgb() == Color.FromArgb(c.R, c.G, c.B).ToArgb()
                ? null : "The mouse didn't keep the colour - its firmware probably picks colours itself.");
        }

        public void Dispose() { Dev.Dispose(); }
    }
}
