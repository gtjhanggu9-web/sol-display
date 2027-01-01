using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using SolDisplay.Engine;
using SolDisplay.Net;
using SolDisplay.Streaming;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Sol Display")]
[assembly: AssemblyProduct("Sol Display")]
[assembly: AssemblyCompany("Sol Studio")]
[assembly: AssemblyVersion("1.0.2.0")]

namespace SolDisplay.App
{
    public static class Theme
    {
        public static void Apply(ResourceDictionary r, bool dark)
        {
            Set(r, "Page", dark ? "#0A1519" : "#FFFFFF");
            Set(r, "Surface", dark ? "#101E23" : "#F1F5F5");
            Set(r, "Control", dark ? "#22373E" : "#DFE8E9");
            Set(r, "Ink", dark ? "#EAF2F3" : "#0B2229");
            Set(r, "Muted", dark ? "#9DB2B7" : "#51666C");
            Set(r, "Accent", dark ? "#FFB238" : "#0F6275");
            Set(r, "Sun", "#FFB238");
            Set(r, "Live", "#7FE3C0");
            Set(r, "Alert", "#FF9C8A");
            Set(r, "Good", dark ? "#6FD3B0" : "#0F7A5A");
            Set(r, "Danger", dark ? "#FF9C8A" : "#B3361F");
        }

