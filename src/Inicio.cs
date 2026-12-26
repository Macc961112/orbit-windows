using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Globalization;
using P = System.IO.Path;

partial class Orbit
{
    const int Home = 7, Network = 8, Sound = 9, Dates = 10, Power = 11, Clips = 12, AllApps = 13;
    static CultureInfo es = CultureInfo.GetCultureInfo("es-ES");
    static string[] titles =
    {
        "Buscar",
        "Ventanas",
        "Favoritos",
        "Ajustes",
        "Espacios",
        "Apariencia",
        "Rendimiento",
        "Inicio",
        "Red",
        "Sonido",
        "Calendario",
        "Energía",
        "Portapapeles",
        "Aplicaciones"
    };
    static string[] glyph =
    {
        "\uE721",
        "\uE7C4",
        "\uE734",
        "\uE713",
        "\uE8A9",
        "\uE790",
        "\uE9D9",
        "\uE80F",
        "\uE774",
        "\uE767",
        "\uE787",
        "\uE7E8",
        "\uE77F",
        "\uE71D"
    };
    StackPanel running;
    string lastTasks = "";
    int current = -1;
    TextBlock liveTime, liveNet;
    DateTime month = DateTime.Today;
    static Border Card(UIElement child, int pad = 14, string bg = "#0EFFFFFF")
    {
        return new Border
        {
            Child = child,
            Background = B(bg),
            CornerRadius = new CornerRadius(17),
            BorderThickness = new Thickness(1),
            BorderBrush = B("#19C0E7FF"),
            Padding = new Thickness(pad)
        };
    }

    static TextBlock Caption(string s)
    {
        var t = T(s, 12, dim, true);
        t.Margin = new Thickness(3, 13, 0, 9);
        return t;
    }

    static TextBlock Fit(string text, double width, int size = 14, string color = white)
    {
        var x = T(text, size, color);
        x.Width = width;
        x.TextTrimming = TextTrimming.CharacterEllipsis;
        return x;
    }

    static Border Link(string icon, string title, Action click, int width = 155, string color = white, bool active = false)
    {
        var row = Row();
        row.Children.Add(I(icon, 18, active ? cyan : color));
        var name = Fit(title, width - 54, 14, active ? cyan : color);
        name.Margin = new Thickness(12, 0, 0, 0);
        row.Children.Add(name);
        var h = Hit(row, title, click, 12, active ? "#2050EFDB" : "#00FFFFFF");
        h.Height = 40;
        return h;
    }

    void FocusTask(IntPtr h)
    {
        Dismiss();
        if (IsIconic(h))
            ShowWindowAsync(h, 9);
        SetForegroundWindow(h);
    }

    List<KeyValuePair<IntPtr, string>> Tasks()
    {
        var res = new List<KeyValuePair<IntPtr, string>>();
        IntPtr pane = panel == null ? IntPtr.Zero : new WindowInteropHelper(panel).Handle;
        EnumWindows((h, p) =>
        {
            int cloaked;
            if (h == handle || h == pane || IsOwn(h) || !IsWindowVisible(h) || (GetWindowLong(h, -20) & 128) != 0 || (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0))
                return true;
            string name = WindowCaption(h);
            if (name.Length > 0 && name != "Program Manager" && name != "Host de ventana de tareas" && name != "Host de ventana de aplicación" && name != "Windows Input Experience")
                res.Add(new KeyValuePair<IntPtr, string>(h, name));
            return true;
        }, IntPtr.Zero);
        return res;
    }

