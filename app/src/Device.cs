// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace RetroMeter
{
    /// <summary>USB serial link to the ESP32-C3. The protocol is described at the top of the firmware's main.cpp.</summary>
    public class Device : IDisposable
    {
        static readonly Encoding Latin1 = Encoding.GetEncoding(28591);
        SerialPort port;
        string rx = "";

        public string PortName { get; private set; }
        public double Firmware { get; private set; }
        public int Page { get; private set; }            // page on the LCD now, -1 = not known
        public bool Connected { get { return port != null; } }

        public Device() { Page = -1; }

        /// <summary>COM ports of plugged-in Espressif USB devices.</summary>
        static List<string> FindPorts()
        {
            var present = new HashSet<string>(SerialPort.GetPortNames(), StringComparer.OrdinalIgnoreCase);
            var found = new List<string>();
            using (var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB"))
            {
                if (usb == null) return found;
                foreach (var id in usb.GetSubKeyNames().Where(n => n.StartsWith("VID_303A", StringComparison.OrdinalIgnoreCase)))
                    using (var dev = usb.OpenSubKey(id))
                        foreach (var inst in dev.GetSubKeyNames())
                            using (var p = dev.OpenSubKey(inst + @"\Device Parameters"))
                            {
                                var name = p == null ? null : p.GetValue("PortName") as string;
                                if (name != null && present.Contains(name) && !found.Contains(name)) found.Add(name);
                            }
            }
            return found;
        }

        /// <summary>Connects to the first port that answers as a RetroMeter; throws IOException with a readable reason.</summary>
        public void Connect(Func<bool> cancelled)
        {
            var ports = FindPorts();
            if (ports.Count == 0) throw new IOException("RetroMeter not found. Check its USB cable.");
            string reason = null;
            foreach (var name in ports)
            {
                SerialPort p = null;
                try
                {
                    // DTR and RTS stay off: on this chip they are the reset and boot-mode lines, and switching
                    // them while opening or closing can leave the board stuck in upload mode.
                    p = new SerialPort(name, 115200) { Encoding = Latin1, NewLine = "\n", ReadTimeout = 300, WriteTimeout = 1000, DtrEnable = false, RtsEnable = false };
                    p.Open();
                    GC.SuppressFinalize(p.BaseStream);      // unplugging the cable must not crash the app later
                    if (Identify(p, cancelled)) { port = p; PortName = name; return; }
                    reason = name + " doesn't answer as a RetroMeter.";
                }
                catch (UnauthorizedAccessException) { reason = name + " is in use by another program. Close the RetroMeter script."; }
                catch (IOException e) { reason = name + ": " + e.Message; }
                catch (TimeoutException) { reason = name + " doesn't respond. Unplug the USB cable and plug it in again."; }
                catch (InvalidOperationException e) { reason = name + ": " + e.Message; }
                Close(p);
            }
            throw new IOException(reason);
        }

        bool Identify(SerialPort p, Func<bool> cancelled)
        {
            // A running board answers at once. A starting one needs about 3 s; one that stays silent is restarted once.
            Page = -1; rx = "";
            var end = DateTime.UtcNow.AddSeconds(10);
            var restart = DateTime.UtcNow.AddSeconds(4);
            var ask = DateTime.MinValue;
            while (DateTime.UtcNow < end && !cancelled())
            {
                if (DateTime.UtcNow >= restart)
                {
                    p.RtsEnable = true; Thread.Sleep(100); p.RtsEnable = false;
                    restart = DateTime.MaxValue;
                }
                if (DateTime.UtcNow >= ask)
                {
                    try { p.Write("?\n"); } catch (TimeoutException) { p.DiscardOutBuffer(); }
                    ask = DateTime.UtcNow.AddMilliseconds(700);
                }
                string line;
                try { line = p.ReadLine().Trim(); } catch (TimeoutException) { continue; }
                if (!line.StartsWith("RETROMETER")) { ParseLine(line); continue; }
                double v;
                double.TryParse(line.Substring(10).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
                Firmware = v;
                return true;
            }
            return false;
        }

        void ParseLine(string line)
        {
            int n;
            if (line.StartsWith("PAGE ") && int.TryParse(line.Substring(5), out n) && n >= 0 && n <= 2) Page = n;
        }

        public void Send(string text)
        {
            port.Write(text);
            if (port.BytesToRead > 0) rx += port.ReadExisting();
            int i;
            while ((i = rx.IndexOf('\n')) >= 0) { ParseLine(rx.Substring(0, i).Trim()); rx = rx.Substring(i + 1); }
            if (rx.Length > 500) rx = "";
        }

        static void Close(SerialPort p)
        {
            if (p == null) return;
            try { p.Dispose(); } catch (Exception) { }     // an unplugged port can throw while closing
        }

        public void Dispose() { var p = port; port = null; Page = -1; Close(p); }
    }
}
