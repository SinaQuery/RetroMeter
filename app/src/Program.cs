// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("RetroMeter")]
[assembly: AssemblyProduct("RetroMeter")]
[assembly: AssemblyDescription("PC monitor for the RetroMeter meters, LCD and lights")]
[assembly: AssemblyCompany("Sina Jahanbakhsh")]
[assembly: AssemblyCopyright("Created by Sina Jahanbakhsh")]
[assembly: AssemblyVersion("2.0.1.0")]

namespace RetroMeter
{
    public static class Program
    {
        static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>();
        public static readonly bool IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

#if TEST
        const string Copy = "Test";             // may run beside the real app
#else
        const string Copy = "";
#endif

        [STAThread]
        public static void Main(string[] args)
        {
            // The libraries are stored inside this program, so it is a single file.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                lock (loaded)
                {
                    Assembly a;
                    if (loaded.TryGetValue(name, out a)) return a;
                    using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("lib." + name + ".dll"))
                    {
                        if (r == null) return null;
                        var b = new byte[r.Length];
                        for (int n = 0; n < b.Length;) n += r.Read(b, n, b.Length - n);
                        return loaded[name] = Assembly.Load(b);
                    }
                }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("crash: " + e.ExceptionObject);
            Run(args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]      // keeps the library types out of Main, before the handler above is set
        static void Run(string[] args)
        {
            bool first;
            using (var only = new Mutex(true, @"Local\RetroMeterApp" + Copy, out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\RetroMeterShow" + Copy))
            {
                if (!first) { show.Set(); return; }      // already running: bring its window up instead
                var settings = Settings.Load();
                var engine = new Engine(settings);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher));
                IMainView main = null;
                bool leaving = false;

                Action open = () =>
                {
                    main.Window.Show();
                    if (main.Window.WindowState == WindowState.Minimized) main.Window.WindowState = WindowState.Normal;
                    main.Window.Activate();
                };
                Action exit = () => { leaving = true; app.Shutdown(); };

                using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
                using (var tray = new Forms.NotifyIcon { Icon = icon, Text = "RetroMeter", Visible = true })
                {
                    var picture = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                        System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    var menu = new Forms.ContextMenuStrip();
                    menu.Items.Add("Open RetroMeter", null, delegate { open(); });
                    menu.Items.Add("Exit", null, delegate { exit(); });
                    tray.ContextMenuStrip = menu;
                    tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };

                    Action<IMainView> use = view =>
                    {
                        main = view;
                        view.Window.Icon = picture;
                        view.Window.Closing += (s, e) =>
                        {
                            if (leaving || view != main) return;
                            if (settings.CloseToTray) { e.Cancel = true; view.Window.Hide(); }
                            else { leaving = true; app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); }
                        };
                    };
                    if (Array.IndexOf(args, "--plain") < 0 && WebWindow.Available())
                    {
                        var web = new WebWindow(settings, engine);
                        web.Failed += delegate
                        {
                            bool shown = web.Window.IsVisible;
                            use(new MainWindow(settings, engine));
                            web.Window.Close();
                            if (shown) open();
                        };
                        use(web);
                    }
                    else use(new MainWindow(settings, engine));
                    app.SessionEnding += delegate { leaving = true; };
                    var wait = ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke(open); }, null, -1, false);

                    engine.Start();
                    bool hidden = Array.IndexOf(args, "--tray") >= 0;
                    app.Startup += delegate { if (!hidden) open(); };
#if TEST
                    app.Startup += delegate { TestHooks.Attach(main, engine, args, exit); };
#endif
                    app.Run();
                    wait.Unregister(null);
                    tray.Visible = false;
                }
                main.SaveNow();
                engine.Stop();
            }
        }
    }

    /// <summary>"Start with Windows": a scheduled task at sign-in, because it can start the app with
    /// administrator rights without asking every time.</summary>
    public static class AutoStart
    {
        const string Name = "RetroMeter";

        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

        static string Schtasks(string arguments, bool mustWork)
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = Process.Start(info))
            {
                var error = p.StandardError.ReadToEndAsync();
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode == 0) return output;
                if (mustWork) throw new InvalidOperationException(error.Result.Trim());
                return null;
            }
        }

        public static bool IsOn()
        {
            string xml = Schtasks("/Query /TN " + Name + " /XML", false);
            return xml != null && xml.IndexOf(SecurityElement.Escape(Exe), StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static void Set(bool on)
        {
            if (!on) { Schtasks("/Delete /F /TN " + Name, true); return; }
            string user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name);
            string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n"
                + "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
                + "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId></LogonTrigger></Triggers>"
                + "<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
                + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>"
                + "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>"
                + "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(Exe) + "</Command><Arguments>--tray</Arguments></Exec></Actions></Task>";
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, xml, Encoding.Unicode);
                Schtasks("/Create /F /TN " + Name + " /XML \"" + file + "\"", true);
            }
            finally { File.Delete(file); }
        }
    }
}