    void Spread(StackPanel r)
    {
        var area = replace ? screen.Bounds : screen.WorkingArea;
        double wide = area.Width / scale;
        if (!compact)
        {
            r.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double extra = wide - 26 - r.DesiredSize.Width;
            if (extra > 0)
            {
                var bars = r.Children.OfType<Border>().Where(b => b.Width == 1).ToArray();
                foreach (var line in bars)
                    line.Margin = M(9 + extra / (2 * Math.Max(1, bars.Length)));
            }
        }

        r.InvalidateMeasure();
        var glass = Glass(r, compact ? 22 : 0);
        glass.BorderBrush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#93D3F9FF"), (Color)ColorConverter.ConvertFromString("#334F6786"), 90);
        glass.Padding = new Thickness(10, 5, 10, 5);
        glass.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var box = new Viewbox
        {
            Child = glass,
            Stretch = Stretch.Uniform
        };
        Width = compact ? Math.Min(wide, glass.DesiredSize.Width) : wide;
        Height = Math.Ceiling(glass.DesiredSize.Height * Math.Min(1, Width / glass.DesiredSize.Width));
        if (!compact)
            glass.MinWidth = wide;
        Content = box;
        Left = area.Left / scale + (wide - Width) / 2;
        Top = top ? area.Top / scale : area.Bottom / scale - Height;
    }

    void Navigate(int id)
    {
        if (id == Home && panel != null && current == Home)
            Dismiss();
        else
            ShowPanel(id);
    }

    StackPanel Rail(int mode)
    {
        var nav = new StackPanel
        {
            Width = 175,
            Margin = new Thickness(6, 0, 13, 0)
        };
        var logo = Row();
        logo.Margin = new Thickness(10, 9, 0, 15);
        logo.Children.Add(I("\uE81E", 27, cyan));
        var mark = T("  O R B I T", 17, white, true);
        logo.Children.Add(mark);
        nav.Children.Add(logo);
        foreach (int item in new[]
        {
            Home,
            AllApps,
            1,
            2,
            4,
            6,
            Network,
            Sound,
            Clips,
            5,
            3,
            Power
        }

        )
        {
            int id = item;
            if (id == 6 || id == 5)
                nav.Children.Add(new Border { Height = 1, Background = B("#20FFFFFF"), Margin = new Thickness(10, 9, 12, 9) });
            nav.Children.Add(Link(glyph[id], titles[id], () => ShowPanel(id), 168, id == Power ? "#FFB2AC" : white, id == mode));
        }

        return nav;
    }

    StackPanel CalendarGrid(int width)
    {
        var box = new StackPanel
        {
            Width = width
        };
        var topRow = Row();
        var mon = Fit(month.ToString("MMMM yyyy", es).ToUpper(es), width - 76, 13, white);
        mon.FontWeight = FontWeights.SemiBold;
        topRow.Children.Add(mon);
        var days = new UniformGrid
        {
            Columns = 7,
            Rows = 7
        };
        Action draw = () =>
        {
            mon.Text = month.ToString("MMMM yyyy", es).ToUpper(es);
            days.Children.Clear();
            foreach (var ch in new[]
            {
                "L",
                "M",
                "X",
                "J",
                "V",
                "S",
                "D"
            }

            )
            {
                var t = T(ch, 11, dim, true);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                days.Children.Add(t);
            }

            var start = new DateTime(month.Year, month.Month, 1);
            var first = start.AddDays(-(((int)start.DayOfWeek + 6) % 7));
            for (int i = 0; i < 42; i++)
            {
                var date = first.AddDays(i);
                bool today = date == DateTime.Today;
                var t = T(date.Day.ToString(), 13, today ? "#10212C" : date.Month == month.Month ? white : "#74869D", today);
                t.HorizontalAlignment = HorizontalAlignment.Center;
                var b = new Border
                {
                    Child = t,
                    Height = 27,
                    Width = 28,
                    CornerRadius = new CornerRadius(10),
                    Background = today ? B(cyan) : Brushes.Transparent
                };
                days.Children.Add(b);
            }
        };
        foreach (int delta in new[]
        {
            -1,
            1
        }

        )
        {
            int d = delta;
            var b = Hit(I(d < 0 ? "\uE76B" : "\uE76C", 12), d < 0 ? "Anterior" : "Siguiente", () =>
            {
                month = month.AddMonths(d);
                draw();
            }, 8);
            b.Height = 28;
            topRow.Children.Add(b);
        }

        box.Children.Add(topRow);
        box.Children.Add(days);
        draw();
        return box;
    }

