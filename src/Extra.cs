using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Threading;
using Screen = System.Windows.Forms.Screen;
using P = System.IO.Path;

partial class Orbit
{
    [DllImport("user32", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
    [DllImport("user32")]
    static extern uint GetWindowThreadProcessId(IntPtr h, out uint id);
    [DllImport("user32")]
    static extern bool IsWindow(IntPtr h);
    [DllImport("user32")]
    static extern bool ShowWindow(IntPtr h, int cmd);
    static IEnumerable<IntPtr> Bars()
    {
        foreach (var cls in new[]
        {
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd"
        }

        )
        {
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero)
                yield return h;
        }
    }

    static void Recover()
    {
        foreach (var h in Bars())
            ShowWindowAsync(h, 8);
    }

    static string token;
    EventWaitHandle pulse, finish;
    Process watcher;
    static bool replace = true;
    bool testing, emergency;
    static EventWaitHandle rescue;
    static void Guard(string[] args)
    {
        var changed = new HashSet<IntPtr>();
        try
        {
            using (var live = EventWaitHandle.OpenExisting(args[1]))
            using (var stop = EventWaitHandle.OpenExisting(args[1] + "_stop"))
            {
                IntPtr owner = new IntPtr(long.Parse(args[2]));
                uint pid;
                var age = Stopwatch.StartNew();
                int attempts = 0;
                while (!stop.WaitOne(0) && IsWindow(owner) && GetWindowThreadProcessId(owner, out pid) != 0 && pid == uint.Parse(args[3]))
                {
                    if (live.WaitOne(0))
                        age.Restart();
                    if (age.ElapsedMilliseconds > 5500)
                        break;
                    // SW_HIDE is intentional in game mode. The heartbeat detects failures.
                    if (IsIconic(owner))
                        break;
                    var bars = Bars().ToArray();
                    if (bars.Any(IsWindowVisible))
                    {
                        if (++attempts > 5)
                            break;
                        foreach (var bar in bars.Where(IsWindowVisible))
                        {
                            changed.Add(bar);
                            ShowWindowAsync(bar, 0);
                        }
                    }
                    else
                        attempts = 0;
                    if (stop.WaitOne(550))
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            Log(ex);
        }
        finally
        {
            foreach (var h in Bars().Where(changed.Contains))
                ShowWindowAsync(h, 8);
        }
    }

    static void Log(Exception ex)
    {
        try
        {
            File.AppendAllText(P.Combine(root, "orbit-errors.log"), DateTime.Now + " " + ex + Environment.NewLine);
        }
        catch
        {
        }
    }

    void StartGuard()
    {
        if (testing || watcher != null || !replace)
            return;
        try
        {
            token = "Local\\Orbit_" + Guid.NewGuid().ToString("N");
            pulse = new EventWaitHandle(true, EventResetMode.AutoReset, token);
            finish = new EventWaitHandle(false, EventResetMode.ManualReset, token + "_stop");
            watcher = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--guard " + token + " " + handle.ToInt64() + " " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true });
        }
        catch (Exception ex)
        {
            Log(ex);
            replace = false;
            StopGuard();
            Build();
        }
    }

    void StopGuard()
    {
        if (finish != null)
            finish.Set();
        if (watcher != null)
        {
            if (!watcher.WaitForExit(1500) || watcher.ExitCode != 0)
                Recover();
            watcher.Dispose();
            watcher = null;
        }

        if (finish != null)
        {
            finish.Dispose();
            pulse.Dispose();
            finish = null;
            pulse = null;
        }
    }

    void ToggleBar()
    {
        Dismiss();
        replace = !replace;
        mainBar.winHeld = 0;
        if (replace)
            mainBar.StartGuard();
        else
            mainBar.StopGuard();
        SaveExtra();
        Build();
    }

    static string options = P.Combine(root, "orbit-settings.txt");
    static int theme;
    string[] themes =
    {
        "Aurora",
        "Obsidiana",
        "Hielo",
        "Neón"
    };
    static string[][] palette =
    {
        new[]
        {
            "#DF254653",
            "#EC101D30",
            "#ED101726",
            "#DE322857"
        },
        new[]
        {
            "#F02F343B",
            "#F0121317",
            "#F017181D",
            "#EF282A31"
        },
        new[]
        {
            "#BF427585",
            "#CF25415B",
            "#CF213852",
            "#B837617A"
        },
        new[]
        {
            "#D837215F",
            "#E3141237",
            "#E10C1B30",
            "#D8115148"
        }
    };
    string[] modules =
    {
        "Favoritos",
        "Espacios",
        "Recursos",
        "Red",
        "Música",
        "Herramientas",
        "Reloj"
    };
    string[] spaces =
    {
        "Trading",
        "Desarrollo",
        "Edición"
    };
    List<string>[] groups =
    {
        new List<string>(),
        new List<string>(),
        new List<string>()
    };
    int selected;
    List<int> order = new List<int>
    {
        0,
        1,
        2,
        3,
        4,
        5,
        6
    };
    HashSet<int> muted = new HashSet<int>();
    void LoadExtra()
    {
        foreach (var f in apps)
        {
            string name = Label(f);
            if (name == "Vela" || name == "NinjaTrader")
                groups[0].Add(f);
            if (name == "Strata" || name == "Visual Studio Code")
                groups[1].Add(f);
            if (name == "Agency Editor" || name == "OBS Studio")
                groups[2].Add(f);
        }

        for (int i = 0; i < 3; i++)
            groups[i] = groups[i].GroupBy(x => Label(x)).Select(g => g.First()).ToList();
        if (!File.Exists(options))
            return;
        try
        {
            var lines = File.ReadAllLines(options);
            theme = Math.Abs(int.Parse(lines[0]) % 4);
            replace = lines[1] == "True";
            var ids = lines[2].Split(',').Select(int.Parse).ToList();
            if (ids.OrderBy(i => i).SequenceEqual(Enumerable.Range(0, 7)))
                order = ids;
            foreach (var x in lines[3].Split(','))
            {
                int id;
                if (int.TryParse(x, out id))
                    muted.Add(id);
            }

            for (int i = 0; i < 3; i++)
                groups[i] = lines[4 + i].Split('|').Where(s => s.Length > 0 && (File.Exists(s) || Directory.Exists(s) || s.StartsWith("https://") || s.StartsWith("shell:AppsFolder"))).ToList();
        }
        catch (Exception ex)
        {
            Log(ex);
        }
    }

    void SaveExtra()
    {
        try
        {
            File.WriteAllLines(options, new[] { theme.ToString(), replace.ToString(), String.Join(",", order), String.Join(",", muted) }.Concat(groups.Select(g => String.Join("|", g))));
        }
        catch (Exception ex)
        {
            Log(ex);
        }
    }

    static void Bounce(FrameworkElement e)
    {
        var scale = new ScaleTransform();
        e.RenderTransformOrigin = new Point(.5, .65);
        e.RenderTransform = scale;
        Action<double> zoom = n =>
        {
            var a = new DoubleAnimation(n, TimeSpan.FromMilliseconds(145))
            {
                EasingFunction = new QuadraticEase
                {
                    EasingMode = EasingMode.EaseOut
                }
            };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        };
        e.MouseEnter += (s, a) => zoom(1.23);
        e.MouseLeave += (s, a) => zoom(1);
    }

    static void Media(byte key)
    {
        keybd_event(key, 0, 1, IntPtr.Zero);
        keybd_event(key, 0, 3, IntPtr.Zero);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct VideoMemory
    {
        public ulong total, free, used;
    }

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out VideoMemory memory);
    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
    TextBlock stats;
    void Status()
    {
        if (stats == null)
            return;
        var lines = new List<string>
        {
            "RAM    " + ram.ToolTip
        };
        if (device != IntPtr.Zero)
            try
            {
                VideoMemory v;
                uint watts;
                if (nvmlDeviceGetMemoryInfo(device, out v) == 0)
                    lines.Add(String.Format("VRAM    {0:F1} de {1:F1} GB", v.used / 1073741824.0, v.total / 1073741824.0));
                lines.Add(gpu.ToolTip + (nvmlDeviceGetPowerUsage(device, out watts) == 0 ? "    ·    " + (watts / 1000.0).ToString("F0") + " W" : ""));
            }
            catch
            {
            }

        try
        {
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
                lines.Add(d.Name + "    " + (d.AvailableFreeSpace >> 30) + " GB libres de " + (d.TotalSize >> 30) + " GB");
        }
        catch
        {
        }

        stats.Text = String.Join(Environment.NewLine, lines);
    }

    void Modules(UIElementCollection c)
    {
        foreach (int id in order.Where(i => !muted.Contains(i)))
        {
            c.Add(Sep());
            switch (id)
            {
                case 0:
                    running = Row();
                    running.Width = Math.Max(9, Math.Min(18, Math.Floor((screen.Bounds.Width / scale - 1150) / 48))) * 48;
                    c.Add(running);
                    RefreshTasks();
                    c.Add(Hit(I("\uE734", 20, cyan), "Favoritos", () => ShowPanel(2)));
                    break;
                case 1:
                    c.Add(Hit(I("\uE8A9", 21, violet), "Espacios de trabajo", () => ShowPanel(4)));
                    break;
                case 2:
                    var gauges = Row();
                    gauges.Children.Add(cpu);
                    gauges.Children.Add(gpu);
                    gauges.Children.Add(ram);
                    gauges.Children.Add(thermal);
                    gauges.Cursor = System.Windows.Input.Cursors.Hand;
                    gauges.MouseLeftButtonUp += (a, b) => ShowPanel(6);
                    cpu.ToolTip = "Rendimiento del equipo";
                    c.Add(gauges);
                    break;
                case 3:
                    var net = Pair(down, up);
                    net.Width = 93;
                    c.Add(Hit(net, "Tráfico de las interfaces activas", () => ShowPanel(Network), 2));
                    break;
                case 4:
                    c.Add(Hit(I("\uE892", 16), "Anterior", () => Media(177), 4));
                    c.Add(Hit(I("\uE768", 19, cyan), "Reproducir o pausar", () => Media(179), 6));
                    c.Add(Hit(I("\uE893", 16), "Siguiente", () => Media(176), 4));
                    break;
                case 5:
                    c.Add(Hit(I("\uE77F", 18), "Historial de portapapeles de Windows", () => ShowPanel(Clips), 7));
                    var vol = Hit(I("\uE767", 19), "Sonido · Rueda para volumen · Clic derecho para silenciar", () => ShowPanel(Sound), 6);
                    vol.MouseWheel += (a, b) => Media((byte)(b.Delta > 0 ? 175 : 174));
                    vol.MouseRightButtonUp += (a, b) => Media(173);
                    c.Add(vol);
                    break;
                case 6:
                    var time = Pair(clock, date);
                    time.Width = 86;
                    c.Add(Hit(time, "Calendario y notificaciones", () => ShowPanel(Dates), 5));
                    break;
            }
        }
    }

    void ToolsPanel(int mode, StackPanel list, Action<string, Action, FrameworkElement, Action> add)
    {
        Action<int> refresh = m =>
        {
            SaveExtra();
            Build();
            ShowPanel(m);
        };
        if (mode == 4)
        {
            var row = Row();
            for (int i = 0; i < 3; i++)
            {
                int j = i;
                row.Children.Add(Hit(T(spaces[i], 14, j == selected ? cyan : dim, true), spaces[i], () =>
                {
                    selected = j;
                    ShowPanel(4);
                }, 14, j == selected ? "#254EDDBD" : "#00FFFFFF"));
            }

            list.Children.Add(row);
            var group = groups[selected];
            if (group.Count > 0)
                add("Abrir grupo  ·  " + group.Count + " accesos", () =>
                {
                    Dismiss();
                    foreach (var path in group.ToArray())
                        Open(path);
                }, I("\uE768", 19, cyan), null);
            foreach (var entry in group)
            {
                var path = entry;
                add(Label(path), () => Open(path), IconFor(path, 20), () =>
                {
                    group.Remove(path);
                    refresh(4);
                });
            }

            list.Children.Add(T("   Añadir desde favoritos", 13, dim, true));
            foreach (var entry in favorites.Except(group))
            {
                var path = entry;
                add(Label(path), () =>
                {
                    group.Add(path);
                    refresh(4);
                }, I("\uE710", 17, cyan), null);
            }

            return;
        }

        if (mode == 5)
        {
            add("Tema   ·   " + themes[theme], () =>
            {
                theme = (theme + 1) % 4;
                refresh(5);
            }, I("\uE790", 20, cyan), null);
            list.Children.Add(T("   Pulsa un módulo para mostrarlo u ocultarlo", 13, dim));
            foreach (var item in order)
            {
                int id = item;
                var row = Row();
                var t = T(modules[id], 15, muted.Contains(id) ? dim : white, true);
                t.Width = 230;
                row.Children.Add(Hit(I(muted.Contains(id) ? "\uE739" : "\uE73A", 18, cyan), "Activar o desactivar", () =>
                {
                    if (!muted.Add(id))
                        muted.Remove(id);
                    refresh(5);
                }));
                row.Children.Add(Hit(t, modules[id], () =>
                {
                    if (!muted.Add(id))
                        muted.Remove(id);
                    refresh(5);
                }));
                foreach (int delta in new[]
                {
                    -1,
                    1
                }

                )
                {
                    int d = delta;
                    row.Children.Add(Hit(I(d < 0 ? "\uE70E" : "\uE70D", 15), "Mover", () =>
                    {
                        int pos = order.IndexOf(id);
                        int to = Math.Min(6, Math.Max(0, pos + d));
                        order.RemoveAt(pos);
                        order.Insert(to, id);
                        refresh(5);
                    }));
                }

                list.Children.Add(row);
            }

            return;
        }

        if (mode == 6)
        {
            list.Children.Add(T("   Rendimiento", 18, cyan, true));
            stats = T("", 16);
            stats.Margin = new Thickness(14, 12, 8, 12);
            stats.LineHeight = 30;
            list.Children.Add(stats);
            Status();
            add("Administrador de tareas", () => Open(P.Combine(Environment.SystemDirectory, "Taskmgr.exe")), I("\uE9D9"), null);
            add("Almacenamiento", () => Open("ms-settings:storagesense"), I("\uE7F1"), null);
            return;
        }

        add(replace ? "Mostrar barra de Windows" : "Ocultar barra de Windows", ToggleBar, I("\uE7F4", 20, cyan), null);
        add("Temas y módulos   ·   " + themes[theme], () => ShowPanel(5), I("\uE790", 19, violet), null);
        add("Espacios de trabajo", () => ShowPanel(4), I("\uE8A9"), null);
        add("Rendimiento del equipo", () => ShowPanel(6), I("\uE9D9"), null);
        add(top ? "Mover abajo" : "Mover arriba", () =>
        {
            Dismiss();
            top = !top;
            Save();
            Build();
        }, I("\uE74A"), null);
        add("Cerrar Orbit y recuperar Windows", () => mainBar.Close(), I("\uE711", 18, "#FFA1A9"), null);
        if (emergency)
            list.Children.Add(T("   Ctrl + Alt + F11   ·   Alternar barra de Windows", 12, dim));
        add("Descargas", () => Open(P.Combine(Folder(Environment.SpecialFolder.UserProfile), "Downloads")), I("\uE896"), null);
        add("Documentos", () => Open(Folder(Environment.SpecialFolder.MyDocuments)), I("\uE8B7"), null);
        add("Mezclador de volumen", () => Open("ms-settings:apps-volume"), I("\uE767"), null);
    }
}
