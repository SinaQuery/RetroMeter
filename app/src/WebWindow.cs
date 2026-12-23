// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace RetroMeter
{
    /// <summary>What Program.cs needs from a window. WebWindow is the normal one, MainWindow the plain one
    /// for a PC where the 3D page can't run.</summary>
    public interface IMainView
    {
        Window Window { get; }
        void SaveNow();
    }

    /// <summary>The window with the live 3D RetroMeter. The page is in src\ui and is stored inside the program;
    /// it is drawn by WebView2, which is part of Windows 11. Nothing is loaded from the internet.</summary>
    public class WebWindow : IMainView
    {
#if TEST
        const int RestSeconds = 4;
#else
        const int RestSeconds = 30;
#endif
        const string Home = "https://retrometer.invalid/";     // a name that can't exist, answered only by Serve()

        readonly Settings settings;
        readonly Engine engine;
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        readonly DispatcherTimer live, saveTimer;
        WebView2 web;
        List<Metric> shownSensors;
        bool pageReady, failed;

        public Window Window { get; private set; }
        public WebView2 View { get { return web; } }

        /// <summary>The page can't be shown on this PC; use the plain window.</summary>
        public event Action Failed;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        static string DataFolder
        {
            get
            {
#if TEST
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "webview");
#else
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RetroMeter");
#endif
            }
        }

        /// <summary>Unpacks the small WebView2 loader and checks that Windows has WebView2.</summary>
        public static bool Available()
        {
            try
            {
                string file = Path.Combine(DataFolder, "WebView2Loader.dll");
                byte[] want = Resource("native.WebView2Loader.dll");
                Directory.CreateDirectory(DataFolder);
                if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(want)) File.WriteAllBytes(file, want);
                CoreWebView2Environment.SetLoaderDllFolderPath(DataFolder);
                return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString());
            }
            catch (Exception e) { Log.Write("3D window not available: " + e.Message); return false; }
        }

        static byte[] Resource(string name)
        {
            using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (r == null) return null;
                var m = new MemoryStream();
                r.CopyTo(m);
                return m.ToArray();
            }
        }

        public WebWindow(Settings s, Engine e)
        {
            settings = s; engine = e;
            Window = new Window
            {
                Title = "RetroMeter",
                Width = Math.Min(1340, SystemParameters.WorkArea.Width - 20),
                Height = Math.Min(910, SystemParameters.WorkArea.Height - 20),
                MinWidth = 820, MinHeight = 560,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0C, 0x11, 0x19))
            };
            Window.SourceInitialized += delegate
            {
                int on = 1;                                        // dark title bar
                DwmSetWindowAttribute(new WindowInteropHelper(Window).Handle, 20, ref on, 4);
            };
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            saveTimer.Tick += delegate { saveTimer.Stop(); settings.Save(); };
            live = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            live.Tick += delegate { SendLive(); };
            Window.IsVisibleChanged += delegate { ShownChanged(); };
        }

        async void Open()
        {
            try
            {
                web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x0C, 0x11, 0x19) };
                Window.Content = web;
                await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, DataFolder));
                var core = web.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsGeneralAutofillEnabled = false;
                core.Settings.IsPasswordAutosaveEnabled = false;
                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += Serve;
                core.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(Home, StringComparison.Ordinal)) e.Cancel = true; };
                core.NewWindowRequested += (s, e) => { e.Handled = true; };
                core.PermissionRequested += (s, e) => { e.State = CoreWebView2PermissionState.Deny; };
                core.WebMessageReceived += Received;
                core.ProcessFailed += (s, e) =>
                {
                    Log.Write("3D window: " + e.ProcessFailedKind);
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) Window.Dispatcher.BeginInvoke(new Action(Fail));
                    else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) { pageReady = false; core.Reload(); }
                };
                core.Navigate(Home + "index.html");
            }
            catch (Exception e) { Log.Write("3D window: " + e.Message); Fail(); }
        }

        void Fail()
        {
            if (failed) return;
            failed = true;
            live.Stop();
            if (Failed != null) Failed();
        }

        // The page exists only while the window is open: in the tray it uses no graphics power, and after
        // RestSeconds no memory either.
        int hides;
        async void ShownChanged()
        {
            if (failed) return;
            if (Window.IsVisible)
            {
                if (web == null) { var later = Window.Dispatcher.BeginInvoke(new Action(Open)); }
                else live.IsEnabled = pageReady;
                return;
            }
            live.Stop();
            int mine = ++hides;
            await Task.Delay(TimeSpan.FromSeconds(RestSeconds));
            if (Window.IsVisible || mine != hides || failed || web == null || !pageReady) return;
            pageReady = false;
            Window.Content = null;
            web.Dispose();
            web = null;
        }

        void Serve(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            byte[] data = null;
            string name = "";
            if (e.Request.Uri.StartsWith(Home, StringComparison.Ordinal))
            {
                name = new Uri(e.Request.Uri).AbsolutePath.TrimStart('/');
                data = Resource("ui." + name);
            }
            string type = name.EndsWith(".html") ? "text/html; charset=utf-8" : name.EndsWith(".css") ? "text/css; charset=utf-8"
                : name.EndsWith(".js") ? "text/javascript; charset=utf-8" : "application/octet-stream";
            var env = web.CoreWebView2.Environment;
            e.Response = data == null ? env.CreateWebResourceResponse(null, 404, "Not found", "")
                : env.CreateWebResourceResponse(new MemoryStream(data), 200, "OK", "Content-Type: " + type
                    + "\r\nContent-Security-Policy: default-src 'self'; img-src 'self' data: blob:; connect-src 'self' blob: data:");
        }

        // ---------- to the page ----------
        void Send(object message) { web.CoreWebView2.PostWebMessageAsJson(json.Serialize(message)); }

        static object SlotsOf(Page p) { return p.Slots.Select(s => new { m = s.Metric, l = s.Label }).ToArray(); }

        object Choices()
        {
            shownSensors = engine.Sensors.Metrics;
            return Metric.Common.Concat(shownSensors).Select(m => new { id = m.Id, n = m.Name, g = m.Group }).ToArray();
        }

        void SendInit()
        {
            Send(new
            {
                t = "init",
                choices = Choices(),
                settings = new
                {
                    pages = settings.Pages.Select(SlotsOf).ToArray(), effect = settings.Effect.ToString(), bright = settings.Brightness,
                    speed = settings.Speed, lcd = settings.LcdBacklight, tray = settings.CloseToTray, night = settings.DarkRoom
                },
                about = "RetroMeter " + Assembly.GetExecutingAssembly().GetName().Version.ToString(2) + ", created by Sina Jahanbakhsh. Sensors: LibreHardwareMonitor library "
                    + typeof(LibreHardwareMonitor.Hardware.Computer).Assembly.GetName().Version.ToString(3) + " (MPL 2.0), built in."
            });
            pageReady = true;
            live.IsEnabled = Window.IsVisible;
            SendLive();
        }

        void SendLive()
        {
            if (!pageReady || failed) return;
            try
            {
                if (!ReferenceEquals(engine.Sensors.Metrics, shownSensors)) Send(new { t = "choices", choices = Choices() });
                var s = engine.Now;
                string fw = s.Firmware.ToString("0.0", CultureInfo.InvariantCulture);
                bool old = s.Connected && s.Firmware < Engine.EffectsFirmware;
                Send(new
                {
                    t = "live", cpu = s.Cpu, gpu = s.Gpu, ram = s.Ram, disk = s.Disk, light = s.Backlight,
                    lines = s.Lines.Select(p => p.Select(Lcd.ForScreen).ToArray()).ToArray(),
                    on = s.Connected, old, page = s.Page, notice = Notice(s, old, fw),
                    status = s.Status + (s.Connected ? ", firmware " + fw : "")
                });
            }
            catch (Exception e) { Log.Write("3D window data: " + e.Message); live.Stop(); }
        }

        string Notice(Snapshot s, bool old, string fw)
        {
            if (!HardwareSensors.DriverInstalledOnce) return "CPU temperature and power need the PawnIO driver. Install it once from pawnio.eu, then restart RetroMeter.";
            if (!Program.IsAdmin) return "Without administrator rights, CPU temperature and power stay empty.";
            if (engine.Sensors.Error != null) return "The sensors could not start: " + engine.Sensors.Error;
            if (old) return "The board still has firmware " + fw + ". Breathing, Activity, Heartbeat, Candle and Slow blink need firmware 1.6, so they are off until the board is updated.";
            return "";
        }

        // ---------- from the page ----------
        void Received(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!e.Source.StartsWith(Home, StringComparison.Ordinal)) return;
            try
            {
                var m = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
                switch ((string)m["t"])
                {
                    case "hello": SendInit(); CheckAutoStart(); return;
                    case "ready": return;
                    case "error": Log.Write("3D page: " + m["v"]); return;
                    case "auto": SetAutoStart((bool)m["v"]); return;
                    case "slot":
                        var slot = settings.Pages[(int)m["page"]].Slots[(int)m["i"]];
                        string label = (string)m["l"];
                        slot.Metric = (string)m["m"];
                        slot.Label = label.Length > 12 ? label.Substring(0, 12) : label;
                        break;
                    case "reset":
                        int p = (int)m["page"];
                        settings.Pages[p] = Settings.DefaultPage(p);
                        Send(new { t = "page", page = p, slots = SlotsOf(settings.Pages[p]) });
                        break;
                    case "effect": settings.Effect = (Effect)Enum.Parse(typeof(Effect), (string)m["v"]); break;
                    case "bright": settings.Brightness = Math.Max(1, Math.Min(100, (int)m["v"])); break;
                    case "speed": settings.Speed = Math.Max(1, Math.Min(10, (int)m["v"])); break;
                    case "lcd": settings.LcdBacklight = (bool)m["v"]; break;
                    case "tray": settings.CloseToTray = (bool)m["v"]; break;
                    case "night": settings.DarkRoom = (bool)m["v"]; break;
                    default: return;
                }
                saveTimer.Stop(); saveTimer.Start();
            }
            catch (Exception x) { Log.Write("3D page message: " + x.Message); }
        }

        async void CheckAutoStart()
        {
            bool on = false;
            try { on = await Task.Run(() => AutoStart.IsOn()); }
            catch (Exception e) { Log.Write("start with Windows: " + e.Message); }
            Send(new { t = "auto", v = on, can = Program.IsAdmin });
        }

        async void SetAutoStart(bool on)
        {
            string error = null;
            try { await Task.Run(() => AutoStart.Set(on)); }
            catch (Exception e) { error = e.Message; }
            Send(new { t = "auto", v = error == null ? on : !on, can = Program.IsAdmin });
            if (error == null) return;
            Log.Write("start with Windows: " + error);
            MessageBox.Show(Window, "Windows didn't accept the start-up setting.\n\n" + error, "RetroMeter");
        }

        public void SaveNow() { saveTimer.Stop(); settings.Save(); }
    }
}