    StackPanel Aside()
    {
        var side = new StackPanel
        {
            Width = 271,
            Margin = new Thickness(16, 0, 0, 0)
        };
        var head = new StackPanel();
        liveTime = T(DateTime.Now.ToString("HH:mm:ss"), 34, white, true);
        head.Children.Add(liveTime);
        head.Children.Add(T(DateTime.Now.ToString("dddd, d 'de' MMMM", es), 14, cyan));
        side.Children.Add(Card(head, 15, "#2055BDCB"));
        var cal = Card(CalendarGrid(239));
        cal.Margin = new Thickness(0, 12, 0, 0);
        side.Children.Add(cal);
        side.Children.Add(Caption("CARPETAS"));
        foreach (var entry in new[]
        {
            new[]
            {
                "\uE8B7",
                "Explorador",
                "shell:MyComputerFolder"
            },
            new[]
            {
                "\uE896",
                "Descargas",
                "shell:Downloads"
            },
            new[]
            {
                "\uE8A5",
                "Documentos",
                "shell:Personal"
            },
            new[]
            {
                "\uEB9F",
                "Imágenes",
                "shell:My Pictures"
            }
        }

        )
        {
            var dest = entry[2];
            side.Children.Add(Link(entry[0], entry[1], () => Open(dest), 247));
        }

        return side;
    }

