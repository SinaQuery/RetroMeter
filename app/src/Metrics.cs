// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32.SafeHandles;

namespace RetroMeter
{
    public enum Kind { None, Temp, Percent, Power, Clock, Rate, Bytes, Gigabytes, Rpm, Volt, Amp, MegabytesPerSec, Time, Date }

    /// <summary>One value the LCD can show.</summary>
    public class Metric
    {
        public string Id { get; set; }
        public string Name { get; set; }        // in the drop-down
        public string Group { get; set; }       // drop-down heading
        public string Short { get; set; }       // LCD label when two values share a line
        public string Long { get; set; }        // LCD label when the value has the whole line
        public Kind Kind { get; set; }
        public override string ToString() { return Name; }

        public Metric() { }
        public Metric(string id, string name, string shortLabel, string longLabel, Kind kind)
        {
            Id = id; Name = name; Short = shortLabel; Long = longLabel; Kind = kind; Group = "Common";
        }

        public static readonly Metric Empty = new Metric("", "(empty)", "", "", Kind.None);

        public static readonly Metric[] Common =
        {
            Empty,
            new Metric("cpu_temp", "CPU temperature", "CPU", "CPU temp", Kind.Temp),
            new Metric("cpu", "CPU load", "CPU", "CPU load", Kind.Percent),
            new Metric("cpu_power", "CPU power", "CPU", "CPU power", Kind.Power),
            new Metric("cpu_clock", "CPU clock (average)", "CPU", "CPU clk", Kind.Clock),
            new Metric("gpu_temp", "GPU temperature", "GPU", "GPU temp", Kind.Temp),
            new Metric("gpu", "GPU load", "GPU", "GPU load", Kind.Percent),
            new Metric("gpu_power", "GPU power", "GPU", "GPU power", Kind.Power),
            new Metric("gpu_clock", "GPU clock", "GPU", "GPU clk", Kind.Clock),
            new Metric("ram", "RAM used (%)", "RAM", "RAM used", Kind.Percent),
            new Metric("ram_used_gb", "RAM used (GB)", "RAM", "RAM used", Kind.Gigabytes),
            new Metric("nvme_temp", "SSD temperature", "SSD", "SSD temp", Kind.Temp),
            new Metric("disk_busy", "Disk activity", "DSK", "Disk busy", Kind.Percent),
            new Metric("disk", "Disk speed", "DSK", "Disk", Kind.MegabytesPerSec),
            new Metric("net_down", "Download speed", Lcd.Down, "Down", Kind.Rate),
            new Metric("net_up", "Upload speed", Lcd.Up, "Up", Kind.Rate),
            new Metric("net_rx_total", "Downloaded since start-up", Lcd.Down, "Downloaded", Kind.Bytes),
            new Metric("net_tx_total", "Uploaded since start-up", Lcd.Up, "Uploaded", Kind.Bytes),
            new Metric("time", "Time of day", "", "Time", Kind.Time),
            new Metric("date", "Date", "", "Date", Kind.Date),
        };
    }

    /// <summary>CPU load, RAM, network and disk straight from Windows. No administrator rights needed.</summary>
    public class SystemMetrics
    {
        [StructLayout(LayoutKind.Sequential)]
        class MemoryStatus
        {
            public uint Length = 64;
            public uint Load;
            public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus m);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint create, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, int inSize, byte[] outBuf, int outSize, out int returned, IntPtr overlapped);

        const uint IOCTL_DISK_PERFORMANCE = 0x70020;

        class DiskState { public long Bytes, Idle, Query; }

        long idle0, kernel0, user0;
        bool haveCpu;
        readonly Dictionary<string, long[]> net = new Dictionary<string, long[]>();
        readonly Dictionary<int, DiskState> disks = new Dictionary<int, DiskState>();
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        double last;

        public void Read(Dictionary<string, double> m)
        {
            double now = clock.Elapsed.TotalSeconds, dt = Math.Max(now - last, 1e-3);
            last = now;
            ReadCpu(m);
            ReadMemory(m);
            ReadNetwork(m, dt);
            ReadDisks(m, dt);
        }

        void ReadCpu(Dictionary<string, double> m)
        {
            long idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return;
            long total = (kernel - kernel0) + (user - user0);      // kernel time includes idle time
            if (haveCpu && total > 0)
                m["cpu"] = Math.Max(0, Math.Min(100, 100.0 * (total - (idle - idle0)) / total));
            idle0 = idle; kernel0 = kernel; user0 = user; haveCpu = true;
        }

        static void ReadMemory(Dictionary<string, double> m)
        {
            var s = new MemoryStatus();
            if (!GlobalMemoryStatusEx(s) || s.TotalPhys == 0) return;
            double used = s.TotalPhys - s.AvailPhys;
            m["ram"] = used * 100 / s.TotalPhys;
            m["ram_used_gb"] = used / (1 << 30);
        }

