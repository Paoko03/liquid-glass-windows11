// Oculta la barra de tareas solo cuando la ventana activa esta maximizada o en
// pantalla completa. No consulta en bucle: Windows avisa cuando algo cambia.
//   AutoOcultar.exe           vigila
//   AutoOcultar.exe /detener  cierra el vigilante y deja la barra visible
// Se compila con el csc.exe que trae Windows (ver instalar-auto-ocultar.ps1).
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class AutoOcultar {
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct APPBARDATA { public int cbSize; public IntPtr hWnd; public int uCallbackMessage, uEdge; public RECT rc; public IntPtr lParam; }
    [StructLayout(LayoutKind.Sequential)]
    struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }

    delegate bool EnumProc(IntPtr h, IntPtr l);
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time);

    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int message, ref APPBARDATA data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string w);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);

    const int GWL_EXSTYLE = -20, TOPMOST = 0x8, TOOLWINDOW = 0x80, NOACTIVATE = 0x08000000;
    const uint FOREGROUND = 0x0003, MOVESIZEEND = 0x000B, MINIMIZESTART = 0x0016, MINIMIZEEND = 0x0017,
               OBJECT_DESTROY = 0x8001, LOCATIONCHANGE = 0x800B;
    const string Stop = @"Local\LiquidGlass.AutoOcultar.Detener";

    // Superficies del shell: nunca cuentan como aplicacion
    static readonly string[] Shell = {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
        "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow",
        "ControlCenterWindow", "MultitaskingViewFrame", "ForegroundStaging", "#32768"
    };

    static System.Windows.Forms.Timer timer;
    static WinEventProc callback;   // referencia viva para que el GC no lo libere
    static IntPtr processHook;
    static uint hookedPid;
    static int applied = -1, previous = -1;

    static bool IsApp(IntPtr h) {
        if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return false;
        if ((GetWindowLong(h, GWL_EXSTYLE) & (TOOLWINDOW | NOACTIVATE)) != 0) return false;
        int cloaked;
        if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
        var name = new StringBuilder(256);
        GetClassName(h, name, name.Capacity);
        return Array.IndexOf(Shell, name.ToString()) < 0;
    }

    // Maximizada, o cubre su monitor completo
    static bool Fills(IntPtr h) {
        if (IsZoomed(h)) return true;
        RECT r;
        var info = new MONITORINFO();
        info.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
        if (!GetWindowRect(h, out r) || !GetMonitorInfo(MonitorFromWindow(h, 2), ref info)) return false;
        RECT m = info.rcMonitor;
        return r.left <= m.left && r.top <= m.top && r.right >= m.right && r.bottom >= m.bottom;
    }

    // 1 = ocultar, 0 = mostrar, -1 = sin ventana activa (transicion: no decidir)
    static int Desired() {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return -1;
        // Los dialogos heredan el estado de su ventana principal
        IntPtr root = GetAncestor(fg, 3);
        if (IsApp(root)) return Fills(root) || (IsApp(fg) && Fills(fg)) ? 1 : 0;
        if (IsApp(fg)) return Fills(fg) ? 1 : 0;

        // Foco en escritorio, barra, Inicio o un menu: manda la app visible mas alta
        int result = 0;
        EnumWindows(delegate(IntPtr h, IntPtr l) {
            if (!IsApp(h) || GetWindowTextLength(h) == 0) return true;
            bool fills = Fills(h);
            if (!fills && (GetWindowLong(h, GWL_EXSTYLE) & TOPMOST) != 0) return true;
            result = fills ? 1 : 0;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    static APPBARDATA Data() {
        var data = new APPBARDATA();
        data.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        data.hWnd = FindWindow("Shell_TrayWnd", null);
        return data;
    }

    static void SetAutoHide(bool hide) {
        var data = Data();
        if ((((long)SHAppBarMessage(4, ref data) & 1) != 0) == hide) return;
        data = Data();
        data.lParam = (IntPtr)(hide ? 1 : 2);
        SHAppBarMessage(10, ref data);
    }

    // Mover y redimensionar solo se escucha en el proceso activo; asi el
    // movimiento del mouse y el resto del sistema no despiertan al vigilante.
    static void FollowForeground() {
        uint pid;
        GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        if (pid == 0 || pid == hookedPid) return;
        if (processHook != IntPtr.Zero) UnhookWinEvent(processHook);
        processHook = SetWinEventHook(OBJECT_DESTROY, LOCATIONCHANGE, IntPtr.Zero, callback, pid, 0, 0);
        hookedPid = pid;
    }

    static void OnEvent(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time) {
        if (idObject != 0 || idChild != 0) return;   // solo ventanas
        if (ev == FOREGROUND) FollowForeground();
        timer.Interval = 200;                        // agrupa rafagas de avisos
    }

    // Solo se actua cuando cambia la decision (dos lecturas iguales), asi un cambio
    // manual (Ctrl+Alt+H) se respeta hasta que cambie el estado de las ventanas.
    static void OnTick(object sender, EventArgs e) {
        FollowForeground();
        int desired = Desired();
        bool settled = desired == previous;
        previous = desired;
        if (!settled) return;                        // segunda lectura en el proximo tick
        timer.Interval = 2000;                       // en reposo: respaldo por si falta un aviso
        if (desired >= 0 && desired != applied) {
            SetAutoHide(desired == 1);
            applied = desired;
        }
    }

    [STAThread]
    static void Main(string[] args) {
        if (args.Length > 0 && args[0].TrimStart('/', '-').ToLowerInvariant() == "detener") {
            EventWaitHandle running;
            if (EventWaitHandle.TryOpenExisting(Stop, out running)) running.Set();
            return;
        }
        bool created;
        using (var mutex = new Mutex(true, @"Local\LiquidGlass.AutoOcultar", out created)) {
            if (!created) return;
            try { SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch (EntryPointNotFoundException) { }

            var stop = new EventWaitHandle(false, EventResetMode.ManualReset, Stop);
            stop.Reset();
            var ui = new Control();
            ui.CreateControl();
            IntPtr unused = ui.Handle;
            ThreadPool.RegisterWaitForSingleObject(stop, delegate { ui.BeginInvoke((MethodInvoker)Application.ExitThread); }, null, -1, true);

            timer = new System.Windows.Forms.Timer { Interval = 200 };
            timer.Tick += OnTick;
            callback = OnEvent;
            SetWinEventHook(FOREGROUND, FOREGROUND, IntPtr.Zero, callback, 0, 0, 0);
            SetWinEventHook(MOVESIZEEND, MOVESIZEEND, IntPtr.Zero, callback, 0, 0, 0);
            SetWinEventHook(MINIMIZESTART, MINIMIZEEND, IntPtr.Zero, callback, 0, 0, 0);
            FollowForeground();
            timer.Start();

            Application.Run();
            SetAutoHide(false);
            mutex.ReleaseMutex();
        }
    }
}