        private static void Set(ResourceDictionary r, string key, string color)
        {
            r[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        public static bool SystemIsDark()
        {
            object v = Registry.GetValue("HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "AppsUseLightTheme", 1);
            return v is int && (int)v == 0;
        }
    }

    public sealed class MainWindow : Window
    {
        public const int Port = 47820;
        private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run", RunName = "SolDisplay";
        private readonly string dataFolder;
        private readonly X509Certificate2 identity;
        private readonly string fingerprintHex;
        private readonly DeviceStore store;
        private readonly SecureServer server;
        private readonly Dictionary<string, int> connected = new Dictionary<string, int>();
        private readonly FrameworkElement view;
        private volatile string selectedDisplay;
        private Forms.NotifyIcon tray;
        private bool exiting;
        private readonly ExtraMonitor extra;
        private DisplayTarget sessionVirtualDisplay;
        private readonly DiscoveryResponder discovery;
        private DisplayTarget spareOutput;
        private string lang;
        private string localIp;
        private QrTicket activeQr;
        private DispatcherTimer qrTimer;
        private bool updatingRes;
        private string lastEvent = "";

        public MainWindow(string dataFolder, IPAddress listen, int port)
        {
            this.dataFolder = dataFolder;
            lang = LoadLanguage(dataFolder) ?? WinStrings.DetectSystemLanguage();
            Title = "Sol Display";
            Width = 1040; Height = 740; MinWidth = 880; MinHeight = 580;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Theme.Apply(Resources, Theme.SystemIsDark());
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                view = (FrameworkElement)XamlReader.Load(s);
            Content = view;
            Get<Image>("Picture").Source = Picture("two-screens.png");
            Icon = Get<Image>("Mark").Source = Picture("mark.png");
            SetResourceReference(BackgroundProperty, "Page");

            store = new DeviceStore(dataFolder, null);
            identity = PcIdentity.LoadOrCreate(dataFolder);
            fingerprintHex = BitConverter.ToString(PcIdentity.Fingerprint(identity)).Replace("-", "").ToLowerInvariant();
            extra = new ExtraMonitor(dataFolder);
            extra.CleanUpAfterCrash();
            DisconnectVirtualDisplay(VirtualDisplay.Find(true));

            Get<Button>("Extend").Click += delegate { ToggleExtra(); };
            Get<Button>("InstallDriver").Click += delegate { ToggleVirtualDriver(); };
            Get<Button>("QrToggle").Click += delegate { ToggleQr(); };
            Get<Button>("QrRefresh").Click += delegate { RefreshQr(); };
            Get<ComboBox>("ResolutionBox").SelectionChanged += OnResolutionChanged;

            var langBox = Get<ComboBox>("LangBox");
            foreach (var kv in WinStrings.Languages) langBox.Items.Add(new ComboBoxItem { Content = kv.Value, Tag = kv.Key });
            SelectLanguageItem();
            langBox.SelectionChanged += delegate
            {
                var item = langBox.SelectedItem as ComboBoxItem;
                if (item != null && item.Tag is string && (string)item.Tag != lang)
                {
                    lang = (string)item.Tag;
                    SaveLanguage(dataFolder, lang);
                    ApplyLanguage();
                }
            };

            server = new SecureServer(identity, store, Approve, Serve, null);
            server.Log = delegate(string ev)
            {
                lastEvent = DateTime.Now.ToString("HH:mm:ss") + "  " + ev;
                Dispatcher.BeginInvoke(new Action(delegate { Get<TextBlock>("EventDiag").Text = lastEvent; }));
            };

            ShowAddress();
            ApplyLanguage();
            try
            {
                server.Start(listen, port);
                if (!IPAddress.IsLoopback(listen)) discovery = DiscoveryResponder.TryStart(listen, DiscoveryResponder.DefaultPort, server.Port);
                SetStatus(T("waiting"), "Sun");
            }
            catch (SocketException)
            {
                SetStatus(string.Format(T("port_busy"), port), "Alert");
            }

            Get<Button>("Copy").Click += delegate
            {
                try
                {
                    Clipboard.SetText(Get<TextBlock>("Address").Text);
                    Get<Button>("Copy").Content = T("copied");
                    var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                    t.Tick += delegate { t.Stop(); Get<Button>("Copy").Content = T("copy"); };
                    t.Start();
                }
                catch (ExternalException) { }
            };
            var auto = Get<CheckBox>("AutoStart");
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) auto.IsChecked = k != null && k.GetValue(RunName) != null;
            auto.Click += delegate { SetAutoStart(auto.IsChecked == true); };
            SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
            SystemEvents.UserPreferenceChanged += OnPreferences;
        }

        private string T(string key) { return WinStrings.Get(lang, key); }

        private static string LoadLanguage(string folder)
        {
            string p = System.IO.Path.Combine(folder, "lang.txt");
            if (!File.Exists(p)) return null;
            string s = File.ReadAllText(p).Trim();
            return s.Length > 0 ? s : null;
        }

        private static void SaveLanguage(string folder, string code)
        {
            try { Directory.CreateDirectory(folder); File.WriteAllText(System.IO.Path.Combine(folder, "lang.txt"), code); }
            catch (IOException) { }
        }

        private void SelectLanguageItem()
        {
            var box = Get<ComboBox>("LangBox");
            foreach (ComboBoxItem item in box.Items)
                if (string.Equals(item.Tag as string, lang, StringComparison.OrdinalIgnoreCase)) { box.SelectedItem = item; break; }
        }

        private void ApplyLanguage()
        {
            FlowDirection = WinStrings.IsRtl(lang) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            Get<TextBlock>("AddrLabel").Text = T("addr_label");
            Get<Button>("Copy").Content = T("copy");
            Get<Button>("QrToggle").Content = Get<Border>("QrPanel").Visibility == Visibility.Visible ? T("qr_hide") : T("qr_show");
            Get<Button>("QrRefresh").Content = T("qr_refresh");
            Get<TextBlock>("LeftNote").Text = T("left_note");
            Get<TextBlock>("SecDisplay").Text = T("sec_display");
            Get<TextBlock>("ResLabel").Text = T("res_label");
            Get<TextBlock>("SecDevices").Text = T("sec_devices");
            Get<TextBlock>("SecSettings").Text = T("sec_settings");
            Get<CheckBox>("AutoStart").Content = T("autostart");
            Get<TextBlock>("LangLabel").Text = T("lang_label");
            Get<TextBlock>("DiagLabel").Text = T("diag_label");
            if (localIp == null) Get<TextBlock>("Address").Text = T("no_net");
            RefreshDisplays();
            RefreshDevices();
            UpdateConnections();
        }

        private static ImageSource Picture(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }

        private T Get<T>(string name) where T : class { return (T)(object)view.FindName(name); }

        private void OnDisplaysChanged(object s, EventArgs e) { Dispatcher.BeginInvoke(new Action(RefreshDisplays)); }
        private void OnPreferences(object s, UserPreferenceChangedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate { Theme.Apply(Resources, Theme.SystemIsDark()); }));
        }