    static IEnumerable<string> Recent()
    {
        try
        {
            return new DirectoryInfo(Folder(Environment.SpecialFolder.Recent)).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTimeUtc).Take(20).Select(f => f.FullName).ToArray();
        }
        catch
        {
            return new string[0];
        }
    }

    void Dashboard(StackPanel list)
    {
        var hero = new StackPanel();
        hero.Children.Add(T((DateTime.Now.Hour < 12 ? "Buenos días" : DateTime.Now.Hour < 19 ? "Buenas tardes" : "Buenas noches") + ", " + Environment.UserName, 24, white, true));
        var shortcuts = Row();
        shortcuts.Margin = new Thickness(0, 12, 0, 0);
        for (int i = 0; i < 3; i++)
        {
            int j = i;
            var b = Link(new[] { "\uE9D9", "\uE943", "\uE714" }[i], spaces[i], () =>
            {
                selected = j;
                ShowPanel(4);
            }, 148, white);
            b.Background = B("#18FFFFFF");
            shortcuts.Children.Add(b);
        }

        hero.Children.Add(shortcuts);
        list.Children.Add(Card(hero, 15, "#195F74C7"));
        var heading = Row();
        var pin = Fit("Anclados", 338, 17);
        pin.FontWeight = FontWeights.SemiBold;
        heading.Children.Add(pin);
        heading.Children.Add(Hit(T("Todas las apps   ›", 13, cyan, true), "Aplicaciones", () => ShowPanel(AllApps), 10));
        list.Children.Add(heading);
        var grid = new UniformGrid
        {
            Columns = 5
        };
        foreach (var entry in favorites.Take(10))
        {
            var f = entry;
            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };
            var icon = IconFor(f, 32);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(icon);
            var label = Fit(Label(f).Replace("Visual Studio Code", "VS Code").Replace("File Explorer", "Explorador").Replace("Google Chrome", "Chrome"), 85, 12);
            label.TextAlignment = TextAlignment.Center;
            label.Margin = new Thickness(0, 7, 0, 0);
            stack.Children.Add(label);
            var tile = Hit(stack, Label(f), () => Open(f), 0, "#0CFFFFFF");
            tile.Height = 80;
            tile.Margin = new Thickness(3);
            grid.Children.Add(tile);
        }

        if (favorites.Count < 10)
        {
            var sym = I("\uE710", 19, cyan);
            sym.HorizontalAlignment = HorizontalAlignment.Center;
            var plus = Hit(sym, "Añadir favorito", () => ShowPanel(2), 0, "#0CFFFFFF");
            plus.Height = 80;
            plus.Margin = new Thickness(3);
            grid.Children.Add(plus);
        }

        list.Children.Add(grid);
        list.Children.Add(Caption("RECIENTES"));
        var recent = Recent().Take(3).ToArray();
        if (recent.Length == 0)
            list.Children.Add(T("Aún no hay archivos recientes.", 14, dim));
        foreach (var entry in recent)
        {
            string f = entry;
            list.Children.Add(Link("\uE8A5", Label(f), () => Open(f), 475));
        }
    }

    [DllImport("user32.dll")]
    static extern bool LockWorkStation();
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class AudioEnum
    {
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices
    {
        void Skip();
        void Default(int flow, int role, out Device d);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device
    {
        void Activate(ref Guid iid, uint ctx, IntPtr p, [MarshalAs(UnmanagedType.Interface)] out Endpoint e);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Endpoint
    {
        void Skip1();
        void Skip2();
        void Skip3();
        void Skip4();
        void Set(float v, ref Guid g);
        void Skip6();
        void Get(out float v);
    }

    void AudioControls(StackPanel list)
    {
        try
        {
            var devs = (Devices)new AudioEnum();
            Device device;
            devs.Default(0, 1, out device);
            Guid iid = typeof(Endpoint).GUID;
            Endpoint audio;
            device.Activate(ref iid, 23, IntPtr.Zero, out audio);
            float v;
            audio.Get(out v);
            var box = new StackPanel();
            var label = T("Volumen   " + Math.Round(v * 100) + "%", 18, cyan, true);
            box.Children.Add(label);
            var slider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Value = v * 100,
                Margin = new Thickness(5, 18, 5, 12),
                IsMoveToPointEnabled = true
            };
            slider.ValueChanged += (a, b) =>
            {
                try
                {
                    Guid ctx = Guid.Empty;
                    audio.Set((float)(slider.Value / 100), ref ctx);
                    label.Text = "Volumen   " + Math.Round(slider.Value) + "%";
                }
                catch
                {
                    label.Text = "Vuelve a abrir Sonido para actualizar la salida";
                }
            };
            box.Children.Add(slider);
            list.Children.Add(Card(box));
        }
        catch
        {
            list.Children.Add(T("No hay una salida de audio disponible.", 14, dim));
        }

        var controls = Row();
        foreach (var id in new[]
        {
            177,
            179,
            176,
            173
        }

        )
        {
            byte k = (byte)id;
            controls.Children.Add(Hit(I(id == 177 ? "\uE892" : id == 176 ? "\uE893" : id == 179 ? "\uE768" : "\uE74F", 19, cyan), id == 173 ? "Silenciar" : id == 179 ? "Reproducir o pausar" : id == 177 ? "Anterior" : "Siguiente", () => Media(k), 26, "#12FFFFFF"));
        }

        controls.Margin = new Thickness(0, 18, 0, 18);
        list.Children.Add(controls);
        list.Children.Add(Link("\uE767", "Dispositivos de audio", () => Open("ms-settings:sound"), 420));
        list.Children.Add(Link("\uE9D9", "Mezclador por aplicación", () => Open("ms-settings:apps-volume"), 420));
    }

    void PowerConfirm(string title, string arg)
    {
        Dismiss();
        if (MessageBox.Show(title + " el equipo ahora? Guarda primero tu trabajo.", "Orbit  ·  Energía", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
        {
            try
            {
                Process.Start(new ProcessStartInfo(P.Combine(Environment.SystemDirectory, "shutdown.exe"), arg + " /t 0") { UseShellExecute = false, CreateNoWindow = true });
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message);
            }
        }
    }

    void Custom(int mode, StackPanel list)
    {
        if (mode == Home)
        {
            Dashboard(list);
            return;
        }

        if (mode == Network)
        {
            liveNet = T(down.Text + "        " + up.Text, 21, cyan, true);
            list.Children.Add(Card(liveNet));
            list.Children.Add(Caption("CONEXIONES ACTIVAS"));
            if (interfaces != null)
                foreach (var n in interfaces)
                    list.Children.Add(Link("\uE774", n.Name, () => Open("ms-settings:network"), 438));
            list.Children.Add(Caption("CONFIGURACIÓN"));
            list.Children.Add(Link("\uE701", "Wi-Fi", () => Open("ms-settings:network-wifi"), 410));
            list.Children.Add(Link("\uE839", "Ethernet", () => Open("ms-settings:network-ethernet"), 410));
            list.Children.Add(Link("\uE705", "VPN", () => Open("ms-settings:network-vpn"), 410));
            return;
        }

        if (mode == Dates)
        {
            list.Children.Add(Card(T(DateTime.Today.ToString("dddd, d MMMM yyyy", es), 18, cyan, true)));
            list.Children.Add(Link("\uE823", "Reloj, alarmas y temporizador", () => Open("ms-clock:"), 415));
            list.Children.Add(Link("\uE91C", "Notificaciones de Windows", () => Keys(78), 415));
            list.Children.Add(Link("\uE823", "Fecha y zona horaria", () => Open("ms-settings:dateandtime"), 415));
            return;
        }

        if (mode == Sound)
        {
            AudioControls(list);
            return;
        }

        if (mode == Clips)
        {
            list.Children.Add(Card(T("Orbit no guarda copias del portapapeles.", 15, dim)));
            list.Children.Add(Link("\uE77F", "Abrir historial de Windows", () => Keys(86), 420));
            list.Children.Add(Link("\uE71B", "Guardar enlace copiado en Favoritos", SaveLink, 420));
            list.Children.Add(Link("\uE713", "Preferencias del portapapeles", () => Open("ms-settings:clipboard"), 420));
            return;
        }

        if (mode == Power)
        {
            list.Children.Add(Link("\uE72E", "Bloquear sesión", () =>
            {
                Dismiss();
                LockWorkStation();
            }, 425));
            list.Children.Add(Link("\uE777", "Reiniciar", () => PowerConfirm("¿Reiniciar", "/r"), 425));
            list.Children.Add(Link("\uE7E8", "Apagar", () => PowerConfirm("¿Apagar", "/s"), 425, "#FFAFA4"));
            list.Children.Add(Caption("ORBIT"));
            list.Children.Add(Link("\uE711", "Cerrar Orbit y restaurar las barras", () => mainBar.Close(), 430));
        }
    }

    void SaveLink()
    {
        try
        {
            Uri uri;
            if (Clipboard.ContainsText() && Uri.TryCreate(Clipboard.GetText().Trim(), UriKind.Absolute, out uri) && uri.Scheme == "https")
            {
                Pin(uri.AbsoluteUri);
                ShowPanel(2);
            }
            else
                MessageBox.Show("Copia primero un enlace https://");
        }
        catch
        {
            MessageBox.Show("El portapapeles está ocupado.");
        }
    }

    static Dictionary<string, string> packaged = new Dictionary<string, string>();
    void LoadApps()
    {
        var th = new System.Threading.Thread(() =>
        {
            try
            {
                var results = new Dictionary<string, string>();
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder = sh.NameSpace("shell:AppsFolder");
                foreach (dynamic item in folder.Items())
                {
                    string id = item.Path;
                    string name = item.Name;
                    if (!String.IsNullOrEmpty(id) && id.Contains("!") && !id.Contains("\\") && !String.IsNullOrEmpty(name))
                        results["shell:AppsFolder\\" + id] = name;
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    packaged = results;
                }));
            }
            catch
            {
            }
        });
        th.IsBackground = true;
        th.SetApartmentState(System.Threading.ApartmentState.STA);
        th.Start();
    }

    void ShowPanel(int mode)
    {
        if (mode == 3)
        {
            QuickSettings();
            return;
        }

        foreach (var bar in bars)
            bar.Dismiss();
        current = mode;
        Opacity = 1;
        IsHitTestVisible = true;
        var bounds = screen.Bounds;
        double ratio = Math.Min(1, Math.Min((bounds.Width / scale - 24) / 1020, (bounds.Height / scale - Height - 32) / 632));
        ratio = Math.Max(.25, ratio);
        var w = new Window
        {
            Title = "Orbit · " + titles[mode],
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Topmost = true,
            Width = 1020 * ratio,
            Height = 632 * ratio,
            Owner = this,
            FontFamily = FontFamily
        };
        panel = w;
        w.Closed += (a, b) =>
        {
            if (panel == w)
            {
                panel = null;
                stats = null;
                liveNet = liveTime = null;
                current = -1;
            }
        };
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
        var body = Row();
        body.Margin = new Thickness(6, 5, 6, 5);
        body.Children.Add(Rail(mode));
        body.Children.Add(new Border { Background = B("#20FFFFFF"), Width = 1, Height = 580, Margin = new Thickness(0, 0, 16, 0) });
        var content = new StackPanel
        {
            Width = 483,
            Height = 586
        };
        body.Children.Add(content);
        body.Children.Add(Aside());
        var glass = Glass(body, 26);
        glass.Width = 1020;
        glass.Height = 632;
        w.Content = new Viewbox
        {
            Child = glass
        };
        var input = new TextBox
        {
            MaxLength = 512,
            Background = Brushes.Transparent,
            Foreground = B(white),
            CaretBrush = B(cyan),
            FontSize = 17,
            Width = 369,
            Padding = new Thickness(6),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var sr = Row();
        sr.Children.Add(I("\uE721", 20, cyan));
        var overlay = new Grid();
        var hint = T("Buscar aplicaciones, ventanas y archivos…", 15, dim);
        hint.Margin = M(8);
        hint.IsHitTestVisible = false;
        overlay.Children.Add(hint);
        overlay.Children.Add(input);
        sr.Children.Add(overlay);
        sr.Children.Add(Hit(I("\uE711", 15, dim), "Cerrar", Dismiss, 9));
        var searchCard = Card(sr, 5, "#13D6F0FF");
        searchCard.Padding = new Thickness(15, 1, 6, 1);
        searchCard.Margin = new Thickness(0, 0, 0, 13);
        content.Children.Add(searchCard);
        var list = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = list,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Height = 520
        };
        content.Children.Add(scroll);
        Action first = null;
        int limit = 36;
        Action<string, Action, FrameworkElement, Action> add = (name, action, icon, extra) =>
        {
            if (first == null)
                first = action;
            var row = Row();
            var inner = Row();
            inner.Children.Add(icon);
            var title = Fit(name, 335, 15);
            title.Margin = M(10);
            inner.Children.Add(title);
            var h = Hit(inner, name, action);
            h.Height = 43;
            row.Children.Add(h);
            if (extra != null)
            {
                bool remove = (mode == 2 || mode == 4) && input.Text.Trim() == "";
                row.Children.Add(Hit(I(remove ? "\uE738" : "\uE710", 15, cyan), remove ? "Quitar" : "Anclar", extra));
            }

            list.Children.Add(row);
        };
        Action fill = null;
        fill = () =>
        {
            list.Children.Clear();
            stats = null;
            liveNet = null;
            first = null;
            string q = input.Text.Trim();
            hint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            int page = q.Length > 0 ? 0 : mode;
            if (page != Home)
            {
                var heading = T(titles[page], 22, white, true);
                heading.Margin = new Thickness(3, 0, 0, 11);
                list.Children.Add(heading);
            }

            if (page == 0 || page == AllApps || page == 1)
            {
                Func<string, bool> match = s => s.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
                if (page != 1)
                {
                    var items = favorites.Concat(apps).Concat(packaged.Keys).Where(x => match(Label(x))).GroupBy(x => Label(x), StringComparer.CurrentCultureIgnoreCase).Select(g => g.First()).OrderBy(x => !Label(x).StartsWith(q, StringComparison.CurrentCultureIgnoreCase)).ThenBy(x => Label(x)).ToArray();
                    if (page == 0)
                        list.Children.Add(Caption("APLICACIONES Y FAVORITOS"));
                    foreach (var f in items.Take(limit))
                    {
                        var path = f;
                        Action pin = null;
                        if (!favorites.Contains(f))
                            pin = () =>
                            {
                                Pin(path);
                                ShowPanel(2);
                            };
                        add(Label(f), () => Open(path), IconFor(f, 21), pin);
                    }

                    if (items.Length > limit)
                        list.Children.Add(Link("\uE70D", "Mostrar más  ·  " + (items.Length - limit) + " restantes", () =>
                        {
                            var offset = scroll.VerticalOffset;
                            limit += 36;
                            fill();
                            scroll.ScrollToVerticalOffset(offset);
                        }, 425, cyan));
                }

                if (page != AllApps)
                {
                    var windows = Tasks().Where(x => match(x.Value)).ToArray();
                    if (page == 0 && windows.Length > 0)
                        list.Children.Add(Caption("VENTANAS"));
                    foreach (var pair in windows)
                    {
                        IntPtr h = pair.Key;
                        add(pair.Value, () => FocusTask(h), I("\uE8A7", 19, violet), null);
                    }

                    if (page == 1 && windows.Length == 0)
                        list.Children.Add(T("No hay más ventanas abiertas.", 14, dim));
                }

                if (q != "")
                {
                    foreach (var f in Recent().Where(x => match(Label(x))).Take(6))
                    {
                        var path = f;
                        add(Label(f), () => Open(path), I("\uE8A5", 18, cyan), null);
                    }

                    list.Children.Add(Link("\uE774", "Buscar en la web · " + q, () => Open("https://www.google.com/search?q=" + Uri.EscapeDataString(q)), 425, cyan));
                }
            }
            else if (page == 2)
            {
                add("Añadir aplicación o archivo", () =>
                {
                    Dismiss();
                    var dlg = new Microsoft.Win32.OpenFileDialog
                    {
                        DereferenceLinks = false
                    };
                    if (dlg.ShowDialog() == true)
                        Pin(dlg.FileName);
                    ShowPanel(2);
                }, I("\uE710", 19, cyan), null);
                add("Añadir enlace HTTPS del portapapeles", SaveLink, I("\uE71B", 19, cyan), null);
                foreach (var f in favorites)
                {
                    var path = f;
                    add(Label(f), () => Open(path), IconFor(f, 22), () =>
                    {
                        favorites.Remove(path);
                        Save();
                        Build();
                        ShowPanel(2);
                    });
                }
            }
            else if (page >= Home)
                Custom(page, list);
            else
                ToolsPanel(page, list, add);
            scroll.ScrollToTop();
        };
        var debounce = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(95)
        };
        debounce.Tick += (a, b) =>
        {
            debounce.Stop();
            fill();
        };
        w.Closed += (a, b) => debounce.Stop();
        input.TextChanged += (a, b) =>
        {
            limit = 36;
            debounce.Stop();
            debounce.Start();
        };
        input.KeyDown += (a, b) =>
        {
            if (b.Key == Key.Enter && input.Text.Trim() != "")
            {
                if (debounce.IsEnabled)
                {
                    debounce.Stop();
                    fill();
                }

                if (first != null)
                    first();
            }
        };
        w.Left = bounds.Left / scale + 10;
        if (mode == Network || mode == Sound || mode == Dates || mode == 3 || mode == Clips)
            w.Left = bounds.Right / scale - w.Width - 10;
        w.Top = top ? Top + Height + 8 : Top - w.Height - 8;
        fill();
        w.Show();
        Blur(w);
        if (!testing)
            w.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.45, 1, TimeSpan.FromMilliseconds(120)));
        w.Activate();
        input.Focus();
    }
}
