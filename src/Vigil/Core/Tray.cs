using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Vigil.Core;

internal static class Tray
{
    private const string RunName = "Vigil Tray";
    private static readonly string QuitEvent = @"Local\Vigil-tray-quit" + TestMode.Suffix, Single = @"Local\Vigil-tray-3b0c5d17" + TestMode.Suffix;
    private const int WM_APP_ICON = 0x8001, WM_LBUTTONUP = 0x0202, WM_RBUTTONUP = 0x0205, WM_NULL = 0;

    internal static string? Apply(VigilConfig config)
    {
        bool wanted = Wanted(config);
        if (TestMode.On) { Log.Write("TEST: tray " + (wanted ? "wanted." : "not wanted.")); return null; }
        try
        {
            string exe = SelfInstall.IsInstalled ? SelfInstall.ExePath : Environment.ProcessPath!;
            using (var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                if (wanted) run.SetValue(RunName, $"\"{exe}\" --tray");
                else run.DeleteValue(RunName, throwOnMissingValue: false);
            }
            if (wanted) Process.Start(new ProcessStartInfo(exe, "--tray") { UseShellExecute = false })?.Dispose();
            else Quit();
            return null;
        }
        catch (Exception ex)
        {
            Log.Write("Tray: " + ex);
            return "Windows didn't take that change. " + ex.Message;
        }
    }

    private static bool Wanted(VigilConfig c) => c.AutoLockMinutes > 0 || c.BotProtected is not null;