        void ReadNetwork(Dictionary<string, double> m, double dt)
        {
            long down = 0, up = 0, rx = 0, tx = 0;
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback
                    || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel || n.Description.Contains("Hyper-V")) continue;
                IPInterfaceStatistics s;
                try { s = n.GetIPStatistics(); } catch (NetworkInformationException) { continue; }
                long[] old;
                if (net.TryGetValue(n.Id, out old))
                {
                    down += Math.Max(0, s.BytesReceived - old[0]);
                    up += Math.Max(0, s.BytesSent - old[1]);
                }
                net[n.Id] = new[] { s.BytesReceived, s.BytesSent };
                rx += s.BytesReceived; tx += s.BytesSent;
            }
            m["net_down"] = down * 8 / dt / 1e6;
            m["net_up"] = up * 8 / dt / 1e6;
            m["net_rx_total"] = rx;
            m["net_tx_total"] = tx;
        }

        void ReadDisks(Dictionary<string, double> m, double dt)
        {
            double bytes = 0, busy = 0;
            var buf = new byte[96];
            for (int i = 0; i < 16; i++)
            {
                using (var h = CreateFile(@"\\.\PhysicalDrive" + i, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    int got;
                    if (h.IsInvalid || !DeviceIoControl(h, IOCTL_DISK_PERFORMANCE, IntPtr.Zero, 0, buf, buf.Length, out got, IntPtr.Zero))
                    {
                        disks.Remove(i);
                        continue;
                    }
                }
                var s = new DiskState
                {
                    Bytes = BitConverter.ToInt64(buf, 0) + BitConverter.ToInt64(buf, 8),
                    Idle = BitConverter.ToInt64(buf, 32),
                    Query = BitConverter.ToInt64(buf, 56)
                };
                DiskState o;
                if (disks.TryGetValue(i, out o))
                {
                    bytes += Math.Max(0, s.Bytes - o.Bytes);
                    if (s.Query > o.Query)
                        busy = Math.Max(busy, 100.0 * (1 - (double)(s.Idle - o.Idle) / (s.Query - o.Query)));
                }
                disks[i] = s;
            }
            m["disk"] = bytes / dt / 1e6;
            m["disk_busy"] = Math.Max(0, Math.Min(100, busy));
        }
    }

    /// <summary>The built-in LibreHardwareMonitor library, updated once a second on its own thread.</summary>
    public class HardwareSensors
    {
        volatile Dictionary<string, double> values = new Dictionary<string, double>();
        volatile List<Metric> metrics = new List<Metric>();
        volatile bool stop;
        Thread thread;

        public Dictionary<string, double> Values { get { return values; } }
        public List<Metric> Metrics { get { return metrics; } }
        public string Error { get; private set; }
        public string GpuName { get; private set; }
        public bool Ready { get; private set; }

        public static bool DriverInstalled
        {
            get { try { return LibreHardwareMonitor.PawnIo.PawnIo.IsInstalled; } catch (Exception) { return false; } }
        }

        public static readonly bool DriverInstalledOnce = DriverInstalled;      // checked once at start-up

        public void Start()
        {
            thread = new Thread(Run) { IsBackground = true, Name = "sensors" };
            thread.Start();
        }

        public void Stop()
        {
            stop = true;
            if (thread != null) thread.Join(4000);
        }

        void Run()
        {
            var pc = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true, IsStorageEnabled = true };
            try { pc.Open(); }
            catch (Exception e) { Error = e.Message; Log.Write("sensor start: " + e); return; }
            var failed = new HashSet<string>();
            try
            {
                while (!stop)
                {
                    var all = new List<ISensor>();
                    foreach (var h in pc.Hardware.ToArray()) Update(h, all, failed);
                    Publish(all);
                    Ready = true;
                    for (int i = 0; i < 10 && !stop; i++) Thread.Sleep(100);
                }
            }
            finally
            {
                try { pc.Close(); } catch (Exception e) { Log.Write("sensor stop: " + e.Message); }
            }
        }

        static void Update(IHardware h, List<ISensor> all, HashSet<string> failed)
        {
            try
            {
                h.Update();
                all.AddRange(h.Sensors);
                foreach (var s in h.SubHardware) Update(s, all, failed);
            }
            catch (Exception e)
            {
                if (failed.Add(h.Name)) Log.Write("sensor " + h.Name + ": " + e.Message);     // once per device
            }
        }

        static bool IsGpu(HardwareType t)
        {
            return t == HardwareType.GpuNvidia || t == HardwareType.GpuAmd || t == HardwareType.GpuIntel;
        }

        static double? Pick(IEnumerable<ISensor> candidates, params string[] prefer)
        {
            var list = candidates.ToList();
            foreach (var want in prefer)
                foreach (var s in list)
                    if (s.Name.ToLowerInvariant().Contains(want)) return s.Value;
            return list.Count > 0 ? list[0].Value : null;
        }

        void Publish(List<ISensor> all)
        {
            var v = new Dictionary<string, double>();
            var list = all.Where(s => s.Value.HasValue && !float.IsNaN(s.Value.Value) && !float.IsInfinity(s.Value.Value)).ToList();
            Action<string, double?> put = (k, x) => { if (x.HasValue) v[k] = x.Value; };

            // ----- the "Common" values -----
            var cpu = list.Where(s => s.Hardware.HardwareType == HardwareType.Cpu).ToList();
            var cpuTemps = cpu.Where(s => s.SensorType == SensorType.Temperature && s.Value > 0 && !s.Name.Contains("Distance"));
            put("cpu_temp", Pick(cpuTemps, "package", "tctl/tdie", "tdie", "tctl", "core average", "ccd1", "core #1"));
            put("cpu_power", Pick(cpu.Where(s => s.SensorType == SensorType.Power && s.Value > 0), "package", "cores"));   // 0 W = no driver access
            var cores = cpu.Where(s => s.SensorType == SensorType.Clock && s.Name.ToLowerInvariant().Contains("core #")
                                       && !s.Name.ToLowerInvariant().Contains("effective")).ToList();
            if (cores.Count > 0) v["cpu_clock"] = cores.Average(s => (double)s.Value.Value);

            foreach (var type in new[] { HardwareType.GpuNvidia, HardwareType.GpuAmd, HardwareType.GpuIntel })
            {
                var g = list.Where(s => s.Hardware.HardwareType == type).ToList();
                if (g.Count == 0) continue;
                g = g.Where(s => s.Hardware == g[0].Hardware).ToList();
                GpuName = g[0].Hardware.Name;
                put("gpu", Pick(g.Where(s => s.SensorType == SensorType.Load), "gpu core", "d3d 3d"));
                put("gpu_temp", Pick(g.Where(s => s.SensorType == SensorType.Temperature), "gpu core", "gpu temperature", "hot spot"));
                put("gpu_power", Pick(g.Where(s => s.SensorType == SensorType.Power), "gpu package", "gpu power", "gpu board", "gpu core"));
                put("gpu_clock", Pick(g.Where(s => s.SensorType == SensorType.Clock), "gpu core"));
                double w;                                              // Intel graphics here always says 0 W: no real reading
                if (type == HardwareType.GpuIntel && v.TryGetValue("gpu_power", out w) && w <= 0) v.Remove("gpu_power");
                break;
            }

            var drives = list.Where(s => s.Hardware.HardwareType == HardwareType.Storage && s.SensorType == SensorType.Temperature && !IsLimit(s)).ToList();
            var nvme = drives.Where(s => s.Identifier.ToString().Contains("/nvme")).ToList();
            put("nvme_temp", Pick(nvme.Count > 0 ? nvme : drives, "composite", "temperature"));

            // ----- every other sensor -----
            var found = new List<Metric>();
            foreach (var s in list)
            {
                var kind = KindOf(s.SensorType);
                if (kind == Kind.None || IsLimit(s) || s.Name.Trim() == "D3D") continue;     // unnamed Intel graphics engines
                string id = "s:" + s.Identifier;
                if (v.ContainsKey(id)) continue;
                double x = s.Value.Value;
                if (s.SensorType == SensorType.SmallData) x /= 1024;           // MB -> GB
                if (s.SensorType == SensorType.Throughput) x /= 1e6;           // B/s -> MB/s
                v[id] = x;
                string name = s.Name.Trim();
                found.Add(new Metric
                {
                    Id = id,
                    Name = name + " (" + TypeName(s.SensorType) + ")",
                    Group = s.Hardware.Name,
                    Short = ShortName(name),
                    Long = name,
                    Kind = kind
                });
            }
            values = v;
            var old = metrics;
            if (old.Count != found.Count || !old.Select(m => m.Id).SequenceEqual(found.Select(m => m.Id))) metrics = found;
        }

        static bool IsLimit(ISensor s)
        {
            string n = s.Name;
            return n.Contains("Limit") || n.Contains("Distance") || n.Contains("Resolution") || n.Contains("Threshold")
                || n.StartsWith("Warning") || n.StartsWith("Critical");
        }

        static string ShortName(string name)
        {
            string letters = new string(name.Where(char.IsLetter).Take(3).ToArray()).ToUpperInvariant();
            string digits = new string(name.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
            return digits.Length > 0 && digits.Length < 3 ? letters.Substring(0, Math.Min(letters.Length, 1)) + digits : letters;
        }

        static Kind KindOf(SensorType t)
        {
            switch (t)
            {
                case SensorType.Temperature: return Kind.Temp;
                case SensorType.Load:
                case SensorType.Control:
                case SensorType.Level: return Kind.Percent;
                case SensorType.Power: return Kind.Power;
                case SensorType.Clock: return Kind.Clock;
                case SensorType.Fan: return Kind.Rpm;
                case SensorType.Voltage: return Kind.Volt;
                case SensorType.Current: return Kind.Amp;
                case SensorType.Data:
                case SensorType.SmallData: return Kind.Gigabytes;
                case SensorType.Throughput: return Kind.MegabytesPerSec;
                default: return Kind.None;
            }
        }

        static string TypeName(SensorType t)
        {
            switch (t)
            {
                case SensorType.Control: return "fan control";
                case SensorType.Fan: return "fan speed";
                case SensorType.SmallData: return "data";
                case SensorType.Throughput: return "speed";
                default: return t.ToString().ToLowerInvariant();
            }
        }
    }
}
