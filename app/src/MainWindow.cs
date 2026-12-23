// RetroMeter. Creator: Sina Jahanbakhsh
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace RetroMeter
{
    /// <summary>The plain window, for a PC where WebWindow can't run. Fills the window from MainWindow.xaml
    /// and connects it to the settings and the engine.</summary>
    public class MainWindow : IMainView
    {
        class EffectInfo { public Effect Effect; public string Name, Note; }

        static readonly EffectInfo[] EffectList =
        {
            new EffectInfo { Effect = Effect.Load, Name = "PC load", Note = "Gets brighter when the CPU or GPU is busy." },
            new EffectInfo { Effect = Effect.Steady, Name = "Steady", Note = "Always at the brightness you set." },
            new EffectInfo { Effect = Effect.Temperature, Name = "Temperature", Note = "Dim when the PC is cool, bright when it is hot." },
            new EffectInfo { Effect = Effect.Breathing, Name = "Breathing", Note = "Slowly fades in and out." },
            new EffectInfo { Effect = Effect.Pulse, Name = "Activity pulse", Note = "Breathes, and speeds up when the PC is busy." },
            new EffectInfo { Effect = Effect.Heartbeat, Name = "Heartbeat", Note = "Two quick beats, then a pause." },
            new EffectInfo { Effect = Effect.Candle, Name = "Candle", Note = "Flickers softly like a flame." },
            new EffectInfo { Effect = Effect.Blink, Name = "Slow blink", Note = "Switches on and off." },
            new EffectInfo { Effect = Effect.Off, Name = "Off", Note = "The four LEDs stay dark." },
        };

        readonly Settings settings;
        readonly Engine engine;
        readonly LightPreview light = new LightPreview();
        readonly DispatcherTimer timer, saveTimer;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly MeterView[] meters;
        readonly ComboBox[] combos = new ComboBox[4];
        readonly TextBox[] labels = new TextBox[4];
        readonly RadioButton[] pages;
        readonly Dictionary<Effect, RadioButton> effects = new Dictionary<Effect, RadioButton>();
        readonly TextBlock lcd1, lcd2, status, pageNote, effectNote, notice, brightText, speedText;
        readonly Slider speed;
        readonly Border lcdGlass;
        List<Metric> shownSensors;
        List<Metric> choices = new List<Metric>();
        int page, devicePage = -1;
        bool loading;
        double last;

        public Window Window { get; private set; }

        T Get<T>(string name) where T : class { return (T)Window.FindName(name); }

        public MainWindow(Settings s, Engine e)
        {
            settings = s; engine = e;
            using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                Window = (Window)XamlReader.Load(xaml);

            Window.Height = Math.Min(970, SystemParameters.WorkArea.Height - 20);
            lcd1 = Get<TextBlock>("Lcd1"); lcd2 = Get<TextBlock>("Lcd2");
            status = Get<TextBlock>("StatusText"); pageNote = Get<TextBlock>("PageNote");
            effectNote = Get<TextBlock>("EffectNote"); notice = Get<TextBlock>("NoticeText");
            brightText = Get<TextBlock>("BrightText"); speedText = Get<TextBlock>("SpeedText");
            lcdGlass = Get<Border>("LcdGlass"); speed = Get<Slider>("Speed");

            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            saveTimer.Tick += delegate { saveTimer.Stop(); settings.Save(); };

            var grid = Get<Grid>("Meters");
            meters = new[] { new MeterView("CPU"), new MeterView("GPU"), new MeterView("RAM") };
            for (int i = 0; i < 3; i++) { Grid.SetColumn(meters[i].View, i * 2); grid.Children.Add(meters[i].View); }

            pages = new[] { Get<RadioButton>("Page0"), Get<RadioButton>("Page1"), Get<RadioButton>("Page2") };
            BuildSlots();
            BuildLighting();
            BuildAppCard();
            for (int i = 0; i < 3; i++) { int p = i; pages[i].Checked += delegate { ShowPage(p); }; }
            RefreshChoices();
            pages[0].IsChecked = true;

            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            timer.Tick += delegate { Tick(); };
            Window.IsVisibleChanged += delegate { timer.IsEnabled = Window.IsVisible; };
        }

        void Changed() { if (!loading) { saveTimer.Stop(); saveTimer.Start(); } }

        // ---------- LCD card ----------
        void BuildSlots()
        {
            var grid = Get<Grid>("Slots");
            string[] names = { "Line 1, left", "Line 1, right", "Line 2, left", "Line 2, right" };
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
                panel.Children.Add(new TextBlock { Text = names[i], Margin = new Thickness(0, 0, 0, 5) });
                var combo = combos[i] = new ComboBox();
                AutomationProperties.SetName(combo, names[i] + " value");
                combo.GroupStyle.Add(GroupHeading());
                combo.SelectionChanged += delegate
                {
                    var m = combo.SelectedItem as Metric;
                    if (loading || m == null) return;
                    var slot = settings.Pages[page].Slots[n];
                    slot.Metric = m.Id;
                    slot.Label = "";                       // a label belongs to the value it was typed for
                    loading = true; labels[n].Text = ""; loading = false;
                    Changed();
                };
                panel.Children.Add(combo);

                var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                var caption = new TextBlock { Text = "Label", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                caption.Foreground = (Brush)Window.FindResource("Quiet");
                row.Children.Add(caption);
                var box = labels[i] = new TextBox { MaxLength = 12, ToolTip = "Leave empty for the automatic label" };
                AutomationProperties.SetName(box, names[i] + " label");
                box.TextChanged += delegate
                {
                    if (loading) return;
                    settings.Pages[page].Slots[n].Label = box.Text;
                    Changed();
                };
                row.Children.Add(box);
                panel.Children.Add(row);

                Grid.SetColumn(panel, (i % 2) * 2);
                Grid.SetRow(panel, i / 2);
                grid.Children.Add(panel);
            }

            var back = Get<CheckBox>("LcdLight");
            back.IsChecked = settings.LcdBacklight;
            back.Click += delegate { settings.LcdBacklight = back.IsChecked == true; Changed(); };
            Get<Button>("ResetPage").Click += delegate { settings.Pages[page] = Settings.DefaultPage(page); ShowPage(page); Changed(); };
        }

        GroupStyle GroupHeading()
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            text.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            text.SetValue(TextBlock.FontSizeProperty, 12.0);
            text.SetValue(TextBlock.ForegroundProperty, Window.FindResource("Quiet"));
            text.SetValue(FrameworkElement.MarginProperty, new Thickness(12, 9, 12, 4));
            return new GroupStyle { HeaderTemplate = new DataTemplate { VisualTree = text } };
        }

        void RefreshChoices()
        {
            shownSensors = engine.Sensors.Metrics;
            choices = Metric.Common.Concat(shownSensors).ToList();
            ShowPage(page);
        }

        void ShowPage(int p)
        {
            page = p;
            loading = true;
            for (int i = 0; i < 4; i++)
            {
                var slot = settings.Pages[p].Slots[i];
                var items = choices;
                var selected = items.FirstOrDefault(m => m.Id == slot.Metric);
                if (selected == null)                                   // saved sensor that isn't there (yet)
                {
                    selected = new Metric(slot.Metric, "Sensor not found", "", "", Kind.Percent) { Group = "Saved" };
                    items = choices.Concat(new[] { selected }).ToList();
                }
                var view = new ListCollectionView(items);
                view.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
                combos[i].ItemsSource = view;
                combos[i].SelectedItem = selected;
                labels[i].Text = slot.Label;
            }
            loading = false;
        }

        // ---------- lighting card ----------
        void BuildLighting()
        {
            var panel = Get<WrapPanel>("Effects");
            foreach (var info in EffectList)
            {
                var x = info;
                var b = new RadioButton { Content = x.Name, GroupName = "effect", Style = (Style)Window.FindResource("Chip") };
                b.Checked += delegate
                {
                    settings.Effect = x.Effect;
                    effectNote.Text = x.Note;
                    speed.IsEnabled = Engine.Mode(x.Effect) != 0;
                    Changed();
                };
                effects[x.Effect] = b;
                panel.Children.Add(b);
            }
            loading = true;
            effects[settings.Effect].IsChecked = true;
            var bright = Get<Slider>("Bright");
            bright.Value = settings.Brightness; brightText.Text = settings.Brightness + "%";
            speed.Value = settings.Speed; speedText.Text = settings.Speed.ToString();
            bright.ValueChanged += delegate { settings.Brightness = (int)Math.Round(bright.Value); brightText.Text = settings.Brightness + "%"; Changed(); };
            speed.ValueChanged += delegate { settings.Speed = (int)Math.Round(speed.Value); speedText.Text = settings.Speed.ToString(); Changed(); };
            loading = false;
        }

        // ---------- app card ----------
        void BuildAppCard()
        {
            var tray = Get<CheckBox>("ToTray");
            tray.IsChecked = settings.CloseToTray;
            tray.Click += delegate { settings.CloseToTray = tray.IsChecked == true; Changed(); };

            var auto = Get<CheckBox>("AutoStart");
            auto.IsEnabled = false;
            var ui = TaskScheduler.FromCurrentSynchronizationContext();
            Task.Factory.StartNew(() => AutoStart.IsOn()).ContinueWith(t =>
            {
                auto.IsChecked = !t.IsFaulted && t.Result;
                auto.IsEnabled = Program.IsAdmin;
            }, ui);
            auto.Click += delegate
            {
                bool on = auto.IsChecked == true;
                auto.IsEnabled = false;
                Task.Factory.StartNew(() => AutoStart.Set(on)).ContinueWith(t =>
                {
                    auto.IsEnabled = true;
                    if (!t.IsFaulted) return;
                    auto.IsChecked = !on;
                    Log.Write("start with Windows: " + t.Exception.InnerException.Message);
                    MessageBox.Show(Window, "Windows didn't accept the start-up setting.\n\n" + t.Exception.InnerException.Message, "RetroMeter");
                }, ui);
            };

            Get<TextBlock>("About").Text = "RetroMeter " + Assembly.GetExecutingAssembly().GetName().Version.ToString(2)
                + ", created by Sina Jahanbakhsh. Sensors: LibreHardwareMonitor library "
                + typeof(LibreHardwareMonitor.Hardware.Computer).Assembly.GetName().Version.ToString(3) + " (MPL 2.0), built in.";
        }

        // ---------- live view ----------
        void Tick()
        {
            double t = clock.Elapsed.TotalSeconds, dt = Math.Min(0.1, t - last);
            last = t;
            var s = engine.Now;
            if (!ReferenceEquals(engine.Sensors.Metrics, shownSensors) && !combos.Any(c => c.IsDropDownOpen) && !labels.Any(l => l.IsKeyboardFocused))
                RefreshChoices();

            double glow = light.Step(settings.Effect, settings.Speed, s.Backlight, dt) * Math.Pow(settings.Brightness / 100.0, 0.6);
            meters[0].Show(s.Cpu, glow, dt); meters[1].Show(s.Gpu, glow, dt); meters[2].Show(s.Ram, glow, dt);

            lcd1.Text = Lcd.ForScreen(s.Lines[page][0]);
            lcd2.Text = Lcd.ForScreen(s.Lines[page][1]);
            lcdGlass.Opacity = settings.LcdBacklight ? 1 : 0.45;

            string st = s.Status + (s.Connected ? ", firmware " + s.Firmware.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "");
            if (status.Text != st) status.Text = st;
            ((Ellipse)Window.FindName("StatusDot")).Fill = s.Connected ? Brushes.LimeGreen : Brushes.Orange;

            if (s.Page != devicePage)                                    // follow the switch on the box
            {
                devicePage = s.Page;
                if (devicePage >= 0) pages[devicePage].IsChecked = true;
            }
            pageNote.Text = devicePage < 0 ? "The switch on the box picks one of these three pages."
                : devicePage == page ? "This page is on the LCD now." : "Move the switch on the box to see this page on the LCD.";

            bool oldBoard = s.Connected && s.Firmware < Engine.EffectsFirmware;
            string n = "";
            if (!HardwareSensors.DriverInstalledOnce) n = "CPU temperature and power need the PawnIO driver. Install it once from pawnio.eu, then restart RetroMeter.";
            else if (!Program.IsAdmin) n = "Without administrator rights, CPU temperature and power stay empty.";
            else if (engine.Sensors.Error != null) n = "The sensors could not start: " + engine.Sensors.Error;
            else if (oldBoard) n = "The board still has firmware " + s.Firmware.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + ". Breathing, Activity pulse, Heartbeat, Candle and Slow blink need firmware 1.6, so they are switched off until the board is updated.";
            foreach (var x in effects) x.Value.IsEnabled = !oldBoard || Engine.Mode(x.Key) == 0;
            notice.Text = n;
            Get<Border>("Notice").Visibility = n == "" ? Visibility.Collapsed : Visibility.Visible;
        }

        public void SaveNow() { saveTimer.Stop(); settings.Save(); }
    }

    /// <summary>A small drawing of one of the analog meters, with its backlight.</summary>
    class MeterView
    {
        public readonly Border View;
        readonly RotateTransform needle = new RotateTransform(-45, 150, 150);
        readonly Border lit;
        double shown;

        public MeterView(string name)
        {
            var c = new Canvas { Width = 300, Height = 170, ClipToBounds = true };
            var ink = new SolidColorBrush(Color.FromRgb(0x2B, 0x22, 0x16));
            var red = new SolidColorBrush(Color.FromRgb(0xB3, 0x2A, 0x1E));
            c.Children.Add(Arc(118, 0, 80, ink));
            c.Children.Add(Arc(118, 80, 100, red));
            for (int v = 0; v <= 100; v += 10)
            {
                bool big = v % 20 == 0;
                Point a = At(118, v), b = At(big ? 130 : 125, v);
                c.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = v >= 80 ? red : ink, StrokeThickness = big ? 2 : 1.2 });
                if (!big) continue;
                var t = new TextBlock { Text = v.ToString(), Width = 40, TextAlignment = TextAlignment.Center, FontSize = 13, Foreground = v >= 80 ? red : ink };
                Point p = At(142, v);
                Canvas.SetLeft(t, p.X - 20); Canvas.SetTop(t, p.Y - 10);
                c.Children.Add(t);
            }
            var label = new TextBlock { Text = name, Width = 100, TextAlignment = TextAlignment.Center, FontFamily = new FontFamily("Georgia"), FontSize = 20, FontWeight = FontWeights.Bold, Foreground = ink };
            Canvas.SetLeft(label, 100); Canvas.SetTop(label, 82);
            c.Children.Add(label);
            c.Children.Add(new Line { X1 = 150, Y1 = 150, X2 = 150, Y2 = 26, Stroke = Brushes.Black, StrokeThickness = 2, RenderTransform = needle });
            var hub = new Ellipse { Width = 26, Height = 26, Fill = ink };
            Canvas.SetLeft(hub, 137); Canvas.SetTop(hub, 137);
            c.Children.Add(hub);

            lit = new Border { CornerRadius = new CornerRadius(6), Background = new RadialGradientBrush(Color.FromRgb(0xFF, 0xF0, 0xC4), Color.FromRgb(0xF2, 0xBE, 0x62)) { Center = new Point(0.5, 0.9), GradientOrigin = new Point(0.5, 1), RadiusX = 0.9, RadiusY = 1.1 } };
            var face = new Grid();
            face.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(Color.FromRgb(0x8C, 0x82, 0x70)) });
            face.Children.Add(lit);
            face.Children.Add(new Viewbox { Child = c, Margin = new Thickness(8, 8, 8, 0) });
            View = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(9), Padding = new Thickness(6), Child = face };
            AutomationProperties.SetName(View, name + " meter");
        }

        static double Angle(double v) { return -45 + 0.9 * v; }

        static Point At(double r, double v)
        {
            double a = Angle(v) * Math.PI / 180;
            return new Point(150 + r * Math.Sin(a), 150 - r * Math.Cos(a));
        }

        static Path Arc(double r, double from, double to, Brush brush)
        {
            var f = new PathFigure { StartPoint = At(r, from) };
            f.Segments.Add(new ArcSegment(At(r, to), new Size(r, r), 0, false, SweepDirection.Clockwise, true));
            return new Path { Data = new PathGeometry(new[] { f }), Stroke = brush, StrokeThickness = 2.5 };
        }

        public void Show(double value, double glow, double dt)
        {
            shown += (value - shown) * Math.Min(1, dt * (value > shown ? 12 : 5));
            needle.Angle = Angle(Math.Max(0, Math.Min(100, shown)));
            lit.Opacity = Math.Max(0, Math.Min(1, glow));
        }
    }
}