    internal static void Remove()
    {
        if (TestMode.On) return;
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            run.DeleteValue(RunName, throwOnMissingValue: false);
        }
        catch (Exception ex) { Log.Write("Tray: " + ex.GetType().Name); }
        Quit();
    }

    private static void Quit()
    {
        if (!EventWaitHandle.TryOpenExisting(QuitEvent, out var quit)) return;
        quit.Set();
        quit.Dispose();
    }

    internal static int Run()
    {
        using var single = new Mutex(true, Single, out bool first);
        if (!first) return 0;
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent);
        var ui = Dispatcher.CurrentDispatcher;
        using var window = new HwndSource(new HwndSourceParameters("Vigil tray") { Width = 0, Height = 0, WindowStyle = 0 });
        uint taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        var icon = new NotifyIcon
        {
            Size = Marshal.SizeOf<NotifyIcon>(), Window = window.Handle, Id = 1, Flags = 0x1 | 0x2 | 0x4,
            Message = WM_APP_ICON, Icon = AppIcon(), Tip = "Vigil",
        };
        window.AddHook((nint _, int message, nint _, nint lParam, ref bool handled) =>
        {
            if (message == taskbarCreated) Shell_NotifyIconW(0, ref icon);
            else if (message == WM_APP_ICON)
            {
                handled = true;
                if ((int)lParam == WM_LBUTTONUP) Start("--settings");
                else if ((int)lParam == WM_RBUTTONUP) Menu(window.Handle, ui);
            }
            return 0;
        });

        var config = ConfigStore.Load();
        var read = Saved();
        bool away = false;
        string? bot = null;
        CancellationTokenSource? listening = null;
        void Listen()
        {
            if (config.BotProtected == bot) return;
            listening?.Cancel();
            listening = null;
            bot = config.BotProtected;
            if (ConfigStore.ReadBotToken(config) is not { } token) return;
            var stop = listening = new CancellationTokenSource();
            _ = Task.Run(() => DiscordBot.ListenAsync(token, LockFromDiscord, StatusForDiscord, stop.Token));
        }
        var timer = new DispatcherTimer(TimeSpan.FromSeconds(5), DispatcherPriority.Background, (_, _) =>
        {
            if (Saved() is var saved && saved != read)
            {
                read = saved;
                config = ConfigStore.Load();
                if (config.HasPin) { Tell(); Listen(); }
            }
            if (!config.HasPin && System.IO.File.Exists(Paths.ConfigFile)) { read = default; return; }
            if (!config.HasPin || !Wanted(config)) { ui.BeginInvokeShutdown(DispatcherPriority.Normal); return; }
            if (config.AutoLockMinutes <= 0) return;
            var idle = Idle();
            if (idle < TimeSpan.FromMinutes(config.AutoLockMinutes)) { away = false; return; }
            if (away || Locked() || Power.SessionLocked() == true || Busy()) return;
            away = true;
            Log.Write($"Nobody here for {idle.TotalMinutes:0} minutes: locking.");
            Start("--lock");
        }, ui);
        var wait = ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => ui.BeginInvokeShutdown(DispatcherPriority.Normal), null, Timeout.Infinite, executeOnlyOnce: true);

        Tell();
        if (config.HasPin) Listen();
        Shell_NotifyIconW(0, ref icon);
        Log.Write("In the notification area.");
        timer.Start();
        Dispatcher.Run();
        wait.Unregister(null);
        listening?.Cancel();
        Shell_NotifyIconW(2, ref icon);
        return 0;

        void Tell()
        {
            string after = $"after {config.AutoLockMinutes} minute{(config.AutoLockMinutes == 1 ? "" : "s")} with nobody here";
            icon.Tip = (config.AutoLockMinutes > 0, config.BotProtected is not null) switch
            {
                (true, true) => $"Vigil locks {after}, or with /lock in Discord",
                (true, false) => $"Vigil locks {after}",
                _ => "Vigil locks with /lock in Discord",
            };
            Shell_NotifyIconW(1, ref icon);
        }

        static DateTime Saved()
        {
            try { return System.IO.File.GetLastWriteTimeUtc(Paths.ConfigFile); } catch { return default; }
        }
    }

    private static string LockFromDiscord(string who)
    {
        if (Locked()) return "It's locked already.";
        if (Power.SessionLocked() == true) return "Windows is locked already.";
        Log.Write($"Discord: /lock from {who}.");
        Start("--lock");
        return "Locking it now.";
    }

    private static string StatusForDiscord()
    {
        if (Locked()) return "Locked.";
        if (Power.SessionLocked() == true) return "Windows is locked, but Vigil isn't up.";
        var idle = Idle();
        return idle < TimeSpan.FromMinutes(1) ? "Not locked, and someone's using it now." : $"Not locked. Nobody's touched it for {Ago(idle)}.";
    }

    private static string Ago(TimeSpan t) => t.TotalHours >= 1
        ? $"{(int)t.TotalHours} hour{((int)t.TotalHours == 1 ? "" : "s")}"
        : $"{(int)t.TotalMinutes} minute{((int)t.TotalMinutes == 1 ? "" : "s")}";

    private static void Start(string arguments)
    {
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments) { UseShellExecute = false })?.Dispose(); }
        catch (Exception ex) { Log.Write($"Tray: {arguments}: {ex.Message}"); }
    }

    private static void Menu(nint window, Dispatcher ui)
    {
        nint menu = CreatePopupMenu();
        AppendMenuW(menu, 0, 1, "Lock now");
        AppendMenuW(menu, 0, 2, "Settings");
        if (ConfigStore.Load().AutoLockMinutes > 0)
        {
            AppendMenuW(menu, 0x800, 0, null);
            AppendMenuW(menu, 0, 3, "Stop locking by itself");
        }
        Native.GetCursorPos(out var at);
        Native.SetForegroundWindow(window);
        int picked = TrackPopupMenuEx(menu, 0x0100 | 0x0080, at.X, at.Y, window, 0);
        PostMessageW(window, WM_NULL, 0, 0);
        DestroyMenu(menu);
        switch (picked)
        {
            case 1: Start("--lock"); break;
            case 2: Start("--settings"); break;
            case 3:
                var config = ConfigStore.Load();
                if (!config.HasPin) break;
                config.AutoLockMinutes = 0;
                ConfigStore.Save(config);
                Apply(config);
                if (!Wanted(config)) ui.BeginInvokeShutdown(DispatcherPriority.Normal);
                break;
        }
    }

    private static TimeSpan Idle()
    {
        var last = new LastInput { Size = 8 };
        return GetLastInputInfo(ref last) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - last.Time)) : TimeSpan.Zero;
    }

    private static bool Locked()
    {
        if (!Mutex.TryOpenExisting(@"Local\Vigil-lock-3b0c5d17" + TestMode.Suffix, out var m)) return false;
        m.Dispose();
        return true;
    }

    private static bool Busy() =>
        SHQueryUserNotificationState(out int state) == 0 && state is 2 or 3 or 4
        || CallNtPowerInformation(16, 0, 0, out uint awake, 4) == 0 && (awake & Native.ES_DISPLAY_REQUIRED) != 0;

    private static nint AppIcon()
    {
        nint big = ExtractIconW(0, Environment.ProcessPath!, 0);
        return big > 1 ? big : LoadIconW(0, 32512);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIcon
    {
        public int Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { public uint Size, Time; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(int what, ref NotifyIcon icon);
    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern nint ExtractIconW(nint instance, string file, int index);
    [DllImport("user32.dll")]
    private static extern nint LoadIconW(nint instance, nint name);
    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(nint menu, uint flags, nint id, string? text);
    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint rest);
    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint window, int message, nint w, nint l);
    [DllImport("powrprof.dll")]
    private static extern uint CallNtPowerInformation(int level, nint input, uint inputSize, out uint output, uint outputSize);
}
