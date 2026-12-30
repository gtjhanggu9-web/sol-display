using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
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
[assembly: AssemblyVersion("0.1.0.0")]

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
        private readonly DeviceStore store;
        private readonly SecureServer server;
        private readonly Dictionary<string, int> connected = new Dictionary<string, int>();
        private readonly FrameworkElement view;
        private volatile string selectedDisplay;
        private Forms.NotifyIcon tray;
        private bool exiting;
        private readonly ExtraMonitor extra;
        private readonly DiscoveryResponder discovery;
        private DisplayTarget spareOutput;

        public MainWindow(string dataFolder, IPAddress listen, int port)
        {
            Title = "Sol Display";
            Width = 1000; Height = 720; MinWidth = 860; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Theme.Apply(Resources, Theme.SystemIsDark());
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                view = (FrameworkElement)XamlReader.Load(s);
            Content = view;
            Get<Image>("Picture").Source = Picture("two-screens.png");
            Icon = Get<Image>("Mark").Source = Picture("mark.png");
            SetResourceReference(BackgroundProperty, "Page");

            store = new DeviceStore(dataFolder, null);
            extra = new ExtraMonitor(dataFolder);
            extra.CleanUpAfterCrash();
            Get<Button>("Extend").Click += delegate { ToggleExtra(); };
            server = new SecureServer(PcIdentity.LoadOrCreate(dataFolder), store, Approve, Serve, null);
            RefreshDisplays();
            RefreshDevices();
            ShowAddress();
            try
            {
                server.Start(listen, port);
                if (!IPAddress.IsLoopback(listen)) discovery = DiscoveryResponder.TryStart(listen, DiscoveryResponder.DefaultPort, server.Port);
                SetStatus("연결 대기 중", "Sun");
            }
            catch (SocketException)
            {
                SetStatus("포트 " + port + "을 다른 프로그램이 사용 중입니다", "Alert");
            }

            Get<Button>("Copy").Click += delegate
            {
                try { Clipboard.SetText(Get<TextBlock>("Address").Text); } catch (ExternalException) { }
            };
            var auto = Get<CheckBox>("AutoStart");
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) auto.IsChecked = k != null && k.GetValue(RunName) != null;
            auto.Click += delegate { SetAutoStart(auto.IsChecked == true); };
            SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
            SystemEvents.UserPreferenceChanged += OnPreferences;
        }

        private static ImageSource Picture(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None,
                    System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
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
            // Prefer the adapter that has a gateway: that is the one sharing the phone's network.
            var address = NetworkInterface.GetAllNetworkInterfaces()
                .Where(delegate(NetworkInterface n) { return n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0; })
                .SelectMany(delegate(NetworkInterface n) { return n.GetIPProperties().UnicastAddresses; })
                .Select(delegate(UnicastIPAddressInformation a) { return a.Address; })
                .FirstOrDefault(delegate(IPAddress a) { return a.AddressFamily == AddressFamily.InterNetwork; });
            Get<TextBlock>("Address").Text = address == null ? "네트워크 연결 없음" : address.ToString();
            Get<Button>("Copy").IsEnabled = address != null;
        }

        private void RefreshDisplays()
        {
            RefreshExtendButton();
            var panel = Get<Canvas>("Displays");
            panel.Children.Clear();
            List<DisplayOutput> outputs;
            try { outputs = ScreenCapture.ListOutputs(); }
            catch (EngineException) { outputs = new List<DisplayOutput>(); }
            bool haveVirtual = extra.IsActive || VirtualDisplay.IsActive();
            if (outputs.Count > 0 && !outputs.Any(delegate(DisplayOutput o) { return o.DeviceName == selectedDisplay; }))
            {
                var virtualOne = outputs.FirstOrDefault(delegate(DisplayOutput o) { return IsExtra(o.DeviceName); });
                selectedDisplay = (virtualOne ?? outputs[0]).DeviceName;
            }
            DrawMap(panel, outputs);
            Get<TextBlock>("ExtendNote").Text = haveVirtual
                ? "확장 화면으로 창을 옮기면 휴대폰에 나타납니다. 바꾼 화면은 다음 연결부터 적용됩니다."
                : spareOutput != null ? "확장 화면을 추가하면 휴대폰을 독립된 모니터로 사용할 수 있습니다."
                : "이 PC에서는 지금 확장 화면을 만들 수 없어 화면 복제만 가능합니다. 바꾼 화면은 다음 연결부터 적용됩니다.";
        }

        /// <summary>Shows the monitors where Windows has them, to scale, so the choice needs no explanation.</summary>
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
                string number = name.Substring(name.LastIndexOf('Y') + 1), role = IsExtra(name) ? "확장 화면" : "화면 복제";
                var r = new RadioButton
                {
                    GroupName = "display", IsChecked = name == selectedDisplay, Style = (Style)view.FindResource("Monitor"),
                    Width = Math.Max(20, o.Width * k - 8), Height = Math.Max(20, o.Height * k - 8), Content = number, Tag = role,
                    ToolTip = o.Width + " × " + o.Height
                };
                AutomationName(r, "화면 " + number + ", " + role + ", " + o.Width + " × " + o.Height);
                Canvas.SetLeft(r, (o.Left - left) * k + (map.Width - width * k) / 2 + 4);
                Canvas.SetTop(r, (o.Top - top) * k + (map.Height - height * k) / 2 + 4);
                r.Checked += delegate { selectedDisplay = name; };
                map.Children.Add(r);
            }
        }

        private bool IsExtra(string name) { return name == extra.DeviceName || VirtualDisplay.Owns(name); }

        private void RefreshExtendButton()
        {
            var b = Get<Button>("Extend");
            if (!extra.IsActive)
            {
                try { spareOutput = ForcedDisplay.FindOutput(); }
                catch (EngineException) { spareOutput = null; }
            }
            b.Visibility = extra.IsActive || spareOutput != null ? Visibility.Visible : Visibility.Collapsed;
            b.Content = extra.IsActive ? "확장 화면 제거" : "확장 화면 추가";
        }

        private void ToggleExtra()
        {
            var b = Get<Button>("Extend");
            b.IsEnabled = false;
            var output = spareOutput;
            // Adding a monitor takes a second or two; keep the window responsive meanwhile.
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
                    if (error != null) Get<TextBlock>("ExtendNote").Text = "확장 화면을 변경하지 못했습니다. 다시 시도해 주세요. (" + error + ")";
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
                var empty = new TextBlock { Text = "아직 승인한 기기가 없습니다. 휴대폰 앱에서 이 PC를 선택하거나 왼쪽 주소를 입력해 주세요.", TextWrapping = TextWrapping.Wrap };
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
                var remove = new Button { Content = "승인 철회", Style = (Style)view.FindResource("Plain"), Margin = new Thickness(12, 0, 0, 0) };
                remove.SetResourceReference(ForegroundProperty, "Danger");
                remove.Click += delegate { server.Revoke(id); RefreshDevices(); };
                DockPanel.SetDock(remove, Dock.Right);
                var input = new CheckBox { Content = "입력 허용", IsChecked = d.AllowInput, VerticalAlignment = VerticalAlignment.Center };
                AutomationName(input, deviceName + " 입력 허용");
                AutomationName(remove, deviceName + " 승인 철회");
                input.Click += delegate { store.SetInputAllowed(id, input.IsChecked == true); };
                DockPanel.SetDock(input, Dock.Right);
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = deviceName, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                var state = new TextBlock
                {
                    Text = live ? "화면 전송 중" : "승인 만료 " + DateTimeOffset.FromUnixTimeSeconds(d.ExpiresUnix).LocalDateTime.ToShortDateString()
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
                var w = new ApprovalWindow(request);
                w.ShowDialog();
                return w.Result;
            }));
        }

        private void Serve(Channel channel, TrustedDevice device)
        {
            string display = selectedDisplay;
            if (display == null) return;
            lock (connected)
            {
                int n;
                connected.TryGetValue(device.Id, out n);
                connected[device.Id] = n + 1;
            }
            Dispatcher.BeginInvoke(new Action(UpdateConnections));
            try
            {
                new StreamSession(channel, display, 60, 12000000, delegate { return store.MayControlInput(device.Id); }).Run();
            }
            finally
            {
                lock (connected) if (--connected[device.Id] == 0) connected.Remove(device.Id);
                Dispatcher.BeginInvoke(new Action(UpdateConnections));
            }
        }

        private void UpdateConnections()
        {
            int n;
            lock (connected) n = connected.Count;
            SetStatus(n == 0 ? "연결 대기 중" : "기기 " + n + "대에 화면 전송 중", n == 0 ? "Sun" : "Live");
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
            menu.Items.Add("열기", null, delegate { Reveal(); });
            menu.Items.Add("종료", null, delegate { exiting = true; Close(); });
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
            SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
            SystemEvents.UserPreferenceChanged -= OnPreferences;
            if (discovery != null) discovery.Dispose();
            server.Dispose();
            try { extra.Remove(); } catch (EngineException) { } // the marker file makes the next start retry
            if (tray != null) tray.Dispose();
            base.OnClosed(e);
        }
    }

    /// <summary>Owns the extra monitor and makes sure a crash cannot leave the output switched on.</summary>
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

        /// <summary>Only acts when our marker exists, so outputs forced by the user are never touched.</summary>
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

    /// <summary>Finds displays that belong to the virtual display driver, not to a physical monitor.</summary>
    public static class VirtualDisplay
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Device
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevicesW(string device, uint index, ref Device info, uint flags);

        public static bool Owns(string displayName)
        {
            var d = new Device { Size = Marshal.SizeOf(typeof(Device)) };
            for (uint i = 0; EnumDisplayDevicesW(null, i, ref d, 0); i++)
                if (d.Name == displayName && (d.Flags & 1) != 0)
                    return d.Id != null && d.Id.IndexOf("MttVDD", StringComparison.OrdinalIgnoreCase) >= 0;
            return false;
        }

        public static bool IsActive()
        {
            try { return ScreenCapture.ListOutputs().Any(delegate(DisplayOutput o) { return Owns(o.DeviceName); }); }
            catch (EngineException) { return false; }
        }
    }

    public sealed class ApprovalWindow : Window
    {
        public ApprovalResult Result = new ApprovalResult();

        public ApprovalWindow(ApprovalRequest request)
        {
            Title = "Sol Display 연결 승인";
            Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            Theme.Apply(Resources, Theme.SystemIsDark());
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                Resources.MergedDictionaries.Add(((FrameworkElement)XamlReader.Load(s)).Resources);
            SetResourceReference(BackgroundProperty, "Page");
            SetResourceReference(ForegroundProperty, "Ink");
            FontFamily = new FontFamily("Segoe UI, Malgun Gothic");
            FontSize = 14;
            var p = new StackPanel { Margin = new Thickness(26) };
            p.Children.Add(new TextBlock { Text = "이 기기에서 PC 화면을 보도록 허용할까요?", FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            p.Children.Add(new TextBlock { Text = request.DeviceName + "  ·  " + request.Platform + "  ·  " + request.Address, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap });
            if (request.Code != null)
            {
                p.Children.Add(new TextBlock { Text = request.Code.Insert(3, "  "), FontSize = 46, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 4) });
                p.Children.Add(new TextBlock { Text = "휴대폰에 표시된 숫자와 같을 때만 허용해 주세요. 다르면 거부해야 합니다.", TextWrapping = TextWrapping.Wrap });
            }
            var input = new CheckBox { Content = "마우스와 키보드 입력도 허용", Margin = new Thickness(0, 18, 0, 0) };
            input.SetResourceReference(ForegroundProperty, "Ink");
            p.Children.Add(input);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            // Refusing is the default, so an unexpected Enter key cannot grant access.
            var deny = new Button { Content = "거부", Padding = new Thickness(22, 8, 22, 8), IsDefault = true, IsCancel = true };
            var allow = new Button { Content = "허용", Padding = new Thickness(22, 8, 22, 8), Margin = new Thickness(10, 0, 0, 0) };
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
                    MessageBox.Show("Sol Display가 이미 실행 중입니다. 작업 표시줄의 알림 영역에서 열 수 있습니다.", "Sol Display");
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
