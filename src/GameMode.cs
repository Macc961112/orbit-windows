using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Threading;

partial class Orbit
{
    // Keep the window handle alive for shortcuts and the recovery process.
    // SW_HIDE removes the native surface from both rendering and hit testing.
    bool hiddenForGame;
    static bool manualHide;
    static IntPtr cachedApp;
    static uint cachedPid;
    static bool knownGame;
    static readonly HashSet<string> desktopClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        "Windows.UI.Core.CoreWindow.DesktopShell", "MultitaskingViewFrame"
    };

    [DllImport("dwmapi", EntryPoint = "DwmGetWindowAttribute")]
    static extern int FrameBounds(IntPtr hwnd, int attribute, out RectI rect, int size);

    static bool GameWindow(string path, string cls)
    {
        if (cls == "UnityWndClass" || cls == "UnrealWindow" || cls == "Valve001" || cls == "SDL_app" && path.EndsWith("dota2.exe", StringComparison.OrdinalIgnoreCase))
            return true;
        var name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        switch (name)
        {
            case "dota2": case "cs2": case "csgo": case "gta5": case "gta5_enhanced":
            case "fortniteclient-win64-shipping": case "valorant-win64-shipping":
            case "league of legends": case "minecraft.windows": case "eldenring":
            case "r5apex": case "tslgame": case "wow": case "overwatch":
                return true;
        }
        return name.EndsWith("-win64-shipping") ||
            path.IndexOf(@"\XboxGames\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool Covers(RectI r, System.Drawing.Rectangle monitor, bool framed)
    {
        // Allow DWM shadows, fractional scaling and borderless one-pixel offsets.
        int margin = Math.Max(3, monitor.Height / 180);
        if (framed) margin = 2;
        return r.l <= monitor.Left + margin && r.r >= monitor.Right - margin &&
               r.t <= monitor.Top + margin && r.b >= monitor.Bottom - margin;
    }

    void SetGameVisibility(bool hide)
    {
        if (hiddenForGame == hide || shutting || handle == IntPtr.Zero) return;
        if (hide) Dismiss();
        hiddenForGame = hide;
        ShowWindow(handle, hide ? 0 : 8); // SW_SHOWNOACTIVATE preserves focus.
    }

    static void CheckForeground()
    {
        if (shutting || mainBar.testing) return;
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return;
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        if (pid == ownPid && !manualHide) return;
        var cls = new System.Text.StringBuilder(128);
        GetClassName(h, cls, cls.Capacity);
        var type = cls.ToString();
        RectI rect = new RectI();
        bool candidate = pid != ownPid && !desktopClasses.Contains(type) &&
            IsWindowVisible(h) && !IsIconic(h) && GetWindowRect(h, out rect);
        if (candidate && (cachedApp != h || cachedPid != pid))
        {
            cachedApp = h;
            cachedPid = pid;
            knownGame = GameWindow(Executable(pid), type);
        }
        RectI frame;
        if (candidate && FrameBounds(h, 9, out frame, 16) == 0 && frame.r > frame.l && frame.b > frame.t)
            rect = frame;
        bool framed = (GetWindowLong(h, -16) & 0x00C00000) == 0x00C00000;
        var display = candidate && knownGame ? Screen.FromHandle(h).DeviceName : "";
        foreach (var bar in bars.ToArray())
        {
            bool game = candidate && (bar.screen.DeviceName == display || Covers(rect, bar.screen.Bounds, framed));
            bar.SetGameVisibility(manualHide || game);
        }
    }

    void BeginGameMode()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        timer.Tick += (s, e) => CheckForeground();
        Closed += (s, e) => timer.Stop();
        timer.Start();
    }

    void TestGameMode(List<string> report)
    {
        foreach (var bar in bars)
        {
            var s = bar.screen.Bounds;
            var near = new RectI { l = s.Left + 1, t = s.Top, r = s.Right - 1, b = s.Bottom - 1 };
            var work = new RectI { l = s.Left, t = s.Top, r = s.Right, b = s.Bottom - 48 };
            if (!Covers(near, s, false) || Covers(work, s, true))
                throw new Exception("Fullscreen geometry test failed");
            bar.SetGameVisibility(true);
            if (IsWindowVisible(bar.handle) || bars.Any(other => other != bar && !IsWindowVisible(other.handle)))
                throw new Exception("Per-monitor hide failed");
            bar.SetGameVisibility(false);
            if (!IsWindowVisible(bar.handle)) throw new Exception("Restore failed");
        }
        if (!GameWindow("dota2.exe", "SDL_app") || GameWindow("explorer.exe", "CabinetWClass"))
            throw new Exception("Game detection failed");
        report.Add("Fullscreen, normal maximized windows, game recognition and hide/restore passed.");
    }
}
