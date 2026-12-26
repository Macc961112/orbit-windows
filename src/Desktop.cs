using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;
using P = System.IO.Path;

partial class Orbit
{
    static Orbit mainBar;
    static List<Orbit> bars = new List<Orbit>();
    static int ownPid = Process.GetCurrentProcess().Id;
    static bool shutting;
    void VerifyLayout()
    {
        if (testing)
            return;
        try
        {
            var lines = new List<string>();
            foreach (var bar in bars)
            {
                RectI r;
                GetWindowRect(bar.handle, out r);
                lines.Add(bar.screen.DeviceName + "  " + (r.r - r.l) + " x " + (r.b - r.t) + " @ " + r.l + "," + r.t + "  visible=" + IsWindowVisible(bar.handle) + "  temp=" + bar.thermal.number);
            }

            lines.Add("Win shortcut active=" + (winHook != IntPtr.Zero));
            File.WriteAllLines(P.Combine(root, "orbit-layout.log"), lines);
        }
        catch
        {
        }
    }

    static Orbit Here()
    {
        var s = Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        return bars.FirstOrDefault(b => b.screen.DeviceName == s.DeviceName) ?? mainBar;
    }

    Orbit(Screen s)
    {
        testing = mainBar.testing;
        screen = s;
        apps = mainBar.apps;
        favorites = mainBar.favorites;
        groups = mainBar.groups;
        order = mainBar.order;
        muted = mainBar.muted;
        hot = mainBar.hot;
        emergency = mainBar.emergency;
        device = mainBar.device;
        Title = "Orbit " + s.DeviceName;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        FontFamily = mainBar.FontFamily;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Owner = mainBar;
        AllowDrop = true;
        Drop += (a, b) =>
        {
            if (b.Data.GetDataPresent(DataFormats.FileDrop))
                foreach (string f in (string[])b.Data.GetData(DataFormats.FileDrop))
                    Pin(f);
        };
        SourceInitialized += (a, b) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            scale = HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice.M11;
            Blur(this);
            Mirror();
            DrawBar();
        };
        Closing += (a, b) =>
        {
            if (!shutting && bars.Contains(this))
            {
                b.Cancel = true;
                Dispatcher.BeginInvoke(new Action(() => mainBar.Close()));
            }
        };
    }

    static void LayoutScreens()
    {
        if (shutting)
            return;
        foreach (var bar in bars.ToArray())
            bar.Dismiss();
        foreach (var bar in bars.Skip(1).ToArray())
        {
            bars.Remove(bar);
            bar.Close();
        }

        if (mainBar.screen.DeviceName != Screen.PrimaryScreen.DeviceName || mainBar.Width != Screen.PrimaryScreen.Bounds.Width / mainBar.scale)
        {
            mainBar.screen = Screen.PrimaryScreen;
            mainBar.DrawBar();
        }

        foreach (var s in Screen.AllScreens.Where(x => !x.Primary))
        {
            var second = new Orbit(s);
            bars.Add(second);
            second.Show();
        }
    }

    void Build()
    {
        foreach (var bar in bars.ToArray())
            if (bar.handle != IntPtr.Zero)
            {
                bar.DrawBar();
                bar.UpdateLayout();
            }
    }

    void Mirror()
    {
        cpu.Set(mainBar.cpu.number);
        gpu.Set(mainBar.gpu.number);
        ram.Set(mainBar.ram.number);
        thermal.Set(mainBar.thermal.number);
        ram.ToolTip = mainBar.ram.ToolTip;
        gpu.ToolTip = mainBar.gpu.ToolTip;
        thermal.ToolTip = mainBar.thermal.ToolTip;
        down.Text = mainBar.down.Text;
        up.Text = mainBar.up.Text;
        date.Text = mainBar.date.Text;
        clock.Text = mainBar.clock.Text;
        interfaces = mainBar.interfaces;
    }

    void BarUpdate()
    {
        if (this != mainBar)
            Mirror();
        Status();
        RefreshTasks();
        if (liveTime != null)
            liveTime.Text = clock.Text;
        if (liveNet != null)
            liveNet.Text = down.Text + "        " + up.Text;
        RectI q;
        var h = GetForegroundWindow();
        var s = screen.Bounds;
        bool full = h != handle && GetWindowLong(h, -16) != 0 && (GetWindowLong(h, -16) & 0x00C00000) == 0 && GetWindowRect(h, out q) && q.l == s.Left && q.t == s.Top && q.r == s.Right && q.b == s.Bottom && WindowCaption(h) != "Program Manager" && WindowCaption(h) != "";
        if (panel == null)
        {
            Opacity = full ? 0 : 1;
            IsHitTestVisible = !full;
        }
    }

    [DllImport("user32", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, System.Text.StringBuilder buf, int size);
    [DllImport("user32")]
    static extern bool PostMessage(IntPtr h, int id, IntPtr wp, IntPtr lp);
    static void Upgrade()
    {
        string old = P.Combine(root, "Orbit.exe");
        EnumWindows((h, p) =>
        {
            if (WindowCaption(h) != "Orbit")
                return true;
            try
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                using (var proc = Process.GetProcessById((int)pid))
                {
                    if (pid != ownPid && String.Equals(proc.MainModule.FileName, old, StringComparison.OrdinalIgnoreCase) && !String.Equals(old, System.Reflection.Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase))
                    {
                        PostMessage(h, 16, IntPtr.Zero, IntPtr.Zero);
                        proc.WaitForExit(3500);
                    }
                }
            }
            catch
            {
            }

            return true;
        }, IntPtr.Zero);
    }

    // Win on its own opens Orbit. Pass through shortcuts, never store typed characters.
    delegate IntPtr ShortcutProc(int code, IntPtr msg, IntPtr data);
    [DllImport("user32", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int type, ShortcutProc proc, IntPtr module, uint thread);
    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32")]
    static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr msg, IntPtr data);
    [DllImport("user32")]
    static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32")]
    static extern short GetAsyncKeyState(int key);
    IntPtr winHook;
    ShortcutProc shortcut;
    int winHeld;
    bool chord;
    void WatchStart()
    {
        shortcut = (code, msg, data) =>
        {
            if (code >= 0 && replace && !shutting)
            {
                int vk = Marshal.ReadInt32(data), m = msg.ToInt32();
                if (vk == 91 || vk == 92)
                {
                    if (m == 256 || m == 260)
                    {
                        if (winHeld == 0)
                        {
                            winHeld = vk;
                            chord = GetAsyncKeyState(16) < 0 || GetAsyncKeyState(17) < 0 || GetAsyncKeyState(18) < 0;
                        }
                    }
                    else if (vk == winHeld && (m == 257 || m == 261))
                    {
                        winHeld = 0;
                        if (!chord)
                        {
                            // Mask the shell's bare modifier action, then release the same modifier.
                            keybd_event(0xE8, 0, 0, IntPtr.Zero);
                            keybd_event(0xE8, 0, 2, IntPtr.Zero);
                            keybd_event((byte)vk, 0, 3, IntPtr.Zero);
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                if (!shutting)
                                    Here().Navigate(Home);
                            }));
                            return new IntPtr(1);
                        }
                    }
                }
                else if (winHeld != 0 && (m == 256 || m == 260))
                    chord = true;
            }

            return CallNextHookEx(winHook, code, msg, data);
        };
        winHook = SetWindowsHookEx(13, shortcut, GetModuleHandle(null), 0);
        if (winHook == IntPtr.Zero)
            Log(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
    }

    static Dictionary<string, string> targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static string Normalize(string name)
    {
        string s = name.ToLowerInvariant().Replace(" ", "").Replace(".exe", "");
        switch (s)
        {
            case "fileexplorer":
            case "explorador":
                return "explorer";
            case "googlechrome":
                return "chrome";
            case "visualstudiocode":
                return "code";
            case "obsstudio":
                return "obs64";
            case "microsoftedge":
                return "msedge";
            case "discord":
                return "discord";
            case "steamwebhelper":
            case "steam":
                return "steam";
            case "telegramdesktop":
                return "telegram";
        }

        return s;
    }

    static string PinKey(string path)
    {
        var label = Normalize(Label(path));
        if (targets.ContainsKey(path))
        {
            var name = Normalize(P.GetFileNameWithoutExtension(targets[path]));
            if (name != "update" && name != "launcher" && name != "applicationframehost" && name != "explorer" && name != "rundll32")
                return name;
        }

        return label;
    }

    class Cluster
    {
        public string key, file;
        public List<KeyValuePair<IntPtr, string>> windows = new List<KeyValuePair<IntPtr, string>>();
    }

    static List<Cluster> clusters = new List<Cluster>();
    [DllImport("kernel32")]
    static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32")]
    static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr proc, uint flags, System.Text.StringBuilder buf, ref int length);
    static string Executable(uint id)
    {
        IntPtr h = OpenProcess(4096, false, id);
        if (h == IntPtr.Zero)
            return "";
        try
        {
            int length = 2048;
            var sb = new System.Text.StringBuilder(length);
            return QueryFullProcessImageName(h, 0, sb, ref length) ? sb.ToString() : "";
        }
        finally
        {
            CloseHandle(h);
        }
    }

    [DllImport("user32", EntryPoint = "GetClassLongPtrW")]
    static extern IntPtr ClassIcon(IntPtr hwnd, int index);
    static FrameworkElement WindowIcon(Cluster g, string path, string name)
    {
        if (File.Exists(path))
            return IconFor(path, 29);
        try
        {
            if (g != null)
            {
                var h = ClassIcon(g.windows[0].Key, -14);
                if (h != IntPtr.Zero)
                    return new Image
                    {
                        Source = Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()),
                        Width = 29,
                        Height = 29
                    };
            }
        }
        catch
        {
        }

        var letter = T(name.Length == 0 ? "?" : name.Substring(0, 1).ToUpperInvariant(), 17, cyan, true);
        letter.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border
        {
            Child = letter,
            Background = B("#FF30475E"),
            Width = 29,
            Height = 29,
            CornerRadius = new CornerRadius(8)
        };
    }

    static Dictionary<uint, string> paths = new Dictionary<uint, string>();
    static IntPtr active;
    static bool IsOwn(IntPtr hwnd)
    {
        uint id;
        GetWindowThreadProcessId(hwnd, out id);
        return id == ownPid;
    }

    void PollApps()
    {
        var recent = Tasks();
        var fg = GetForegroundWindow();
        if (!IsOwn(fg))
            active = fg;
        var now = new Dictionary<uint, string>();
        var items = new List<Cluster>();
        foreach (var pair in recent)
        {
            uint pid;
            GetWindowThreadProcessId(pair.Key, out pid);
            string path;
            if (!paths.TryGetValue(pid, out path) && !now.TryGetValue(pid, out path))
            {
                path = Executable(pid);
            }

            now[pid] = path;
            var name = Normalize(P.GetFileNameWithoutExtension(path));
            if (name == "shellexperiencehost" || name == "startmenuexperiencehost" || name == "searchhost" || name == "textinputhost" || name == "systemsettingsbroker")
                continue;
            if (name == "explorer")
            {
                var buf = new System.Text.StringBuilder(100);
                GetClassName(pair.Key, buf, 100);
                if (buf.ToString() != "CabinetWClass" && buf.ToString() != "ExploreWClass")
                    continue;
            }

            if (name == "" || name == "applicationframehost")
            {
                var buf = new System.Text.StringBuilder(100);
                GetClassName(pair.Key, buf, 100);
                string title = pair.Value.ToLowerInvariant();
                string cls = buf.ToString();
                if (cls == "CabinetWClass" || cls == "ExploreWClass")
                    name = "explorer";
                else if (cls == "Steam" || title == "steam" || title.EndsWith(" - steam"))
                    name = "steam";
                else if (cls == "Chrome_WidgetWin_1" && title.Contains("google chrome"))
                    name = "chrome";
                else if (cls == "Chrome_WidgetWin_1" && title.Contains("microsoft edge"))
                    name = "msedge";
                else if (title.StartsWith("telegram") || title.EndsWith("telegram") || cls.Contains("Qt") && title.Contains("telegram"))
                    name = "telegram";
                else if (title.EndsWith("discord"))
                    name = "discord";
                else if (title.Contains("visual studio code"))
                    name = "code";
                else
                    name = "pid" + pid;
            }

            if (name.StartsWith("telegram"))
                name = "telegram";
            var g = items.FirstOrDefault(x => x.key == name);
            if (g == null)
            {
                g = new Cluster
                {
                    file = path,
                    key = name
                };
                items.Add(g);
            }

            g.windows.Add(pair);
        }

        clusters = items;
        paths = now;
    }

    static Cluster GroupFor(string key)
    {
        return clusters.FirstOrDefault(g => g.key == key);
    }

    static string ClusterName(Cluster g)
    {
        return String.IsNullOrEmpty(g.file) ? g.windows[0].Value : P.GetFileNameWithoutExtension(g.file);
    }

    static IntPtr previous;
    void SelectGroup(string key, string file, FrameworkElement button)
    {
        var group = GroupFor(key);
        if (group == null)
        {
            if (file != null)
                Open(file);
            return;
        }

        if (group.windows.Count == 1)
        {
            var h = group.windows[0].Key;
            if (previous == h && !IsIconic(h))
                ShowWindowAsync(h, 6);
            else
                FocusTask(h);
            return;
        }

        MenuFor(key, file, button);
    }

    void MenuFor(string key, string file, FrameworkElement item)
    {
        var list = new StackPanel();
        var g = GroupFor(key);
        list.Children.Add(Caption(file == null ? (g == null ? "VENTANAS" : ClusterName(g)) : Label(file)));
        if (g != null)
            foreach (var window in g.windows)
            {
                var h = window.Key;
                list.Children.Add(Link("\uE8A7", window.Value, () => FocusTask(h), 360, h == active ? cyan : white));
            }

        if (file != null)
        {
            list.Children.Add(Link("\uE710", "Abrir de nuevo", () => Open(file), 360, cyan));
            list.Children.Add(Link("\uE77A", "Desanclar", () =>
            {
                Dismiss();
                favorites.Remove(file);
                Save();
                Build();
            }, 360));
        }
        else if (g != null && File.Exists(g.file) && Normalize(ClusterName(g)) != "applicationframehost")
            list.Children.Add(Link("\uE718", "Anclar a Orbit", () =>
            {
                Dismiss();
                Pin(g.file);
            }, 360, cyan));
        PopupCard(list, 390, item);
    }

    Border DockItem(string file, Cluster group)
    {
        string key = file == null ? group.key : PinKey(file);
        string path = file ?? group.file;
        var title = file == null ? ClusterName(group) : Label(file);
        if (group != null)
            title += "  ·  " + group.windows.Count + (group.windows.Count == 1 ? " ventana" : " ventanas");
        bool selected = group != null && group.windows.Any(x => x.Key == active);
        var wrap = new Grid
        {
            Width = 42,
            Height = 46
        };
        FrameworkElement icon = file == null ? WindowIcon(group, path, title) : IconFor(path, 29);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.Margin = new Thickness(0, 0, 0, 4);
        wrap.Children.Add(icon);
        if (group != null)
        {
            wrap.Children.Add(new Border { Background = B(selected ? cyan : "#9DAFC6"), Width = selected ? 25 : 10, Height = 3, CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 1) });
            if (group.windows.Count > 1)
            {
                var count = T(group.windows.Count.ToString(), 10, "#0C1828", true);
                count.HorizontalAlignment = HorizontalAlignment.Center;
                wrap.Children.Add(new Border { Child = count, CornerRadius = new CornerRadius(9), Background = B(cyan), MinWidth = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top });
            }
        }

        Border button = null;
        button = Hit(wrap, title, () => SelectGroup(key, file, button), 1, selected ? "#2247E8DE" : "#00FFFFFF");
        Bounce(button);
        button.PreviewMouseLeftButtonDown += (s, e) => previous = active;
        button.MouseRightButtonUp += (a, b) => MenuFor(key, file, button);
        return button;
    }

    void RefreshTasks()
    {
        if (running == null || running.IsMouseOver)
            return;
        int limit = (int)(running.Width / 48);
        var pinned = favorites.Take(Math.Min(8, limit)).ToList();
        var extra = clusters.Where(g => !pinned.Any(f => PinKey(f) == g.key)).OrderBy(g => g.key).ToList();
        string stamp = String.Join("|", clusters.OrderBy(x => x.key).Select(g => g.key + ":" + g.windows.Count + ":" + g.windows.Any(w => w.Key == active))) + "#" + String.Join("|", pinned);
        if (stamp == lastTasks)
            return;
        lastTasks = stamp;
        running.Children.Clear();
        foreach (var file in pinned)
            running.Children.Add(DockItem(file, GroupFor(PinKey(file))));
        int slots = limit - pinned.Count;
        foreach (var item in extra.Take(extra.Count > slots ? Math.Max(0, slots - 1) : slots))
            running.Children.Add(DockItem(null, item));
        if (extra.Count > slots && slots > 0)
            running.Children.Add(Hit(I("\uE712", 18, dim), "Más ventanas", () => ShowPanel(1), 10));
    }

    void PopupCard(StackPanel content, double width, FrameworkElement near = null)
    {
        foreach (var bar in bars)
            bar.Dismiss();
        current = near == null ? 3 : 14;
        var bounds = screen.Bounds;
        var scroll = new ScrollViewer
        {
            Content = content,
            MaxHeight = bounds.Height / scale - Height - 68,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var w = new Window
        {
            Title = near == null ? "Orbit · Ajustes rápidos" : "Orbit · Ventanas",
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Topmost = true,
            Width = width,
            SizeToContent = SizeToContent.Height,
            Owner = this,
            FontFamily = FontFamily
        };
        w.Content = Glass(scroll, 20);
        panel = w;
        w.Closed += (a, b) =>
        {
            if (panel == w)
            {
                panel = null;
                current = -1;
            }
        };
        double x = near == null ? bounds.Right / scale - width - 12 : Left + near.TranslatePoint(new Point(near.ActualWidth / 2, 0), this).X - width / 2;
        w.Left = Math.Max(bounds.Left / scale + 8, Math.Min(bounds.Right / scale - width - 8, x));
        w.Top = Top;
        w.SourceInitialized += (a, b) => Blur(w);
        w.Loaded += (a, b) => w.Top = top ? Top + Height + 8 : Top - w.ActualHeight - 8;
        w.Deactivated += (a, b) =>
        {
            if (!testing && panel == w)
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (panel == w && !w.IsActive && !IsMouseOver)
                        Dismiss();
                }));
        };
        w.PreviewKeyDown += (a, b) =>
        {
            if (b.Key == Key.Escape)
                Dismiss();
        };
        w.Show();
        w.UpdateLayout();
        w.Top = top ? Top + Height + 8 : Top - w.ActualHeight - 8;
        w.Activate();
    }

    void QuickSettings()
    {
        var box = new StackPanel
        {
            Margin = new Thickness(10, 9, 10, 9)
        };
        var header = Row();
        var title = Fit("Ajustes rápidos", 324, 21);
        title.FontWeight = FontWeights.SemiBold;
        header.Children.Add(title);
        header.Children.Add(Hit(I("\uE711", 15, dim), "Cerrar", Dismiss, 7));
        box.Children.Add(header);
        var display = Row();
        display.Children.Add(I("\uE7F4", 25, cyan));
        display.Children.Add(Pair(T(bars.Count + " pantallas conectadas", 15, white, true), T("Aquí   ·   " + screen.Bounds.Width + " × " + screen.Bounds.Height + "   ·   " + (screen.Primary ? "Principal" : "Secundaria"), 12, dim)));
        box.Children.Add(Card(display, 15, "#155BF0D0"));
        box.Children.Add(Caption("TEMA"));
        var colors = Row();
        for (int i = 0; i < 4; i++)
        {
            int j = i;
            var item = new StackPanel
            {
                Width = 79,
                VerticalAlignment = VerticalAlignment.Center
            };
            var swatch = new Border
            {
                Width = 72,
                Height = 27,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(theme == j ? 2 : 1),
                BorderBrush = B(theme == j ? cyan : "#36CDD7FE"),
                Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(palette[i][0]), (Color)ColorConverter.ConvertFromString(palette[i][3]), 25)
            };
            item.Children.Add(swatch);
            var name = T(themes[i], 12, theme == j ? cyan : dim, true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 5, 0, 0);
            item.Children.Add(name);
            var b = Hit(item, themes[j], () =>
            {
                theme = j;
                SaveExtra();
                Build();
                QuickSettings();
            }, 4);
            b.Height = 56;
            colors.Children.Add(b);
        }

        box.Children.Add(colors);
        box.Children.Add(Caption("BARRA Y ESCRITORIO"));
        box.Children.Add(Link("\uE8B1", "Organizar módulos", () => ShowPanel(5), 365));
        box.Children.Add(Link("\uE74A", top ? "Colocar abajo" : "Colocar arriba", () =>
        {
            Dismiss();
            top = !top;
            Save();
            Build();
        }, 365));
        box.Children.Add(Link("\uE740", compact ? "Usar todo el ancho" : "Modo compacto", () =>
        {
            Dismiss();
            compact = !compact;
            Save();
            Build();
        }, 365));
        box.Children.Add(Link("\uE7F4", replace ? "Mostrar las barras de Windows" : "Ocultar las barras de Windows", ToggleBar, 365));
        box.Children.Add(Link("\uE713", "Configuración de Windows", () => Open("ms-settings:"), 365));
        box.Children.Add(Link("\uE7E8", "Salir y restaurar Windows", () => mainBar.Close(), 365, "#FFB2AC"));
        PopupCard(box, 420);
    }
}
