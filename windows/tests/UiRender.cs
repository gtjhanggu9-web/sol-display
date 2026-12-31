using System;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SolDisplay.App;
using SolDisplay.Net;

/// <summary>Renders the app's own windows to PNG without showing them or capturing the desktop.</summary>
internal static class UiRender
{
    private static void Save(Window w, double width, double height, string path)
    {
        var root = (FrameworkElement)w.Content;
        var size = new Size(width, height);
        root.InvalidateMeasure();
        root.InvalidateArrange();
        Thickness m = root.Margin;
        root.Width = width - m.Left - m.Right; if (!double.IsInfinity(height)) root.Height = height;
        root.Measure(size);
        double h = double.IsInfinity(height) ? root.DesiredSize.Height : height;
        root.Arrange(new Rect(0, 0, width, h));
        root.UpdateLayout();
        var page = new DrawingVisual();
        using (var dc = page.RenderOpen())
        {
            dc.DrawRectangle(w.Background, null, new Rect(0, 0, width, h));
            dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(m.Left, m.Top, width - m.Left - m.Right, h - m.Top - m.Bottom));
        }
        var bmp = new RenderTargetBitmap((int)width, (int)h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(page);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var f = File.Create(path)) png.Save(f);
    }

    [STAThread]
    private static void Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        string lang = args.Length > 1 ? args[1] : "ko";
        // "ios" shows Apple device names, for App Store pictures.
        bool ios = args.Length > 2 && args[2] == "ios";
        string device = ios ? "iPhone 15" : "Galaxy Note9", platform = ios ? "ios" : "android";
        Directory.CreateDirectory(outDir);
        string dir = Path.Combine(Path.GetTempPath(), "sol-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "lang.txt"), lang);
        new Application();
        try
        {
            var store = new DeviceStore(dir, null);
            store.Trust("1", device, platform, true);
            store.Trust("2", ios ? "iPad" : "Galaxy Tab", platform, false);
            var w = new MainWindow(dir, IPAddress.Loopback, 0);
            // RFC 5737 TEST-NET-1 documentation IP only; never expose a real LAN IP.
            ((System.Windows.Controls.TextBlock)((FrameworkElement)w.Content).FindName("Address")).Text = "192.0.2.10";
            foreach (bool dark in new[] { false, true })
            {
                Theme.Apply(w.Resources, dark);
                Save(w, 1040, 740, Path.Combine(outDir, dark ? "main-dark.png" : "main-light.png"));
            }
            w.ShowQrForPreview("192.0.2.10");
            Theme.Apply(w.Resources, true);
            Save(w, 1040, 740, Path.Combine(outDir, "main-qr.png"));
            w.Close();
            var a = new ApprovalWindow(new ApprovalRequest { DeviceName = device, Platform = platform, Address = "192.0.2.20", Code = "482913" }, lang);
            Theme.Apply(a.Resources, false);
            Save(a, 460, double.PositiveInfinity, Path.Combine(outDir, "approval.png"));
            Console.WriteLine("rendered");
        }
        finally { Directory.Delete(dir, true); }
    }
}
