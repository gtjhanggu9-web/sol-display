using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using SolDisplay.Engine;
using SolDisplay.Net;
using SolDisplay.Streaming;

/// <summary>
/// Real-device test host for Galaxy Note9: creates a real 1920x1080 independent extended monitor,
/// shows a clean test-only window on it (never personal content), streams over TLS with discovery,
/// logs every mouse/keyboard event received from Note9, and restores the display cleanly on exit.
/// </summary>
internal static class Note9LiveHost
{
    private sealed class TestBoard : Form
    {
        public int ClickCount;
        public int FrameTick;
        public Point LastClick;
        private readonly Button targetBtn;
        private readonly Label infoLabel;
        private readonly Panel mover;

        public TestBoard(Rectangle bounds, Action<string> log)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            BackColor = Color.FromArgb(12, 59, 71);
            DoubleBuffered = true;

            var title = new Label
            {
                Text = "SOL DISPLAY — REAL INDEPENDENT EXTENDED MONITOR TEST (1920x1080)",
                ForeColor = Color.FromArgb(255, 178, 56),
                Font = new Font("Segoe UI", 28, FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(60, 70, bounds.Width - 120, 80)
            };
            Controls.Add(title);

            infoLabel = new Label
            {
                Text = "Waiting for Note9...",
                ForeColor = Color.White,
                Font = new Font("Consolas", 34, FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(60, 190, bounds.Width - 120, 120)
            };
            Controls.Add(infoLabel);

            targetBtn = new Button
            {
                Text = "TAP HERE FROM NOTE9 (CLICKS: 0)",
                BackColor = Color.FromArgb(255, 178, 56),
                ForeColor = Color.FromArgb(43, 26, 0),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 34, FontStyle.Bold),
                Bounds = new Rectangle(bounds.Width / 2 - 480, bounds.Height / 2 - 40, 960, 260)
            };
            targetBtn.Click += delegate
            {
                ClickCount++;
                LastClick = Cursor.Position;
                targetBtn.Text = "CLICK RECEIVED! COUNT: " + ClickCount;
                targetBtn.BackColor = Color.FromArgb(111, 211, 176);
                log("TOUCH_CLICK count=" + ClickCount + " pos=" + LastClick.X + "," + LastClick.Y);
            };
            Controls.Add(targetBtn);

            mover = new Panel { BackColor = Color.White, Bounds = new Rectangle(0, bounds.Height - 160, 120, 120) };
            Controls.Add(mover);
        }

        /// <summary>Changes the picture; called faster than 60 Hz so the content never limits the measured frame rate.</summary>
        public void Advance()
        {
            FrameTick++;
            mover.Left = FrameTick * 8 % (Width - mover.Width);
            if (FrameTick % 4 == 0)
                infoLabel.Text = "FRAME #" + FrameTick + "   |   " + DateTime.Now.ToString("HH:mm:ss.fff") + "   |   CLICKS: " + ClickCount;
            Update();
        }

        protected override bool ShowWithoutActivation { get { return true; } }
    }

    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

    [STAThread]
    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        int maxSeconds = args.Length > 0 ? int.Parse(args[0]) : 90;
        string logPath = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "sol-note9-host.log");
        string stopFile = args.Length > 2 ? args[2] : Path.Combine(Path.GetTempPath(), "sol-note9-host.stop");
        if (File.Exists(stopFile)) File.Delete(stopFile);

        Action<string> log = delegate(string line)
        {
            string entry = DateTime.Now.ToString("HH:mm:ss.fff") + " " + line;
            Console.WriteLine(entry);
            File.AppendAllText(logPath, entry + Environment.NewLine);
        };

        var output = VirtualDisplay.Find(true);
        if (output == null) { log("ERROR no Sol Display virtual monitor available"); return 2; }

        string dir = Path.Combine(Path.GetTempPath(), "sol-note9-" + Guid.NewGuid().ToString("N"));
        try
        {
            {
                string display = VirtualDisplay.Attach(output);
                DisplayModes.TryApply(display, 1920, 1080, 60);
                var outputs = ScreenCapture.ListOutputs();
                var d = outputs.First(o => o.DeviceName == display);
                var physical = outputs.First(o => o.DeviceName != display);
                log("EXTENDED_MONITOR_READY " + d);
                using (var board = new TestBoard(new Rectangle(d.Left, d.Top, d.Width, d.Height), log))
                {
                    board.Location = new Point(physical.Left, physical.Top);
                    board.Show();
                    board.Location = new Point(d.Left, d.Top);
                    if (Screen.FromHandle(board.Handle).DeviceName != display)
                        throw new InvalidOperationException("Test window did not move to the extended display");
                    log("WINDOW_MOVED_TO_EXTENDED_DISPLAY");
                    var store = new DeviceStore(dir, null);
                    var id = PcIdentity.LoadOrCreate(dir);
                    long totalFrames = 0, lastAcked = 0;
                    Channel live = null;
                    string dropFile = stopFile + ".drop";
                    using (var server = new SecureServer(id, store,
                        delegate(ApprovalRequest req)
                        {
                            log("PAIR_APPROVED platform=" + req.Platform);
                            return new ApprovalResult { Approved = true, AllowInput = true };
                        },
                        delegate(Channel ch, TrustedDevice dev)
                        {
                            log("SESSION_START device=" + dev.Name);
                            live = ch;
                            var sw = Stopwatch.StartNew();
                            var session = new StreamSession(ch, d.DeviceName, 60, 12000000,
                                delegate { return true; }, delegate { return true; });
                            var rate = new System.Threading.Timer(delegate(object state)
                            {
                                long acked = session.FramesAcknowledged;
                                log("RATE acked_fps=" + (acked - Interlocked.Exchange(ref lastAcked, acked)) / 5.0);
                            }, null, 5000, 5000);
                            try { session.Run(); }
                            finally
                            {
                                rate.Dispose();
                                Interlocked.Exchange(ref lastAcked, 0);
                                Interlocked.Add(ref totalFrames, session.FramesSent);
                                double secs = Math.Max(0.1, sw.Elapsed.TotalSeconds);
                                log(string.Format("SESSION_END frames={0} ack={1} duration={2:F1}s avg_fps={3:F1}",
                                    session.FramesSent, session.FramesAcknowledged, secs, session.FramesSent / secs));
                            }
                        }, null))
                    {
                        server.Start(IPAddress.Loopback, 47820);
                        log("HOST_LISTENING address=127.0.0.1 port=" + server.Port);
                        var clock = Stopwatch.StartNew();
                        while (clock.Elapsed.TotalSeconds < maxSeconds && !File.Exists(stopFile))
                        {
                            if (live != null && File.Exists(dropFile))
                            {
                                File.Delete(dropFile);
                                log("CONNECTION_DROPPED_BY_TEST");
                                live.Dispose();
                                live = null;
                            }
                            board.Advance();
                            Application.DoEvents();
                            Thread.Sleep(8);
                        }
                        log("HOST_STOPPING clicks=" + board.ClickCount + " total_frames=" + Interlocked.Read(ref totalFrames));
                    }
                }
            }
        }
        finally
        {
            VirtualDisplay.Detach(output);
            if (Directory.Exists(dir)) try { Directory.Delete(dir, true); } catch { }
            if (File.Exists(stopFile)) try { File.Delete(stopFile); } catch { }
            log("CLEANUP_DONE outputs=" + ScreenCapture.ListOutputs().Count);
        }
        return 0;
    }
}