        private void SetStatus(string text, string color)
        {
            Get<TextBlock>("Status").Text = text;
            Get<Ellipse>("StatusDot").SetResourceReference(Shape.FillProperty, color);
            if (tray != null) tray.Text = "Sol Display - " + text;
        }

        private void ShowAddress()
        {
            var address = NetworkInterface.GetAllNetworkInterfaces()
                .Where(delegate(NetworkInterface n) { return n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0; })
                .SelectMany(delegate(NetworkInterface n) { return n.GetIPProperties().UnicastAddresses; })
                .Select(delegate(UnicastIPAddressInformation a) { return a.Address; })
                .FirstOrDefault(delegate(IPAddress a) { return a.AddressFamily == AddressFamily.InterNetwork; });
            localIp = address == null ? null : address.ToString();
            Get<TextBlock>("Address").Text = localIp ?? T("no_net");
            Get<Button>("Copy").IsEnabled = localIp != null;
            Get<Button>("QrToggle").IsEnabled = localIp != null;
        }

        private void ToggleQr()
        {
            var panel = Get<Border>("QrPanel");
            bool show = panel.Visibility != Visibility.Visible;
            panel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            Get<Canvas>("HeroPicture").Visibility = show ? Visibility.Collapsed : Visibility.Visible;
            Get<Button>("QrToggle").Content = show ? T("qr_hide") : T("qr_show");
            if (show) RefreshQr();
            else if (qrTimer != null) qrTimer.Stop();
        }

        public void ShowQrForPreview(string exampleIp)
        {
            localIp = exampleIp;
            Get<TextBlock>("Address").Text = exampleIp;
            if (Get<Border>("QrPanel").Visibility != Visibility.Visible) ToggleQr();
        }

        private void RefreshQr()
        {
            if (localIp == null) return;
            activeQr = server.NewQrTicket();
            string secretB64 = Convert.ToBase64String(activeQr.Secret).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            int p = server.Port > 0 ? server.Port : Port;
            string payload = "soldisplay://pair?h=" + localIp + "&p=" + p + "&f=" + fingerprintHex + "&s=" + secretB64;
            bool[,] matrix = QrCode.Encode(payload);
            Get<Image>("QrImage").Source = RenderQrBitmap(matrix, 4);
            UpdateQrCountdown();
            if (qrTimer == null)
            {
                qrTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                qrTimer.Tick += delegate { UpdateQrCountdown(); };
            }
            qrTimer.Start();
        }

        private void UpdateQrCountdown()
        {
            if (activeQr == null) return;
            int rem = (int)Math.Ceiling((activeQr.Expires - DateTimeOffset.UtcNow).TotalSeconds);
            if (rem <= 0) { RefreshQr(); return; }
            Get<TextBlock>("QrHint").Text = string.Format(T("qr_hint"), rem);
        }

