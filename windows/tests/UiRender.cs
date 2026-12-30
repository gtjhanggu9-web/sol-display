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
        string dir = Path.Combine(Path.GetTempPath(), "sol-ui-" + Guid.NewGuid().ToString("N"));
        new Application();
        try
        {
            var store = new DeviceStore(dir, null);
            store.Trust("1", "Galaxy Note9", "android", true);
            store.Trust("2", "iPhone XS", "ios", false);
            var w = new MainWindow(dir, IPAddress.Loopback, 0);
            // Pictures must never show this PC's real address.
            ((System.Windows.Controls.TextBlock)((FrameworkElement)w.Content).FindName("Address")).Text = "192.168.0.10";
            foreach (bool dark in new[] { false, true })
            {
                Theme.Apply(w.Resources, dark);
                Save(w, 1000, 700, Path.Combine(args[0], dark ? "main-dark.png" : "main-light.png"));
            }
            w.Close();
            var a = new ApprovalWindow(new ApprovalRequest { DeviceName = "Galaxy Note9", Platform = "android", Address = "192.168.0.20", Code = "482913" });
            Save(a, 440, double.PositiveInfinity, Path.Combine(args[0], "approval.png"));
            Console.WriteLine("rendered");
        }
        finally { Directory.Delete(dir, true); }
    }
}
