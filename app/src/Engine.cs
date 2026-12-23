// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace RetroMeter
{
    /// <summary>What the board shows right now. Replaced as a whole, never changed, so the window can read it freely.</summary>
    public class Snapshot
    {
        public double Cpu, Gpu, Ram;                    // 0..100
        public string[][] Lines = Enumerable.Range(0, 3).Select(i => new[] { new string(' ', 16), new string(' ', 16) }).ToArray();
        public int Backlight;                           // the F value, 0..255
        public int Disk;                                // the D value, 0..1000
        public bool Connected;
        public string Status = "Starting...";
        public double Firmware;
        public int Page = -1;
    }

    /// <summary>Reads the sensors and feeds the board five times a second.</summary>
    public class Engine
    {
        public const double EffectsFirmware = 1.6;
        const int PeriodMs = 200;

        readonly Settings settings;
        readonly SystemMetrics system = new SystemMetrics();
        readonly Dictionary<string, Metric> common = Metric.Common.ToDictionary(m => m.Id);
        Dictionary<string, Metric> sensorIndex = new Dictionary<string, Metric>();
        List<Metric> indexed;
        Thread thread;
        volatile bool stop;
        volatile Snapshot now = new Snapshot();

        public readonly HardwareSensors Sensors = new HardwareSensors();
        public Snapshot Now { get { return now; } }

        public Engine(Settings s) { settings = s; }

        public void Start()
        {
            Sensors.Start();
            thread = new Thread(Run) { IsBackground = true, Name = "board" };
            thread.Start();
        }

        public void Stop()
        {
            stop = true;
            if (thread != null) thread.Join(3000);
            Sensors.Stop();
        }

        Metric Find(string id)
        {
            Metric m;
            if (common.TryGetValue(id, out m) || sensorIndex.TryGetValue(id, out m)) return m;
            return new Metric(id, id, "", "No sensor", Kind.Percent);      // saved sensor that this PC no longer has: "--"
        }

        void Run()
        {
            var dev = new Device();
            string status = "Looking for the board...";
            Thread connecting = null;
            var retryAt = DateTime.MinValue;
            int sentCap = -1, sentLcd = -1;
            var capChanged = DateTime.MinValue; int capSeen = -1;

            while (!stop)
            {
                var started = DateTime.UtcNow;
                try
                {
                    var snap = Build();
                    if (connecting != null && !connecting.IsAlive)
                    {
                        connecting = null;
                        if (dev.Connected) { sentCap = -1; sentLcd = -1; }
                        else retryAt = DateTime.UtcNow.AddSeconds(3);
                    }
                    if (connecting == null && !dev.Connected && DateTime.UtcNow >= retryAt)
                    {
                        connecting = new Thread(() =>                      // waits for the board without stopping the display
                        {
                            try { dev.Connect(() => stop); }
                            catch (Exception e) { status = e.Message; }
                        }) { IsBackground = true, Name = "connect" };
                        connecting.Start();
                    }
                    else if (connecting == null && dev.Connected)
                    {
                        var b = new StringBuilder();
                        // The brightness limit is stored in the board's flash, so wait until the slider rests.
                        int cap = settings.Brightness;
                        if (cap != capSeen) { capSeen = cap; capChanged = DateTime.UtcNow; }
                        if (cap != sentCap && (sentCap < 0 || (DateTime.UtcNow - capChanged).TotalMilliseconds > 350)) { b.Append("X " + cap + "\n"); sentCap = cap; }
                        int lcd = settings.LcdBacklight ? 1 : 0;
                        if (lcd != sentLcd) { b.Append("B " + lcd + "\n"); sentLcd = lcd; }
                        b.Append(Encode(snap, dev.Firmware));
                        try
                        {
                            dev.Send(b.ToString());
                            status = "Connected on " + dev.PortName;
                        }
                        catch (Exception e)
                        {
                            Log.Write("board link: " + e.Message);
                            dev.Dispose();
                            status = "Connection lost. Trying again...";
                            retryAt = DateTime.UtcNow.AddSeconds(2);
                        }
                    }
                    snap.Connected = connecting == null && dev.Connected;
                    snap.Firmware = dev.Firmware;
                    snap.Page = snap.Connected ? dev.Page : -1;
                    snap.Status = status;
                    now = snap;
                }
                catch (Exception e) { Log.Write("update: " + e); Thread.Sleep(1000); }
                int left = PeriodMs - (int)(DateTime.UtcNow - started).TotalMilliseconds;
                if (left > 0) Thread.Sleep(left);
            }
            if (connecting != null) connecting.Join(1500);
            dev.Dispose();
        }

        Snapshot Build()
        {
            var v = new Dictionary<string, double>(Sensors.Values);
            system.Read(v);
            var list = Sensors.Metrics;
            if (!ReferenceEquals(list, indexed)) { sensorIndex = list.ToDictionary(m => m.Id); indexed = list; }

            var s = new Snapshot { Cpu = Get(v, "cpu"), Gpu = Get(v, "gpu"), Ram = Get(v, "ram") };
            for (int p = 0; p < 3; p++)
            {
                var slots = settings.Pages[p].Slots;
                s.Lines[p] = new[] { Lcd.Line(slots[0], slots[1], Find, v), Lcd.Line(slots[2], slots[3], Find, v) };
            }

            double load = Math.Max(s.Cpu, s.Gpu) / 100;
            switch (settings.Effect)
            {
                case Effect.Load: s.Backlight = (int)(50 + 205 * Clamp(load)); break;
                case Effect.Temperature:
                    double t = Math.Max(Get(v, "cpu_temp"), Get(v, "gpu_temp"));
                    s.Backlight = (int)(30 + 225 * Clamp((t - 35) / 50)); break;     // 35 C dim .. 85 C full
                case Effect.Pulse: s.Backlight = (int)(255 * Clamp(load)); break;
                case Effect.Off: s.Backlight = 0; break;
                default: s.Backlight = 255; break;
            }

            double mbs = Get(v, "disk");                                             // DISK light, same rule as the script
            s.Disk = mbs < 0.01 ? 0 : (int)Math.Max(50, Math.Min(1000, 1000 * Math.Max(Get(v, "disk_busy") / 60, mbs / 50)));
            return s;
        }

        string Encode(Snapshot s, double firmware)
        {
            var b = new StringBuilder();
            b.AppendFormat("M {0} {1} {2}\n", Permille(s.Gpu), Permille(s.Ram), Permille(s.Cpu));   // this order: see the firmware
            for (int p = 0; p < 3; p++)
                for (int l = 0; l < 2; l++)
                    b.Append("L" + (2 * p + l + 1) + " " + s.Lines[p][l] + "\n");
            if (firmware >= EffectsFirmware) b.Append("E " + Mode(settings.Effect) + " " + settings.Speed + "\n");
            b.Append("F " + s.Backlight + "\nD " + s.Disk + "\n");
            return b.ToString();
        }

        /// <summary>Number of the effect in the firmware; 0 = the board just follows the F value.</summary>
        public static int Mode(Effect e)
        {
            switch (e)
            {
                case Effect.Breathing: return 1;
                case Effect.Heartbeat: return 2;
                case Effect.Candle: return 3;
                case Effect.Blink: return 4;
                case Effect.Pulse: return 5;
                default: return 0;
            }
        }

        static double Get(Dictionary<string, double> v, string k) { double x; return v.TryGetValue(k, out x) ? x : 0; }
        static double Clamp(double x) { return Math.Max(0, Math.Min(1, x)); }
        static int Permille(double percent) { return (int)Math.Round(1000 * Clamp(percent / 100)); }
    }

    /// <summary>The same light curves as effectLevel() in the firmware, for the preview in the window.</summary>
    public class LightPreview
    {
        double phase, candle = 0.7, candleTo = 0.7, hold, level;
        readonly Random random = new Random();

        public double Step(Effect e, int speed, int backlight, double dt)
        {
            int mode = Engine.Mode(e);
            double sp = speed / 5.0, f = backlight / 255.0;
            double rate = mode == 1 ? 0.25 : mode == 2 ? 0.9 : mode == 4 ? 0.7 : mode == 5 ? 0.2 + f : 0;
            phase += rate * sp * dt; phase -= Math.Floor(phase);
            double wave = 0.5 - 0.5 * Math.Cos(phase * 2 * Math.PI), want;
            switch (mode)
            {
                case 1: want = 0.04 + 0.96 * wave * wave; break;
                case 2:
                    double a = (phase - 0.12) / 0.055, b = (phase - 0.36) / 0.075;
                    want = 0.08 + 0.92 * Math.Exp(-a * a) + 0.55 * Math.Exp(-b * b); break;
                case 3:
                    hold -= dt;
                    if (hold <= 0)
                    {
                        candleTo = random.Next(100) < 12 ? random.Next(20, 45) / 100.0 : random.Next(55, 101) / 100.0;
                        hold = random.Next(40, 160) / 1000.0 / sp;
                    }
                    candle += (candleTo - candle) * Math.Min(1, dt * 14 * sp);
                    want = candle; break;
                case 4: want = phase < 0.5 ? 1 : 0; break;
                case 5: want = 0.12 + 0.88 * wave * wave; break;
                default: want = f; break;
            }
            double max = (mode == 0 ? 0.39 : 6) * dt;
            level += Math.Max(-max, Math.Min(max, Math.Min(1, want) - level));
            return level;
        }
    }
}
