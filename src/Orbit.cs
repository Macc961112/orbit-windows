using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Net.NetworkInformation;
using Screen = System.Windows.Forms.Screen;
using P = System.IO.Path;
using Microsoft.Win32;

partial class Orbit : Window
{
    [DllImport("kernel32")]
    static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32")]
    static extern bool GlobalMemoryStatusEx([In, Out] ulong[] data);
    [DllImport("nvml.dll")]
    static extern int nvmlInit_v2();
    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out ulong rates);
    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetTemperature(IntPtr d, int sensor, out uint temp);
    [DllImport("user32")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32")]
    static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")]
    static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32")]
    static extern bool IsIconic(IntPtr h);
    [DllImport("user32")]
    static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32")]
    static extern bool GetWindowRect(IntPtr h, out RectI rect);
    [StructLayout(LayoutKind.Sequential)]
    struct RectI
    {
        public int l, t, r, b;
    }

    delegate bool Visitor(IntPtr h, IntPtr p);
    [DllImport("user32")]
    static extern bool EnumWindows(Visitor f, IntPtr p);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("dwmapi")]
    static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
    [DllImport("user32")]
    static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32")]
    static extern void keybd_event(byte k, byte scan, int flags, IntPtr extra);
    [DllImport("user32")]
    static extern bool SetWindowCompositionAttribute(IntPtr h, ref Attr attr);
    [StructLayout(LayoutKind.Sequential)]
    struct Attr
    {
        public int id;
        public IntPtr ptr;
        public int size;
    }

    static void Blur(Window w)
    {
        IntPtr p = Marshal.AllocHGlobal(16);
        try
        {
            Marshal.Copy(new int[] { 3, 0, 0, 0 }, 0, p, 4);
            var a = new Attr
            {
                id = 19,
                ptr = p,
                size = 16
            };
            SetWindowCompositionAttribute(new WindowInteropHelper(w).Handle, ref a);
        }
        catch
        {
        }
        finally
        {
            Marshal.FreeHGlobal(p);
        }
    }

    static Brush B(string s)
    {
        return (Brush)new BrushConverter().ConvertFromString(s);
    }

    const string cyan = "#65F6E5", dim = "#A7BBCF", white = "#F1F8FF", violet = "#B5A2FF";
    static Thickness M(double n)
    {
        return new Thickness(n, 0, n, 0);
    }

    static StackPanel Row()
    {
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    static TextBlock T(string s, double n = 14, string c = white, bool bold = false)
    {
        return new TextBlock
        {
            Text = s,
            FontSize = n,
            Foreground = B(c),
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    static TextBlock I(string s, int n = 20, string color = white)
    {
        var t = T(s, n, color);
        t.FontFamily = new FontFamily("Segoe Fluent Icons");
        return t;
    }

    static Border Glass(UIElement child, int radius = 24)
    {
        var g = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(.95, 1)
        };
        foreach (var x in palette[theme])
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(x), g.GradientStops.Count / 3.0));
        return new Border
        {
            Child = child,
            CornerRadius = new CornerRadius(radius),
            Background = g,
            BorderThickness = new Thickness(1),
            BorderBrush = B("#708EC6DC"),
            Padding = new Thickness(10, 8, 10, 8)
        };
    }

    static Border Hit(UIElement child, string tip, Action click, int pad = 10, string bg = "#00FFFFFF")
    {
        var b = new Border
        {
            Child = child,
            Background = B(bg),
            Padding = M(pad),
            Height = 46,
            CornerRadius = new CornerRadius(14),
            Cursor = Cursors.Hand,
            ToolTip = tip,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = M(2)
        };
        b.MouseEnter += (s, e) => b.Background = B("#345FDAD8");
        b.MouseLeave += (s, e) => b.Background = B(bg);
        b.Focusable = true;
        b.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter || e.Key == Key.Space)
            {
                e.Handled = true;
                click();
            }
        };
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            click();
        };
        return b;
    }

    static Border Sep()
    {
        return new Border
        {
            Width = 1,
            Height = 32,
            Background = B("#36FFFFFF"),
            Margin = M(9)
        };
    }

    static StackPanel Pair(TextBlock a, TextBlock b)
    {
        var r = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = M(5)
        };
        r.Children.Add(a);
        r.Children.Add(b);
        return r;
    }

    class Gauge : Grid
    {
        public double number = -1;
        string suffix;
        TextBlock value;
        System.Windows.Shapes.Path arc;
        public Gauge(string name, string color)
        {
            suffix = name == "TEMP" ? "\u00B0C" : "%";
            Width = 54;
            Height = 54;
            Margin = M(3);
            Children.Add(new System.Windows.Shapes.Ellipse { Stroke = B("#23FFFFFF"), StrokeThickness = 3 });
            arc = new System.Windows.Shapes.Path
            {
                Stroke = B(color),
                StrokeThickness = 3,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            Children.Add(arc);
            value = T("—", 14, white, true);
            var title = T(name, 9, color, true);
            value.HorizontalAlignment = title.HorizontalAlignment = HorizontalAlignment.Center;
            Children.Add(Pair(value, title));
        }

        public void Set(double n)
        {
            var next = n < 0 ? "-" : Math.Round(n) + suffix;
            number = n;
            if (value.Text == next)
                return;
            value.Text = next;
            if (n <= 0)
            {
                arc.Data = null;
                return;
            }

            double a = Math.Min(n, 99.99) * Math.PI / 50;
            var f = new PathFigure
            {
                StartPoint = new Point(27, 1.5),
                IsClosed = false
            };
            f.Segments.Add(new ArcSegment(new Point(27 + 25.5 * Math.Sin(a), 27 - 25.5 * Math.Cos(a)), new Size(25.5, 25.5), 0, a > Math.PI, SweepDirection.Clockwise, true));
            arc.Data = new PathGeometry(new[] { f });
        }
    }

    Gauge thermal = new Gauge("TEMP", "#FF8D79"), cpu = new Gauge("CPU", cyan), gpu = new Gauge("GPU", violet), ram = new Gauge("RAM", "#FFBC85");
    TextBlock clock = T("", 20, white, true), date = T("", 11, dim), down = T("", 12, cyan, true), up = T("", 12, dim);
    NetworkInterface[] interfaces;
    int samples;
    bool checkedBars;
    ulong idle, total;
    IntPtr device, handle;
    long rx, tx;
    Stopwatch sw = Stopwatch.StartNew();
    void Tick()
    {
        if (rescue != null && rescue.WaitOne(0) && replace)
            ToggleBar();
        if (watcher != null)
        {
            if (watcher.HasExited)
            {
                StopGuard();
                Recover();
                replace = false;
                Build();
            }
            else
                pulse.Set();
        }

        ulong i, k, u;
        if (GetSystemTimes(out i, out k, out u))
        {
            if (total > 0 && k + u > total)
                cpu.Set(100.0 * (1 - (double)(i - idle) / (k + u - total)));
            idle = i;
            total = k + u;
        }

        var mem = new ulong[8];
        mem[0] = 64;
        if (GlobalMemoryStatusEx(mem))
        {
            ram.Set(mem[0] >> 32);
            ram.ToolTip = String.Format("{0:F1} de {1:F1} GB en uso", (mem[1] - mem[2]) / 1073741824.0, mem[1] / 1073741824.0);
        }

        if (device != IntPtr.Zero)
        {
            ulong rates;
            uint temp;
            gpu.Set(nvmlDeviceGetUtilizationRates(device, out rates) == 0 ? (int)rates : -1);
            if (nvmlDeviceGetTemperature(device, 0, out temp) == 0)
            {
                thermal.Set(temp);
                thermal.ToolTip = "Temperatura GPU NVIDIA";
                gpu.ToolTip = "NVIDIA  " + temp + " \u00B0C";
            }
            else
                thermal.Set(-1);
        }

        var now = DateTime.Now;
        clock.Text = now.ToString("HH:mm:ss");
        date.Text = now.ToString("ddd dd MMM", new System.Globalization.CultureInfo("es-ES")).ToUpperInvariant();
        try
        {
            long a = 0, b = 0;
            if (interfaces == null || ++samples % 15 == 0)
                interfaces = NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback).ToArray();
            foreach (var n in interfaces)
            {
                var stats = n.GetIPv4Statistics();
                a += stats.BytesReceived;
                b += stats.BytesSent;
            }

            double sec = sw.Elapsed.TotalSeconds;
            down.Text = "↓  " + Speed(rx == 0 ? 0 : (a - rx) / sec);
            up.Text = "↑  " + Speed(tx == 0 ? 0 : (b - tx) / sec);
            rx = a;
            tx = b;
            sw.Restart();
        }
        catch
        {
            down.Text = "↓  —";
            up.Text = "↑  —";
        }

        PollApps();
        foreach (var bar in bars.ToArray())
            bar.BarUpdate();
    }

    static string Speed(double v)
    {
        return v >= 1048576 ? (v / 1048576).ToString("0.0") + " MB/s" : Math.Max(0, v / 1024).ToString("0") + " KB/s";
    }

    static string WindowCaption(IntPtr h)
    {
        var s = new System.Text.StringBuilder(512);
        GetWindowText(h, s, 512);
        return s.ToString();
    }

    static string root = AppDomain.CurrentDomain.BaseDirectory, prefs = P.Combine(root, "orbit.ini");
    static string Folder(Environment.SpecialFolder f)
    {
        return Environment.GetFolderPath(f);
    }

    static string pins = P.Combine(Folder(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
    List<string> favorites = new List<string>(), apps = new List<string>();
    Screen screen = Screen.PrimaryScreen;
    static bool compact, top;
    bool hot;
    Window panel;
    void Save()
    {
        try
        {
            File.WriteAllLines(prefs, new[] { screen.DeviceName, compact.ToString(), top.ToString() }.Concat(favorites));
        }
        catch
        {
            MessageBox.Show("No pude guardar los ajustes en la carpeta de Orbit.");
        }
    }

    static void Scan(string path, List<string> list, int depth)
    {
        try
        {
            list.AddRange(Directory.GetFiles(path, "*.lnk"));
            if (depth > 0)
                foreach (var d in Directory.GetDirectories(path))
                    Scan(d, list, depth - 1);
        }
        catch
        {
        }
    }

    static string Label(string f)
    {
        if (packaged.ContainsKey(f))
            return packaged[f];
        if (f.StartsWith("shell:AppsFolder\\"))
            return f.Split('!').Last();
        Uri u;
        return f.StartsWith("https://") && Uri.TryCreate(f, UriKind.Absolute, out u) ? u.Host + u.AbsolutePath.TrimEnd('/') : P.GetFileNameWithoutExtension(f);
    }

    static Dictionary<string, ImageSource> cache = new Dictionary<string, ImageSource>();
    static HashSet<string> favoritesForIcons = new HashSet<string>();
    static FrameworkElement IconFor(string f, int size)
    {
        try
        {
            if (!cache.ContainsKey(f) && File.Exists(f))
            {
                string exe = Label(f) == "File Explorer" ? P.Combine(Folder(Environment.SpecialFolder.Windows), "explorer.exe") : f;
                if (f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && favoritesForIcons.Contains(f))
                {
                    try
                    {
                        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                        dynamic link = sh.CreateShortcut(f);
                        string target = link.TargetPath;
                        if (File.Exists(target) && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            exe = target;
                            targets[f] = target;
                        }

                        Marshal.ReleaseComObject(link);
                        Marshal.ReleaseComObject(sh);
                    }
                    catch
                    {
                    }
                }

                using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(exe))
                {
                    cache[f] = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                }
            }

            if (cache.ContainsKey(f))
                return new Image
                {
                    Source = cache[f],
                    Width = size,
                    Height = size
                };
        }
        catch
        {
        }

        return I(Directory.Exists(f) ? "\uE8B7" : "\uE774", size, cyan);
    }

    void Dismiss()
    {
        if (panel != null)
            panel.Close();
    }

    void Open(string f)
    {
        Dismiss();
        try
        {
            if (f.StartsWith("shell:"))
            {
                Process.Start(new ProcessStartInfo(P.Combine(Folder(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + f.Replace("\"", "") + "\"") { UseShellExecute = false });
            }
            else
                Process.Start(new ProcessStartInfo(f) { UseShellExecute = true });
        }
        catch
        {
            MessageBox.Show("No se pudo abrir " + f);
        }
    }

    void Pin(string f)
    {
        if (!favorites.Contains(f))
        {
            favorites.Add(f);
            Save();
            Build();
        }
    }

    void Keys(byte key)
    {
        Dismiss();
        keybd_event(91, 0, 0, IntPtr.Zero);
        if (key != 0)
        {
            keybd_event(key, 0, 0, IntPtr.Zero);
            keybd_event(key, 0, 2, IntPtr.Zero);
        }

        keybd_event(91, 0, 2, IntPtr.Zero);
    }

    double scale = 1;
    void DrawBar()
    {
        Detach();
        running = null;
        lastTasks = "";
        var r = Row();
        var c = r.Children;
        c.Add(Hit(I("\uE80F", 23, cyan), "Inicio de Orbit", () => Navigate(Home), 13, "#204FFADB"));
        if (!compact)
        {
            var search = Row();
            search.Children.Add(I("\uE721", 18));
            var t = T("Buscar", 14, white);
            t.Margin = M(10);
            search.Children.Add(t);
            search.Children.Add(T(hot ? "Alt + Q" : "", 11, dim));
            c.Add(Hit(search, "Buscar aplicaciones y ventanas", () => ShowPanel(0), 13, "#18FFFFFF"));
            c.Add(Hit(I("\uE7C4"), "Ventanas abiertas", () => ShowPanel(1)));
            Modules(c);
        }
        else
            c.Add(Hit(I("\uE721"), "Buscar", () => ShowPanel(0)));
        c.Add(Hit(I(compact ? "\uE76B" : "\uE76C", 15, dim), "Alternar modo compacto", () =>
        {
            compact = !compact;
            Save();
            Build();
        }, 6));
        c.Add(Hit(I("\uE713", 19), "Ajustes de Orbit", () =>
        {
            if (current == 3)
                Dismiss();
            else
                QuickSettings();
        }, 8));
        Spread(r);
    }

    void Detach()
    {
        foreach (var e in new FrameworkElement[]
        {
            clock,
            date,
            down,
            up,
            cpu,
            gpu,
            ram,
            thermal
        }

        )
            if (e.Parent is Panel)
                ((Panel)e.Parent).Children.Remove(e);
    }

    Orbit(bool test)
    {
        testing = test;
        mainBar = this;
        bars.Add(this);
        if (!test)
            rescue = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, "Local\\OrbitRestoreMacc");
        Loaded += (sender, eventArgs) =>
        {
            LayoutScreens();
            if (!testing)
            {
                WatchStart();
                BeginGameMode();
            }
        };
        ContentRendered += (sender, eventArgs) =>
        {
            if (!testing)
                StartGuard();
        };
        Closing += (sender, eventArgs) =>
        {
            shutting = true;
            foreach (var bar in bars.Skip(1).ToArray()) bar.Close();
            if (winHook != IntPtr.Zero)
                UnhookWindowsHookEx(winHook);
            StopGuard();
        };
        Title = "Orbit";
        FontFamily = new FontFamily("Segoe UI");
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        if (File.Exists(prefs))
        {
            var lines = File.ReadAllLines(prefs);
            if (lines.Length >= 3)
            {
                screen = Screen.AllScreens.FirstOrDefault(x => x.DeviceName == lines[0]) ?? screen;
                compact = lines[1] == "True";
                top = lines[2] == "True";
                favorites.AddRange(lines.Skip(3).Where(x => File.Exists(x) || Directory.Exists(x) || x.StartsWith("https://") || x.StartsWith("shell:AppsFolder")));
            }
        }
        else
            foreach (var name in new[]
            {
                "File Explorer",
                "Google Chrome",
                "Strata",
                "Visual Studio Code",
                "Telegram",
                "Discord",
                "Spotify",
                "OBS Studio"
            }

            )
            {
                var path = P.Combine(pins, name + ".lnk");
                if (File.Exists(path))
                    favorites.Add(path);
            }

        Scan(pins, apps, 0);
        Scan(Folder(Environment.SpecialFolder.Programs), apps, 5);
        Scan(Folder(Environment.SpecialFolder.CommonPrograms), apps, 5);
        apps.Sort();
        LoadExtra();
        LoadApps();
        foreach (var path in favorites.Take(8))
        {
            favoritesForIcons.Add(path);
            IconFor(path, 30);
        }

        try
        {
            if (nvmlInit_v2() == 0)
                nvmlDeviceGetHandleByIndex_v2(0, out device);
        }
        catch
        {
        }

        AllowDrop = true;
        Drop += (a, b) =>
        {
            if (b.Data.GetDataPresent(DataFormats.FileDrop))
                foreach (var f in (string[])b.Data.GetData(DataFormats.FileDrop))
                    Pin(f);
        };
        SourceInitialized += (a, b) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            var src = HwndSource.FromHwnd(handle);
            scale = src.CompositionTarget.TransformToDevice.M11;
            emergency = !test && RegisterHotKey(handle, 2, 16387, 122);
            if (!test)
                RegisterHotKey(handle, 3, 16387, 32);
            if (!test) RegisterHotKey(handle, 4, 16387, 121);
            hot = test || RegisterHotKey(handle, 1, 16385, 81);
            src.AddHook(delegate (IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool done)
            {
                if (msg == 126)
                    Dispatcher.BeginInvoke(new Action(LayoutScreens));
                if (msg == 786)
                {
                    var target = Here();
                    if (wp.ToInt32() == 4)
                    {
                        manualHide = !manualHide;
                        if (!manualHide) foreach (var bar in bars) bar.SetGameVisibility(false);
                        CheckForeground();
                    }
                    else if (wp.ToInt32() == 3)
                        target.Navigate(Home);
                    else if (wp.ToInt32() == 2)
                        ToggleBar();
                    else if (target.panel != null)
                        target.Dismiss();
                    else
                        target.ShowPanel(0);
                }

                return IntPtr.Zero;
            });
            Blur(this);
            Tick();
            Build();
        };
        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        timer.Tick += (a, b) =>
        {
            Tick();
            if (!checkedBars)
            {
                checkedBars = true;
                VerifyLayout();
            }

            if (test)
            {
                timer.Stop();
                var report = new List<string>();
                foreach (var bar in bars)
                {
                    bar.UpdateLayout();
                    report.Add(bar.screen.DeviceName + " @ " + bar.Left + "," + bar.Top + " " + bar.Width + "x" + bar.Height + " / " + bar.thermal.number + " C / " + (bar.running == null ? 0 : bar.running.Children.Count) + " icons");
                    bar.QuickSettings();
                    bar.panel.UpdateLayout();
                    if (bar == this)
                        Capture(bar.panel, "Settings4.png");
                    bar.Dismiss();
                    bar.ShowPanel(Home);
                    bar.Dismiss();
                }

                for (int m = 0; m <= 13; m++)
                {
                    ShowPanel(m);
                    panel.UpdateLayout();
                    Dismiss();
                }

                Build();
                UpdateLayout();
                Capture(this, "Bar4.png");
                TestGameMode(report);
                File.WriteAllLines("check.log", report);
                Close();
            }
        };
        timer.Start();
    }

    static void Capture(Window win, string filename)
    {
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(win.Width), (int)Math.Ceiling(win.Height), 96, 96, PixelFormats.Pbgra32);
        bmp.Render((Visual)win.Content);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (var fs = File.Create(P.Combine(root, filename)))
            enc.Save(fs);
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 4 && args[0] == "--guard")
        {
            Guard(args);
            return;
        }

        if (args.Contains("--restore"))
        {
            try
            {
                using (var r = System.Threading.EventWaitHandle.OpenExisting("Local\\OrbitRestoreMacc"))
                    r.Set();
            }
            catch
            {
            }

            Recover();
            return;
        }

        bool test = args.Contains("--test");
        if (!test)
            Upgrade();
        bool created;
        using (var mutex = new System.Threading.Mutex(true, "Local\\OrbitGlassMacc" + test, out created))
        {
            if (!created)
                return;
            try
            {
                new Application().Run(new Orbit(test));
            }
            catch (Exception ex)
            {
                Log(ex);
                Environment.ExitCode = 1;
            }
        }
    }
}