        private static BitmapSource RenderQrBitmap(bool[,] m, int quiet)
        {
            int n = m.GetLength(0), total = n + quiet * 2, scale = Math.Max(4, 184 / total);
            int px = total * scale, stride = px * 4;
            var buf = new byte[px * stride];
            for (int i = 0; i < buf.Length; i += 4) { buf[i] = 250; buf[i + 1] = 250; buf[i + 2] = 244; buf[i + 3] = 255; }
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!m[r, c]) continue;
                    int y0 = (r + quiet) * scale, x0 = (c + quiet) * scale;
                    for (int dy = 0; dy < scale; dy++)
                        for (int dx = 0; dx < scale; dx++)
                        {
                            int idx = (y0 + dy) * stride + (x0 + dx) * 4;
                            buf[idx] = 47; buf[idx + 1] = 38; buf[idx + 2] = 7; buf[idx + 3] = 255; // #07262F BGRA
                        }
                }
            var bmp = BitmapSource.Create(px, px, 96, 96, PixelFormats.Bgra32, null, buf, stride);
            bmp.Freeze();
            return bmp;
        }

        private void RefreshDisplays()
        {
            RefreshExtendButton();
            var panel = Get<Canvas>("Displays");
            panel.Children.Clear();
            List<DisplayOutput> outputs;
            try { outputs = ScreenCapture.ListOutputs(); }
            catch (EngineException) { outputs = new List<DisplayOutput>(); }
            string virtualDev = VirtualDisplay.ActiveDeviceName(true);
            bool haveVirtual = extra.IsActive || virtualDev != null;
            if (!outputs.Any(o => o.DeviceName == selectedDisplay && IsExtra(o.DeviceName)))
            {
                selectedDisplay = virtualDev ?? extra.DeviceName;
            }
            DrawMap(panel, outputs);
            Get<TextBlock>("ExtendNote").Text = haveVirtual
                ? T("note_ext_active")
                : (spareOutput != null || FindDriverFolder() != null ? T("note_ext_ready") : T("note_ext_none"));
            Get<TextBlock>("DriverDiag").Text = VirtualDisplay.Find(true) != null
                ? string.Format(T("diag_drv_ok"), virtualDev ?? T("waiting"))
                : T("diag_drv_no");
            RefreshResolutionPicker();
        }

        private void RefreshResolutionPicker()
        {
            var row = Get<DockPanel>("ResolutionRow");
            var box = Get<ComboBox>("ResolutionBox");
            if (selectedDisplay == null || !IsExtra(selectedDisplay))
            {
                row.Visibility = Visibility.Collapsed;
                return;
            }
            var modes = DisplayModes.ListSupported(selectedDisplay);
            var cur = DisplayModes.GetCurrent(selectedDisplay);
            if (modes.Count == 0) { row.Visibility = Visibility.Collapsed; return; }
            updatingRes = true;
            try
            {
                box.Items.Clear();
                foreach (var m in modes)
                {
                    var item = new ComboBoxItem { Content = m.Width + " × " + m.Height + " (" + m.Frequency + "Hz)", Tag = m };
                    box.Items.Add(item);
                    if (cur != null && cur.Width == m.Width && cur.Height == m.Height && cur.Frequency == m.Frequency)
                        box.SelectedItem = item;
                }
                row.Visibility = Visibility.Visible;
            }
            finally { updatingRes = false; }
        }

        private void OnResolutionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (updatingRes || selectedDisplay == null) return;
            var item = Get<ComboBox>("ResolutionBox").SelectedItem as ComboBoxItem;
            var m = item == null ? null : item.Tag as DisplayModeInfo;
            if (m != null) DisplayModes.TryApply(selectedDisplay, m.Width, m.Height, m.Frequency);
        }

        private void DrawMap(Canvas map, List<DisplayOutput> outputs)
        {
            if (outputs.Count == 0) return;
            double left = outputs.Min(delegate(DisplayOutput o) { return o.Left; }), top = outputs.Min(delegate(DisplayOutput o) { return o.Top; });
            double width = outputs.Max(delegate(DisplayOutput o) { return o.Left + o.Width; }) - left;
            double height = outputs.Max(delegate(DisplayOutput o) { return o.Top + o.Height; }) - top;
            double k = Math.Min(map.Width / width, map.Height / height);
            foreach (var o in outputs)
            {
                string name = o.DeviceName;
                string number = name.Substring(name.LastIndexOf('Y') + 1), role = IsExtra(name) ? T("role_ext") : T("role_dup");
                var r = new RadioButton
                {
                    GroupName = "display", IsChecked = name == selectedDisplay, Style = (Style)view.FindResource("Monitor"),
                    Width = Math.Max(20, o.Width * k - 8), Height = Math.Max(20, o.Height * k - 8), Content = number, Tag = role,
                    ToolTip = o.Width + " × " + o.Height, IsEnabled = IsExtra(name)
                };
                AutomationName(r, number + ", " + role + ", " + o.Width + " × " + o.Height);
                Canvas.SetLeft(r, (o.Left - left) * k + (map.Width - width * k) / 2 + 4);
                Canvas.SetTop(r, (o.Top - top) * k + (map.Height - height * k) / 2 + 4);
                r.Checked += delegate { selectedDisplay = name; RefreshResolutionPicker(); };
                map.Children.Add(r);
            }
        }

        private bool IsExtra(string name) { return name != null && (name == extra.DeviceName || name == VirtualDisplay.ActiveDeviceName(true)); }

        private static string FindDriverFolder()
        {
            string exeDir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
            string[] candidates =
            {
                System.IO.Path.Combine(exeDir, "driver", "x64"),
                System.IO.Path.Combine(exeDir, "..", "windows", "driver", "x64"),
            };
            foreach (string c in candidates)
                if (File.Exists(System.IO.Path.Combine(c, "MttVDD.inf"))) return System.IO.Path.GetFullPath(c);
            return null;
        }

        private void RefreshExtendButton()
        {
            var b = Get<Button>("Extend");
            var drvBtn = Get<Button>("InstallDriver");
            if (!extra.IsActive)
            {
                try { spareOutput = ForcedDisplay.FindOutput(); }
                catch (EngineException) { spareOutput = null; }
            }
            bool vddActive = VirtualDisplay.Find(true) != null;
            bool hasDriverFiles = FindDriverFolder() != null;
            drvBtn.Visibility = (hasDriverFiles || vddActive) ? Visibility.Visible : Visibility.Collapsed;
            drvBtn.Content = vddActive ? T("btn_drv_remove") : T("btn_drv_install");

            b.Visibility = extra.IsActive || (!vddActive && spareOutput != null) ? Visibility.Visible : Visibility.Collapsed;
            b.Content = extra.IsActive ? T("btn_ext_rem") : T("btn_ext_add");
        }

        private void ToggleVirtualDriver()
        {
            string exeDir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ".";
            string setup = System.IO.Path.Combine(exeDir, "DriverSetup.exe");
            if (!File.Exists(setup)) return;
            lock (connected) if (connected.Count != 0) return;
            bool removing = VirtualDisplay.Find(true) != null;
            string drvDir = FindDriverFolder();
            if (!removing && drvDir == null) return;

            var btn = Get<Button>("InstallDriver");
            btn.IsEnabled = false;
            string log = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sol-driver-" + Guid.NewGuid().ToString("N") + ".log");
            string args = removing ? "remove - \"" + log + "\"" : "install \"" + drvDir + "\" \"" + log + "\"";
            System.Threading.Tasks.Task.Factory.StartNew(delegate
            {
                string msg = "";
                try
                {
                    var psi = new ProcessStartInfo(setup, args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                    using (var p = Process.Start(psi))
                    {
                        if (p != null) p.WaitForExit(300000);
                    }
                    if (File.Exists(log)) { msg = File.ReadAllText(log).Trim(); File.Delete(log); }
                    if (!removing && msg.StartsWith("OK ", StringComparison.Ordinal))
                        DisconnectVirtualDisplay(VirtualDisplay.Find(true));
                }
                catch (Exception ex) { msg = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    btn.IsEnabled = true;
                    RefreshDisplays();
                    if (!string.IsNullOrEmpty(msg)) Get<TextBlock>("EventDiag").Text = msg;
                }));
            });
        }

        private void ToggleExtra()
        {
            var b = Get<Button>("Extend");
            b.IsEnabled = false;
            var output = spareOutput;
            System.Threading.Tasks.Task.Factory.StartNew(delegate
            {
                string error = null;
                try { if (extra.IsActive) extra.Remove(); else extra.Add(output); }
                catch (EngineException e) { error = e.Message; }
                catch (InvalidOperationException e) { error = e.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    b.IsEnabled = true;
                    if (extra.IsActive) selectedDisplay = extra.DeviceName;
                    RefreshDisplays();
                    if (error != null) Get<TextBlock>("ExtendNote").Text = error;
                }));
            });
        }

        private void RefreshDevices()
        {
            var panel = Get<StackPanel>("Devices");
            panel.Children.Clear();
            var list = store.List().OrderByDescending(delegate(TrustedDevice d) { return d.LastSeenUnix; }).ToList();
            if (list.Count == 0)
            {
                var empty = new TextBlock { Text = T("no_devices"), TextWrapping = TextWrapping.Wrap };
                empty.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                panel.Children.Add(empty);
                return;
            }
            foreach (var d in list)
            {
                string id = d.Id, deviceName = d.Name;
                bool live;
                lock (connected) live = connected.ContainsKey(id);
                var row = new DockPanel { Margin = new Thickness(0, 9, 0, 9) };
                var remove = new Button { Content = T("revoke"), Style = (Style)view.FindResource("Plain"), Margin = new Thickness(12, 0, 0, 0) };
                remove.SetResourceReference(ForegroundProperty, "Danger");
                remove.Click += delegate { server.Revoke(id); RefreshDevices(); };
                DockPanel.SetDock(remove, Dock.Right);
                var input = new CheckBox { Content = T("allow_input"), IsChecked = d.AllowInput, VerticalAlignment = VerticalAlignment.Center };
                AutomationName(input, deviceName + " " + T("allow_input"));
                AutomationName(remove, deviceName + " " + T("revoke"));
                input.Click += delegate { store.SetInputAllowed(id, input.IsChecked == true); };
                DockPanel.SetDock(input, Dock.Right);
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = deviceName, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                var state = new TextBlock
                {
                    Text = live ? T("live") : string.Format(T("expires"), DateTimeOffset.FromUnixTimeSeconds(d.ExpiresUnix).LocalDateTime.ToShortDateString())
                };
                state.SetResourceReference(TextBlock.ForegroundProperty, live ? "Good" : "Muted");
                text.Children.Add(state);
                row.Children.Add(remove);
                row.Children.Add(input);
                row.Children.Add(text);
                panel.Children.Add(row);
            }
        }

        private static void AutomationName(DependencyObject o, string name)
        {
            System.Windows.Automation.AutomationProperties.SetName(o, name);
        }

        private ApprovalResult Approve(ApprovalRequest request)
        {
            return (ApprovalResult)Dispatcher.Invoke(new Func<ApprovalResult>(delegate
            {
                var w = new ApprovalWindow(request, lang);
                w.ShowDialog();
                return w.Result;
            }));
        }

        private void Serve(Channel channel, TrustedDevice device)
        {
            string display;
            lock (connected)
            {
                if (exiting) return;
                var virtualTarget = VirtualDisplay.Find(true);
                if (extra.IsActive)
                    display = extra.DeviceName;
                else if (virtualTarget != null)
                {
                    sessionVirtualDisplay = virtualTarget;
                    try { display = VirtualDisplay.Attach(virtualTarget); }
                    catch (EngineException e)
                    {
                        Trace.WriteLine(e.Message);
                        DisconnectVirtualDisplay(sessionVirtualDisplay);
                        sessionVirtualDisplay = null;
                        channel.SendJson(new Dictionary<string, object> { { "t", "error" }, { "code", "extended_display_unavailable" } });
                        return;
                    }
                    catch (InvalidOperationException e)
                    {
                        Trace.WriteLine(e.Message);
                        DisconnectVirtualDisplay(sessionVirtualDisplay);
                        sessionVirtualDisplay = null;
                        channel.SendJson(new Dictionary<string, object> { { "t", "error" }, { "code", "extended_display_unavailable" } });
                        return;
                    }
                }
                else
                {
                    channel.SendJson(new Dictionary<string, object> { { "t", "error" }, { "code", "extended_display_unavailable" } });
                    return;
                }
                int n;
                connected.TryGetValue(device.Id, out n);
                connected[device.Id] = n + 1;
            }
            Dispatcher.BeginInvoke(new Action(UpdateConnections));
            try
            {
                // Supports single-device (Free) and multi-device simultaneous streaming (Premium).
                new StreamSession(channel, display, 60, 12000000,
                    delegate { return store.MayControlInput(device.Id); },
                    delegate(bool premium) { lock (connected) return premium || connected.Count <= 1; }).Run();
            }
            finally
            {
                lock (connected)
                {
                    if (--connected[device.Id] == 0) connected.Remove(device.Id);
                    if (connected.Count == 0)
                    {
                        DisconnectVirtualDisplay(sessionVirtualDisplay);
                        sessionVirtualDisplay = null;
                        try { extra.Remove(); } catch (EngineException e) { Trace.WriteLine(e.Message); }
                    }
                }
                if (!exiting) Dispatcher.BeginInvoke(new Action(UpdateConnections));
            }
        }

        private static void DisconnectVirtualDisplay(DisplayTarget target)
        {
            if (target == null) return;
            try { VirtualDisplay.Detach(target); }
            catch (EngineException e) { Trace.WriteLine(e.Message); }
            catch (InvalidOperationException e) { Trace.WriteLine(e.Message); }
        }

        private void UpdateConnections()
        {
            int n;
            lock (connected) n = connected.Count;
            SetStatus(n == 0 ? T("waiting") : string.Format(T("streaming"), n), n == 0 ? "Sun" : "Live");
            RefreshDevices();
        }

        private static void SetAutoStart(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(RunName, "\"" + Assembly.GetExecutingAssembly().Location + "\" --background");
                else k.DeleteValue(RunName, false);
            }
        }

        public void EnableTray()
        {
            tray = new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), Text = "Sol Display", Visible = true };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add(T("tray_open"), null, delegate { Reveal(); });
            menu.Items.Add(T("tray_exit"), null, delegate { exiting = true; Close(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { Reveal(); };
        }

        private void Reveal() { Show(); WindowState = WindowState.Normal; Activate(); }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (tray != null && !exiting) { e.Cancel = true; Hide(); return; }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            exiting = true;
            if (qrTimer != null) qrTimer.Stop();
            SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
            SystemEvents.UserPreferenceChanged -= OnPreferences;
            if (discovery != null) discovery.Dispose();
            server.Dispose();
            lock (connected)
            {
                DisconnectVirtualDisplay(sessionVirtualDisplay);
                sessionVirtualDisplay = null;
                try { extra.Remove(); } catch (EngineException) { }
            }
            if (tray != null) tray.Dispose();
            base.OnClosed(e);
        }
    }

    public sealed class ExtraMonitor
    {
        private const uint ForcedAtBoot = 4;
        private readonly string marker;
        private readonly object gate = new object();
        private ForcedDisplay display;

        public ExtraMonitor(string dataFolder) { marker = System.IO.Path.Combine(dataFolder, "extra-monitor.on"); }

        public bool IsActive { get { return display != null; } }
        public string DeviceName { get { var d = display; return d == null ? null : d.DeviceName; } }

        public void Add(DisplayTarget output)
        {
            lock (gate)
            {
                if (display != null) return;
                if (output == null) throw new InvalidOperationException("No output available");
                File.WriteAllText(marker, "");
                display = new ForcedDisplay(output, 1920, 1080);
            }
        }

        public void Remove()
        {
            lock (gate)
            {
                if (display == null) return;
                var d = display;
                display = null;
                d.Dispose();
                File.Delete(marker);
            }
        }

        public void CleanUpAfterCrash()
        {
            if (!File.Exists(marker)) return;
            try
            {
                foreach (var t in DisplayTopology.List())
                    if ((t.StatusFlags & ForcedAtBoot) != 0) ForcedDisplay.Force(t.Adapter, t.TargetId, false);
                File.Delete(marker);
            }
            catch (EngineException) { }
        }
    }

    public sealed class ApprovalWindow : Window
    {
        public ApprovalResult Result = new ApprovalResult();

        public ApprovalWindow(ApprovalRequest request) : this(request, WinStrings.DetectSystemLanguage()) { }

        public ApprovalWindow(ApprovalRequest request, string lang)
        {
            Title = WinStrings.Get(lang, "app_title");
            FlowDirection = WinStrings.IsRtl(lang) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            Width = 460; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            Theme.Apply(Resources, Theme.SystemIsDark());
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                Resources.MergedDictionaries.Add(((FrameworkElement)XamlReader.Load(s)).Resources);
            SetResourceReference(BackgroundProperty, "Page");
            SetResourceReference(ForegroundProperty, "Ink");
            FontFamily = new FontFamily("Segoe UI, Malgun Gothic");
            FontSize = 14;
            var p = new StackPanel { Margin = new Thickness(28) };
            p.Children.Add(new TextBlock { Text = WinStrings.Get(lang, "app_q"), FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            var meta = new TextBlock { Text = request.DeviceName + "  ·  " + request.Platform + "  ·  " + request.Address, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
            meta.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            p.Children.Add(meta);
            if (request.Code != null)
            {
                p.Children.Add(new TextBlock { Text = request.Code.Insert(3, "  "), FontSize = 46, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 6) });
                p.Children.Add(new TextBlock { Text = WinStrings.Get(lang, "app_code_help"), TextWrapping = TextWrapping.Wrap });
            }
            else
            {
                p.Children.Add(new TextBlock { Text = WinStrings.Get(lang, "app_qr_help"), Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap });
            }
            var input = new CheckBox { Content = WinStrings.Get(lang, "app_allow_input"), Margin = new Thickness(0, 18, 0, 0) };
            input.SetResourceReference(ForegroundProperty, "Ink");
            p.Children.Add(input);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            var deny = new Button { Content = WinStrings.Get(lang, "deny"), Padding = new Thickness(22, 9, 22, 9), IsDefault = true, IsCancel = true };
            var allow = new Button { Content = WinStrings.Get(lang, "allow"), Style = (Style)Resources["Primary"], Padding = new Thickness(24, 9, 24, 9), Margin = new Thickness(10, 0, 0, 0) };
            deny.Click += delegate { Close(); };
            allow.Click += delegate { Result = new ApprovalResult { Approved = true, AllowInput = input.IsChecked == true }; Close(); };
            buttons.Children.Add(deny);
            buttons.Children.Add(allow);
            p.Children.Add(buttons);
            Content = p;
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            timeout.Tick += delegate { timeout.Stop(); Close(); };
            timeout.Start();
            Closed += delegate { timeout.Stop(); };
        }
    }

    public static class Program
    {
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main(string[] args)
        {
            bool first;
            using (new Mutex(true, "Local\\SolDisplay", out first))
            {
                if (!first)
                {
                    MessageBox.Show(WinStrings.Get(WinStrings.DetectSystemLanguage(), "already_running"), "Sol Display");
                    return;
                }
                SetProcessDPIAware();
                string data = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sol Studio", "Sol Display");
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var w = new MainWindow(data, IPAddress.Any, MainWindow.Port);
                w.EnableTray();
                app.MainWindow = w;
                if (!args.Contains("--background")) w.Show();
                app.Run();
            }
        }
    }
}
