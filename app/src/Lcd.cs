// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RetroMeter
{
    /// <summary>Turns values into 16-character LCD lines.</summary>
    public static class Lcd
    {
        public const int Width = 16;
        public const string Down = "\u0001", Up = "\u0002", Deg = "\u00DF";    // characters of the LCD and the firmware

        /// <summary>What a person sees for the characters the LCD draws itself.</summary>
        public static string ForScreen(string s) { return s.Replace(Down, "\u2193").Replace(Up, "\u2191").Replace(Deg, "\u00B0"); }

        static string FromUser(string s)
        {
            s = s.Replace("\u2193", Down).Replace("\u2191", Up).Replace("\u00B0", Deg);
            var b = new StringBuilder();
            foreach (char c in s)
                b.Append((c >= ' ' && c < 127) || Down[0] == c || Up[0] == c || Deg[0] == c ? c : '?');
            return b.ToString();
        }

        static string F(string format, double v) { return v.ToString(format, CultureInfo.InvariantCulture); }

        /// <summary>Bit rate in 6 characters, like "12.3Mb".</summary>
        static string Rate(double mbps)
        {
            string s = mbps < 0.9995 ? F("0", mbps * 1000) + "Kb" : mbps < 99.95 ? F("0.0", mbps) + "Mb"
                     : mbps < 999.5 ? F("0", mbps) + "Mb" : F("0.00", mbps / 1000) + "Gb";
            return s.PadLeft(6);
        }

        /// <summary>Amount of data in 6 characters, like "12.3GB".</summary>
        static string Size(double bytes)
        {
            double mb = bytes / 1e6, gb = mb / 1000;
            string s = mb < 999.5 ? F("0", mb) + "MB" : gb < 99.95 ? F("0.0", gb) + "GB"
                     : gb < 999.5 ? F("0", gb) + "GB" : F("0.00", gb / 1000) + "TB";
            return s.PadLeft(6);
        }

        public static string Value(Metric m, Dictionary<string, double> values, bool full)
        {
            if (m.Kind == Kind.None) return "";
            if (m.Kind == Kind.Time) return DateTime.Now.ToString(full ? "HH:mm:ss" : "HH:mm", CultureInfo.InvariantCulture);
            if (m.Kind == Kind.Date) return DateTime.Now.ToString(full ? "dd MMM yyyy" : "dd MMM", CultureInfo.InvariantCulture);
            double v;
            bool ok = values.TryGetValue(m.Id, out v);
            switch (m.Kind)
            {
                case Kind.Temp: return (ok ? F("0", v) : "--") + Deg + (full ? "C" : "");
                case Kind.Percent: return (ok ? F("0", v) : "--") + "%";
                case Kind.Power: return (ok ? F("0", v) : "--") + "W";
                case Kind.Clock: return (ok ? F(full ? "0.00" : "0.0", v / 1000) : "--") + (full ? "GHz" : "G");
                case Kind.Rate: return (ok ? Rate(v) : "    --") + (full ? "/s" : "");
                case Kind.Bytes: return ok ? Size(v) : "    --";
                case Kind.Gigabytes: return (ok ? F(v < 99.95 ? "0.0" : "0", v) : "--") + (full ? "GB" : "G");
                case Kind.Rpm: return (ok ? F("0", v) : "--") + (full ? "rpm" : "");
                case Kind.Volt: return (ok ? F("0.00", v) : "--") + "V";
                case Kind.Amp: return (ok ? F("0.0", v) : "--") + "A";
                case Kind.MegabytesPerSec: return (ok ? F(v < 9.95 ? "0.0" : "0", v) : "--") + (full ? "MB/s" : "MB");
                default: return "";
            }
        }

        static string Label(Slot s, Metric m, bool full)
        {
            return string.IsNullOrWhiteSpace(s.Label) ? FromUser(full ? m.Long : m.Short) : FromUser(s.Label.Trim());
        }

        static string Join(string label, string value, bool spaced)
        {
            bool gap = spaced && label.Length > 0 && label != Down && label != Up;
            return label + (gap ? " " : "") + value;
        }

        public static string Line(Slot a, Slot b, Func<string, Metric> find, Dictionary<string, double> values)
        {
            Metric ma = find(a.Metric), mb = find(b.Metric);
            if (ma.Kind == Kind.None && mb.Kind == Kind.None) return new string(' ', Width);
            if (ma.Kind == Kind.None || mb.Kind == Kind.None)
            {
                Slot s = ma.Kind == Kind.None ? b : a;                 // one value gets the whole line
                Metric m = ma.Kind == Kind.None ? mb : ma;
                string v = Value(m, values, true).Trim();
                string l = Label(s, m, true);
                int room = Width - v.Length - 1;
                if (l.Length > room) l = l.Substring(0, Math.Max(0, room));
                return Fit(l.PadRight(Width - v.Length) + v);
            }

            string va = Value(ma, values, false), vb = Value(mb, values, false);
            string la = Label(a, ma, false), lb = Label(b, mb, false);
            string left = Join(la, va, true), right = Join(lb, vb, true);
            if (left.Length + right.Length >= Width)
            {
                while (true)                                          // drop the inner spaces, then shorten the longer label
                {
                    left = Join(la, va, false); right = Join(lb, vb, false);
                    if (left.Length + right.Length < Width || la.Length + lb.Length == 0) break;
                    if (la.Length >= lb.Length) la = la.Substring(0, la.Length - 1);
                    else lb = lb.Substring(0, lb.Length - 1);
                }
            }
            return Fit(left + new string(' ', Math.Max(1, Width - left.Length - right.Length)) + right);
        }

        static string Fit(string s) { return s.Length > Width ? s.Substring(0, Width) : s.PadRight(Width); }
    }
}
