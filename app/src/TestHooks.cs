// RetroMeter. Creator: Sina Jahanbakhsh
#if TEST
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;

namespace RetroMeter
{
    /// <summary>Only in the test build (build.ps1 -Test): RetroMeter-test.exe --shot file.png seconds [--js script.js]
    /// runs the script in the page (its result goes to file.png.js.txt), saves a picture of the window and a
    /// text dump of what it shows, then exits. --plain uses the plain window.</summary>
    static class TestHooks
    {
        public static async void Attach(IMainView main, Engine engine, string[] args, Action exit)
        {
            int i = Array.IndexOf(args, "--shot"), j = Array.IndexOf(args, "--js");
            if (i < 0) return;
            string file = args[i + 1];
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(double.Parse(args[i + 2])));
                var web = main as WebWindow;
                if (web != null)
                {
                    var core = web.View.CoreWebView2;
                    if (j >= 0)
                    {
                        // ExecuteScriptAsync can't wait for a promise, so the script leaves its result in window.testResult
                        await core.ExecuteScriptAsync("(async()=>{" + File.ReadAllText(args[j + 1]) + "})().then(r=>window.testResult=r===undefined?'ok':r,e=>window.testResult='ERROR '+e)");
                        string r = "null";
                        for (int n = 0; n < 600 && r == "null"; n++) { await Task.Delay(100); r = await core.ExecuteScriptAsync("window.testResult"); }
                        File.WriteAllText(file + ".js.txt", r);
                    }
                    using (var f = File.Create(file)) await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
                }
                else
                {
                    var root = (FrameworkElement)main.Window.Content;
                    var b = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    var back = new DrawingVisual();
                    using (var dc = back.RenderOpen()) dc.DrawRectangle(main.Window.Background, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
                    b.Render(back); b.Render(root);
                    var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b));
                    using (var f = File.Create(file)) png.Save(f);
                }
                var s = engine.Now;
                File.WriteAllText(file + ".txt", string.Format("status={0} connected={1} fw={2} page={3}\ncpu={4:0} gpu={5:0} ram={6:0} light={7} disk={8}\n{9}\n\n{10}",
                    s.Status, s.Connected, s.Firmware, s.Page, s.Cpu, s.Gpu, s.Ram, s.Backlight, s.Disk,
                    string.Join("\n", s.Lines.SelectMany(l => l).Select(l => "|" + Lcd.ForScreen(l) + "|")),
                    string.Join("\n", engine.Sensors.Values.Where(v => !v.Key.StartsWith("s:")).Select(v => v.Key + "=" + v.Value))));
            }
            catch (Exception e) { File.WriteAllText(file + ".error.txt", e.ToString()); }
            exit();
        }
    }
}
#endif
