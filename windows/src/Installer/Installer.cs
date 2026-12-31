using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Sol Display Setup")]
[assembly: AssemblyProduct("Sol Display")]
[assembly: AssemblyCompany("Sol Studio")]
[assembly: AssemblyVersion("1.0.1.0")]

namespace SolDisplay.Installer
{
    internal sealed class SetupWindow : Window
    {
        private const string VersionStr = "1.0.1";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SolDisplay";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private readonly string installDir;
        private readonly bool ko;
        private readonly CheckBox chkDriver, chkNetwork, chkDesktop, chkLaunch;
        private readonly ProgressBar progress;
        private readonly TextBlock statusText;
        private readonly Button primaryBtn, cancelBtn;
        private bool finished;

        public SetupWindow()
        {
            ko = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ko", StringComparison.OrdinalIgnoreCase);
            installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Sol Display");

            Title = ko ? "Sol Display 설치" : "Sol Display Setup";
            Width = 640; Height = 500; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Brush("#07262F");
            FontFamily = new FontFamily("Segoe UI, Malgun Gothic");
            Icon = LoadPng("mark.png");

            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            // Left lake-gradient brand column
            var left = new Border
            {
                Background = new LinearGradientBrush(ColorFrom("#17586A"), ColorFrom("#07262F"), 90),
                Padding = new Thickness(24)
            };
            var leftStack = new StackPanel();
            var brandRow = new StackPanel { Orientation = Orientation.Horizontal };
            brandRow.Children.Add(new Image { Source = LoadPng("mark.png"), Width = 34, Height = 34 });
            brandRow.Children.Add(new TextBlock
            {
                Text = "Sol Display", Foreground = Brush("#F4FAFA"), FontSize = 18, FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0)
            });
            leftStack.Children.Add(brandRow);
            leftStack.Children.Add(new TextBlock
            {
                Text = "v" + VersionStr, Foreground = Brush("#FFB238"), FontSize = 13, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 0)
            });
            leftStack.Children.Add(new TextBlock
            {
                Text = ko
                    ? "스마트폰과 태블릿을 Windows PC의 독립 확장 모니터로 연결합니다.\n\n• TLS 종단간 암호화\n• QR 코드 및 자동 검색\n• SignPath 서명 가상 드라이버"
                    : "Turn your phone or tablet into a true Windows extended monitor.\n\n• End-to-end TLS encryption\n• QR & auto-discovery\n• SignPath-signed virtual driver",
                Foreground = Brush("#C4DDE2"), FontSize = 13, LineHeight = 20, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 22, 0, 0)
            });
            left.Child = leftStack;
            Grid.SetColumn(left, 0);
            root.Children.Add(left);

            // Right setup panel
            var right = new Border { Background = Brush("#FFFFFF"), Padding = new Thickness(28) };
            var dock = new DockPanel();

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            cancelBtn = new Button
            {
                Content = ko ? "닫기" : "Close", Padding = new Thickness(18, 9, 18, 9), Margin = new Thickness(0, 0, 10, 0),
                Background = Brush("#DFE8E9"), Foreground = Brush("#0B2229"), BorderThickness = new Thickness(0), FontWeight = FontWeights.SemiBold
            };
            cancelBtn.Click += delegate { Close(); };
            primaryBtn = new Button
            {
                Content = ko ? "설치 시작" : "Install", Padding = new Thickness(24, 9, 24, 9),
                Background = Brush("#FFB238"), Foreground = Brush("#2B1A00"), BorderThickness = new Thickness(0), FontWeight = FontWeights.Bold
            };
            primaryBtn.Click += delegate { if (finished) Close(); else StartInstall(); };
            footer.Children.Add(cancelBtn);
            footer.Children.Add(primaryBtn);
            DockPanel.SetDock(footer, Dock.Bottom);
            dock.Children.Add(footer);

            var body = new StackPanel();
            body.Children.Add(new TextBlock
            {
                Text = ko ? "Windows용 Sol Display 설치" : "Install Sol Display for Windows",
                FontSize = 21, FontWeight = FontWeights.Bold, Foreground = Brush("#0B2229")
            });
            body.Children.Add(new TextBlock
            {
                Text = (ko ? "설치 위치: " : "Location: ") + installDir,
                FontSize = 12, Foreground = Brush("#51666C"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 18)
            });

            chkDriver = new CheckBox
            {
                Content = ko
                    ? "SignPath 정식 서명 가상 모니터 드라이버 설치 (MttVDD v24.12.24, 관리자 권한 필요)"
                    : "Install SignPath-signed Virtual Display Driver (MttVDD v24.12.24, requires UAC)",
                IsChecked = true, Margin = new Thickness(0, 0, 0, 12), Foreground = Brush("#0B2229"), FontSize = 13
            };
            chkNetwork = new CheckBox
            {
                Content = new TextBlock
                {
                    Text = ko
                        ? "같은 네트워크의 휴대폰·태블릿 연결 허용 (Windows 방화벽에 Sol Display 전용 규칙 추가)"
                        : "Allow phones and tablets on the same network (adds a Windows Firewall rule for Sol Display only)",
                    TextWrapping = TextWrapping.Wrap
                },
                IsChecked = true, Margin = new Thickness(0, 0, 0, 12), Foreground = Brush("#0B2229"), FontSize = 13
            };
            chkDesktop = new CheckBox
            {
                Content = ko ? "바탕 화면 바로 가기 만들기" : "Create Desktop shortcut",
                IsChecked = true, Margin = new Thickness(0, 0, 0, 12), Foreground = Brush("#0B2229"), FontSize = 13
            };
            chkLaunch = new CheckBox
            {
                Content = ko ? "설치 완료 후 Sol Display 바로 실행" : "Launch Sol Display after installation",
                IsChecked = true, Margin = new Thickness(0, 0, 0, 18), Foreground = Brush("#0B2229"), FontSize = 13
            };
            body.Children.Add(chkDriver);
            body.Children.Add(chkNetwork);
            body.Children.Add(chkDesktop);
            body.Children.Add(chkLaunch);

            progress = new ProgressBar { Height = 8, Minimum = 0, Maximum = 100, Value = 0, Foreground = Brush("#16809A"), Background = Brush("#E9EFF0"), BorderThickness = new Thickness(0) };
            body.Children.Add(progress);

            statusText = new TextBlock
            {
                Text = ko ? "설치를 누르면 파일 복사와 설정이 진행됩니다." : "Click Install to copy files and configure Sol Display.",
                FontSize = 13, Foreground = Brush("#51666C"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0)
            };
            body.Children.Add(statusText);

            dock.Children.Add(body);
            right.Child = dock;
            Grid.SetColumn(right, 1);
            root.Children.Add(right);
            Content = root;
        }

        private void SetProgress(int pct, string msg)
        {
            Dispatcher.BeginInvoke(new Action(delegate { progress.Value = pct; statusText.Text = msg; }));
        }

        private void StartInstall()
        {
            primaryBtn.IsEnabled = false;
            chkDriver.IsEnabled = chkNetwork.IsEnabled = chkDesktop.IsEnabled = chkLaunch.IsEnabled = false;
            bool wantDriver = chkDriver.IsChecked == true;
            bool wantNetwork = chkNetwork.IsChecked == true;
            bool wantDesktop = chkDesktop.IsChecked == true;
            bool wantLaunch = chkLaunch.IsChecked == true;

            Task.Factory.StartNew(delegate
            {
                string driverNote = "";
                try
                {
                    SetProgress(15, ko ? "실행 중인 Sol Display 종료 중..." : "Stopping existing Sol Display...");
                    foreach (var p in Process.GetProcessesByName("SolDisplay"))
                    {
                        try { p.CloseMainWindow(); if (!p.WaitForExit(2000)) p.Kill(); } catch { }
                    }

                    SetProgress(35, ko ? "프로그램 파일 설치 중..." : "Extracting application files...");
                    Directory.CreateDirectory(installDir);
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
                    {
                        if (s == null) throw new InvalidOperationException("Embedded payload missing");
                        using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
                        {
                            foreach (var entry in zip.Entries)
                            {
                                string dest = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                                if (!dest.StartsWith(Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase)) continue;
                                if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(dest); continue; }
                                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                                entry.ExtractToFile(dest, true);
                            }
                        }
                    }

                    // Keep a copy of this installer inside installDir for clean uninstallation.
                    string uninstallerPath = Path.Combine(installDir, "SolDisplaySetup.exe");
                    string self = Assembly.GetExecutingAssembly().Location;
                    if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(uninstallerPath), StringComparison.OrdinalIgnoreCase))
                        File.Copy(self, uninstallerPath, true);

                    SetProgress(55, ko ? "바로 가기 및 제거 정보 등록 중..." : "Registering shortcuts and uninstaller...");
                    string exePath = Path.Combine(installDir, "SolDisplay.exe");
                    string startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Sol Display");
                    Directory.CreateDirectory(startMenu);
                    CreateShortcut(Path.Combine(startMenu, "Sol Display.lnk"), exePath, installDir);
                    if (wantDesktop)
                        CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sol Display.lnk"), exePath, installDir);

                    using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
                    {
                        k.SetValue("DisplayName", "Sol Display");
                        k.SetValue("DisplayVersion", VersionStr);
                        k.SetValue("Publisher", "Sol Studio");
                        k.SetValue("InstallLocation", installDir);
                        k.SetValue("DisplayIcon", exePath);
                        k.SetValue("UninstallString", "\"" + uninstallerPath + "\" --uninstall");
                        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    }

                    if (wantDriver || wantNetwork)
                    {
                        SetProgress(75, ko ? "가상 모니터 드라이버 설치 중... Windows가 게시자 SignPath Foundation을 확인하는 창을 표시하면 [설치]를 눌러 주세요." : "Installing the virtual display driver... If Windows asks about the publisher SignPath Foundation, choose Install.");
                        string setup = Path.Combine(installDir, "DriverSetup.exe");
                        string drvDir = Path.Combine(installDir, "driver", "x64");
                        string log = Path.Combine(Path.GetTempPath(), "sol-install-drv-" + Guid.NewGuid().ToString("N") + ".log");
                        try
                        {
                            var psi = new ProcessStartInfo(setup, wantDriver
                                ? "install \"" + drvDir + "\" \"" + log + "\"" + (wantNetwork ? " \"" + exePath + "\"" : "")
                                : "firewall \"" + exePath + "\" \"" + log + "\"")
                            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                            using (var p = Process.Start(psi))
                            {
                                if (p != null) p.WaitForExit(300000);
                            }
                            string res = File.Exists(log) ? File.ReadAllText(log).Trim() : "";
                            if (File.Exists(log)) File.Delete(log);
                            if (res.StartsWith("OK"))
                                driverNote = ko ? "\n설정 확인: " + res : "\nVerified: " + res;
                            else
                                driverNote = ko
                                    ? "\n가상 드라이버 미확인 (" + (res.Length > 0 ? res : "UAC 취소 또는 재확인 필요") + "). 앱 내에서도 다시 설치할 수 있습니다."
                                    : "\nVirtual driver not verified (" + (res.Length > 0 ? res : "UAC canceled") + "). You can retry inside the app.";
                        }
                        catch (Exception ex)
                        {
                            driverNote = ko ? "\n가상 드라이버 건너뜀: " + ex.Message : "\nVirtual driver skipped: " + ex.Message;
                        }
                    }

                    SetProgress(100, (ko ? "설치가 완료되었습니다." : "Installation complete.") + driverNote);
                    if (wantLaunch && File.Exists(exePath))
                        Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, WorkingDirectory = installDir });

                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        finished = true;
                        primaryBtn.Content = ko ? "완료" : "Finish";
                        primaryBtn.IsEnabled = true;
                    }));
                }
                catch (Exception ex)
                {
                    SetProgress(0, (ko ? "설치 오류: " : "Install error: ") + ex.Message);
                    Dispatcher.BeginInvoke(new Action(delegate { primaryBtn.IsEnabled = true; }));
                }
            });
        }

        public static void RunSilentInstall(bool installDriver, bool createDesktopShortcut)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Sol Display");
            foreach (var p in Process.GetProcessesByName("SolDisplay"))
            {
                try { p.CloseMainWindow(); if (!p.WaitForExit(2000)) p.Kill(); } catch { }
            }
            Directory.CreateDirectory(dir);
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (s == null) throw new InvalidOperationException("Embedded payload missing");
                using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
                {
                    foreach (var entry in zip.Entries)
                    {
                        string dest = Path.GetFullPath(Path.Combine(dir, entry.FullName));
                        if (!dest.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(dest); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        entry.ExtractToFile(dest, true);
                    }
                }
            }
            string uninstallerPath = Path.Combine(dir, "SolDisplaySetup.exe");
            string self = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(uninstallerPath), StringComparison.OrdinalIgnoreCase))
                File.Copy(self, uninstallerPath, true);
            string exePath = Path.Combine(dir, "SolDisplay.exe");
            string startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Sol Display");
            Directory.CreateDirectory(startMenu);
            CreateShortcut(Path.Combine(startMenu, "Sol Display.lnk"), exePath, dir);
            if (createDesktopShortcut)
                CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sol Display.lnk"), exePath, dir);
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "Sol Display");
                k.SetValue("DisplayVersion", VersionStr);
                k.SetValue("Publisher", "Sol Studio");
                k.SetValue("InstallLocation", dir);
                k.SetValue("DisplayIcon", exePath);
                k.SetValue("UninstallString", "\"" + uninstallerPath + "\" --uninstall");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            if (installDriver)
            {
                string setup = Path.Combine(dir, "DriverSetup.exe");
                string drvDir = Path.Combine(dir, "driver", "x64");
                var psi = new ProcessStartInfo(setup, "install \"" + drvDir + "\" \"" + Path.Combine(dir, "driver-setup.log") + "\" \"" + exePath + "\"")
                { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (var p = Process.Start(psi)) { if (p != null) p.WaitForExit(300000); }
            }
        }

        public static void RunUninstall(bool silent = false, bool removeDriver = true)
        {
            bool isKo = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ko", StringComparison.OrdinalIgnoreCase);
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Sol Display");
            if (!silent && MessageBox.Show(
                isKo ? "Sol Display와 가상 모니터 장치를 제거할까요?" : "Uninstall Sol Display and remove the virtual display device?",
                "Sol Display", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            foreach (var p in Process.GetProcessesByName("SolDisplay"))
            {
                try { p.CloseMainWindow(); if (!p.WaitForExit(2000)) p.Kill(); } catch { }
            }
            string setup = Path.Combine(dir, "DriverSetup.exe");
            if (removeDriver && File.Exists(setup))
            {
                try
                {
                    var psi = new ProcessStartInfo(setup, "remove - \"" + Path.Combine(dir, "driver-setup.log") + "\" firewall") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                    using (var p = Process.Start(psi)) { if (p != null) p.WaitForExit(20000); }
                }
                catch { }
            }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue("SolDisplay", false); } catch { }
            try { File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sol Display.lnk")); } catch { }
            try
            {
                string sm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Sol Display");
                if (Directory.Exists(sm)) Directory.Delete(sm, true);
            }
            catch { }

            // Schedule self-cleanup after exit.
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + dir + "\"")
                { CreateNoWindow = true, UseShellExecute = false });
            }
            catch { }
            if (!silent)
                MessageBox.Show(isKo ? "Sol Display가 제거되었습니다." : "Sol Display has been uninstalled.", "Sol Display");
        }

        private static void CreateShortcut(string lnkPath, string target, string workDir)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            sc.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
            sc.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
            sc.GetType().InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
            sc.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        private static Color ColorFrom(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        private static SolidColorBrush Brush(string hex) { return new SolidColorBrush(ColorFrom(hex)); }
        private static ImageSource LoadPng(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                return BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
    }

    internal static class Entry
    {
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main(string[] args)
        {
            SetProcessDPIAware();
            bool silent = args.Any(delegate(string a) { return a.Equals("--silent", StringComparison.OrdinalIgnoreCase); });
            if (args.Any(delegate(string a) { return a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase); }))
            {
                bool keepDriver = args.Any(delegate(string a) { return a.Equals("--keep-driver", StringComparison.OrdinalIgnoreCase); });
                SetupWindow.RunUninstall(silent, !keepDriver);
                return;
            }
            if (silent)
            {
                bool noDriver = args.Any(delegate(string a) { return a.Equals("--no-driver", StringComparison.OrdinalIgnoreCase); });
                bool noDesktop = args.Any(delegate(string a) { return a.Equals("--no-desktop", StringComparison.OrdinalIgnoreCase); });
                SetupWindow.RunSilentInstall(!noDriver, !noDesktop);
                return;
            }
            var app = new Application();
            app.Run(new SetupWindow());
        }
    }
}
