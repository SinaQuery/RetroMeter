// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace RetroMeter
{
    public class Slot
    {
        public string Metric = "";
        public string Label = "";            // empty = automatic
        public Slot() { }
        public Slot(string metric) { Metric = metric; }
    }

    public class Page
    {
        public Slot[] Slots;                 // line 1 left, line 1 right, line 2 left, line 2 right
        public Page() { }
        public Page(string a, string b, string c, string d)
        {
            Slots = new[] { new Slot(a), new Slot(b), new Slot(c), new Slot(d) };
        }
    }

    public enum Effect { Steady, Load, Temperature, Breathing, Heartbeat, Candle, Blink, Pulse, Off }

    public class Settings
    {
        public Page[] Pages;                 // 0 = switch centre, 1 = left, 2 = right (the firmware's numbers)
        public Effect Effect = Effect.Load;
        public int Brightness = 60;          // percent
        public int Speed = 5;                // 1..10
        public bool LcdBacklight = true;
        public bool CloseToTray = true;
        public bool DarkRoom = false;        // the 3D view with the room light off

        public static Page DefaultPage(int i)
        {
            switch (i)
            {
                case 1: return new Page("net_down", "net_up", "net_rx_total", "net_tx_total");
                case 2: return new Page("cpu_power", "gpu_power", "cpu_clock", "gpu_clock");
                default: return new Page("cpu_temp", "gpu_temp", "nvme_temp", "");
            }
        }

        static string FilePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RetroMeter.settings.xml"); } }

        public static Settings Load()
        {
            Settings s = null;
            try
            {
                if (File.Exists(FilePath))
                    using (var f = File.OpenRead(FilePath)) s = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(f);
            }
            catch (Exception e) { Log.Write("settings: " + e.Message); }
            return (s ?? new Settings()).Repair();
        }

        Settings Repair()
        {
            var old = Pages ?? new Page[0];
            Pages = Enumerable.Range(0, 3).Select(i =>
                i < old.Length && old[i] != null && old[i].Slots != null && old[i].Slots.Length == 4 && old[i].Slots.All(x => x != null)
                    ? old[i] : DefaultPage(i)).ToArray();
            foreach (var x in Pages.SelectMany(p => p.Slots)) { x.Metric = x.Metric ?? ""; x.Label = x.Label ?? ""; }
            Brightness = Math.Max(1, Math.Min(100, Brightness));
            Speed = Math.Max(1, Math.Min(10, Speed));
            return this;
        }

        public void Save()
        {
            try
            {
                string tmp = FilePath + ".tmp";
                using (var f = File.Create(tmp)) new XmlSerializer(typeof(Settings)).Serialize(f, this);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e) { Log.Write("save settings: " + e.Message); }
        }
    }

    public static class Log
    {
        static readonly object gate = new object();
        public static void Write(string text)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RetroMeter.log");
                lock (gate)
                {
                    if (File.Exists(path) && new FileInfo(path).Length > 200000) File.Delete(path);
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + Environment.NewLine);
                }
            }
            catch (Exception) { }            // logging must never stop the app
        }
    }
}
