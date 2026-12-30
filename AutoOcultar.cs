// Barra de tareas flotante: siempre visible y con las apps maximizadas a todo el alto,
// por detras de la barra. No consulta en bucle: Windows avisa cuando algo cambia.
//   Icono junto al reloj   clic: oculta o muestra la barra; clic derecho: perfil automatico
//   AutoOcultar.exe            vigila
//   AutoOcultar.exe /alternar  oculta o muestra la barra (lo usa el atajo Ctrl+Alt+H)
//   AutoOcultar.exe /detener   cierra el vigilante y deja la barra visible
// Con el perfil automatico (apagado por defecto, se guarda en AutoOcultar.ini) la barra
// se oculta sola cuando la ventana activa esta maximizada o en pantalla completa.
// Se compila con el csc.exe que trae Windows (ver instalar-auto-ocultar.ps1).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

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

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string c, string w);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int param, ref RECT r, int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, int flags);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

    [ComImport, Guid("602D4995-B13A-429b-A66E-1935E44F4317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList2 {
        void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h);
        void MarkFullscreenWindow(IntPtr h, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
    }
    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class TaskbarList { }

    const int GWL_STYLE = -16, FRAME = 0xC40000;    // WS_CAPTION | WS_THICKFRAME
    const int GWL_EXSTYLE = -20, TOPMOST = 0x8, TOOLWINDOW = 0x80, NOACTIVATE = 0x08000000;
    const uint FOREGROUND = 0x0003, MOVESIZEEND = 0x000B, MINIMIZESTART = 0x0016, MINIMIZEEND = 0x0017,
               OBJECT_DESTROY = 0x8001, LOCATIONCHANGE = 0x800B;
    const string Stop = @"Local\LiquidGlass.AutoOcultar.Detener";
    const string Toggle = @"Local\LiquidGlass.AutoOcultar.Alternar";
    static readonly string Config = Path.ChangeExtension(Application.ExecutablePath, ".ini");

    // Superficies del shell: nunca cuentan como aplicacion
    static readonly string[] Shell = {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
        "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow",
        "ControlCenterWindow", "MultitaskingViewFrame", "ForegroundStaging", "#32768"
    };

    static System.Windows.Forms.Timer timer;        // perfil automatico
    static System.Windows.Forms.Timer areaTimer;    // area de las ventanas maximizadas
    static System.Windows.Forms.Timer frontTimer;   // barra tapada por una marca vieja
    static int frontTicks;
    static NotifyIcon tray;
    static MenuItem autoItem, toggleItem;
    static bool auto, hidden;
    static int areaTries, areaFights;
    static DateTime areaSet;
    static IntPtr lastApp;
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

    static bool IsAutoHide() {
        var data = Data();
        return ((long)SHAppBarMessage(4, ref data) & 1) != 0;
    }

    static void SetAutoHide(bool hide) {
        if (IsAutoHide() != hide) {
            var data = Data();
            data.lParam = (IntPtr)(hide ? 1 : 2);
            SHAppBarMessage(10, ref data);
        }
        hidden = hide;
        UpdateTray();
        CheckArea();
    }

    // Windows reserva la franja de la barra visible. Se le devuelve a las ventanas
    // maximizadas; con full = false se vuelve a reservar (al cerrar el vigilante).
    // Devuelve false si alguna barra aun se esta moviendo y hay que reintentar. Con
    // apply = false solo mira. changed avisa si habia algo que cambiar.
    static bool SetArea(bool full, bool apply, out bool changed) {
        bool done = true;
        changed = false;
        foreach (string name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) {
            IntPtr bar = IntPtr.Zero;
            while ((bar = FindWindowEx(IntPtr.Zero, bar, name, null)) != IntPtr.Zero) {
                RECT b;
                var info = new MONITORINFO();
                info.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                IntPtr monitor = MonitorFromWindow(bar, 2);
                if (!GetWindowRect(bar, out b) || !GetMonitorInfo(monitor, ref info)) continue;
                int bottom = info.rcMonitor.bottom, from = info.rcWork.bottom, to = full ? bottom : b.top;
                if (from == to) continue;
                // Solo la franja de la barra: otras barras acopladas conservan la suya
                if (Math.Abs(b.bottom - bottom) > 2 || Math.Abs((full ? from : to) - b.top) > 2) { done = false; continue; }
                changed = true;
                if (!apply) continue;
                RECT area = info.rcWork;
                area.bottom = to;
                // Sin avisar al sistema: con el aviso, el Explorador vuelve a reservarla
                if (SystemParametersInfo(0x2F, 0, ref area, 0)) MoveMaximized(monitor, from, to);
            }
        }
        return done;
    }

    // Las ventanas ya maximizadas no se enteran del cambio: se ajusta su borde inferior
    static void MoveMaximized(IntPtr monitor, int from, int to) {
        EnumWindows(delegate(IntPtr h, IntPtr l) {
            RECT r;
            if (IsZoomed(h) && IsApp(h) && MonitorFromWindow(h, 2) == monitor && GetWindowRect(h, out r)
                && r.bottom >= from && r.bottom - from < 40)
                SetWindowPos(h, IntPtr.Zero, 0, 0, r.right - r.left, r.bottom - r.top + to - from, 0x4216);
            return true;
        }, IntPtr.Zero);
    }

    // El Explorador vuelve a reservar la franja cuando recibe un aviso de cambio, y sus
    // avisos llegan con retraso. Corregirlo de inmediato provoca otro aviso y las ventanas
    // saltan sin parar. Por eso se espera un rato sin avisos, mas largo cada vez que el
    // Explorador deshace el cambio, y tras varios intentos se deja quieto.
    static void CheckArea() {
        bool recent = (DateTime.UtcNow - areaSet).TotalSeconds < 30;
        if (!recent) areaFights = 0;
        if (areaFights >= 4) return;
        areaTries = 0;
        areaTimer.Stop();
        areaTimer.Interval = 500 << areaFights;
        areaTimer.Start();
    }

    static void OnAreaTick(object sender, EventArgs e) {
        bool changed;
        if (IsAutoHide()) { areaTimer.Stop(); return; }
        // Todas las pantallas a la vez, cuando ninguna barra se mueve: un solo cambio visible
        if (!SetArea(true, false, out changed) && ++areaTries < 10) return;
        areaTimer.Stop();
        if (!changed) return;
        areaFights++;
        areaSet = DateTime.UtcNow;
        SetArea(true, true, out changed);
    }

    // Al salir de pantalla completa (F11), una app puede quedar marcada como si siguiera
    // asi, y Windows deja la barra detras de ella. Si solo esta maximizada, se le quita
    // la marca. En pantalla completa de verdad no tiene marco: la barra sigue detras.
    static void FreeBars() {
        foreach (string name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) {
            IntPtr bar = IntPtr.Zero;
            while ((bar = FindWindowEx(IntPtr.Zero, bar, name, null)) != IntPtr.Zero) {
                if ((GetWindowLong(bar, GWL_EXSTYLE) & TOPMOST) != 0) continue;
                IntPtr monitor = MonitorFromWindow(bar, 2);
                EnumWindows(delegate(IntPtr h, IntPtr l) {
                    if (!IsApp(h) || MonitorFromWindow(h, 2) != monitor || !Fills(h)) return true;
                    if (!IsZoomed(h) || (GetWindowLong(h, GWL_STYLE) & FRAME) == 0) return false;
                    Unmark(h);
                    return true;
                }, IntPtr.Zero);
            }
        }
    }

    static void Unmark(IntPtr h) {
        object list = null;
        try {
            list = new TaskbarList();
            ((ITaskbarList2)list).HrInit();
            ((ITaskbarList2)list).MarkFullscreenWindow(h, false);
        } catch (COMException) {                     // el Explorador se esta reiniciando
        } finally { if (list != null) Marshal.ReleaseComObject(list); }
    }

    // Tres revisiones tras un aviso: Windows tarda un poco en mover la barra
    static void CheckFront() {
        frontTicks = 0;
        frontTimer.Start();
    }

    static void OnFrontTick(object sender, EventArgs e) {
        if (++frontTicks >= 3) frontTimer.Stop();
        FreeBars();
    }

    static void ToggleBar() {
        areaFights = 0;
        SetAutoHide(!IsAutoHide());
        // Con el foco en la barra, Windows no la esconde: se le devuelve a la app
        if (hidden && IsApp(lastApp)) SetForegroundWindow(lastApp);
    }

    static void SetProfile(bool automatic) {
        auto = automatic;
        applied = previous = -1;
        timer.Interval = 200;
        timer.Enabled = auto;
        if (!auto) {
            SetAutoHide(false);
        }
        UpdateTray();
    }

    static void UpdateTray() {
        string text = hidden ? "Mostrar la barra" : "Ocultar la barra";
        autoItem.Checked = auto;
        toggleItem.Text = text;
        if (tray.Icon != null && tray.Text == text) return;
        Icon old = tray.Icon;
        tray.Text = text;
        tray.Icon = DrawIcon(hidden);
        if (old != null) { DestroyIcon(old.Handle); old.Dispose(); }
    }

    // Una barra con una flecha: abajo para ocultar, arriba para mostrar
    static Icon DrawIcon(bool up) {
        int n = SystemInformation.SmallIconSize.Width * 2;
        using (var image = new Bitmap(n, n))
        using (var g = Graphics.FromImage(image))
        using (var pen = new Pen(Color.White, n * 0.09f)) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            float a = n * (up ? 0.52f : 0.26f), b = n * (up ? 0.26f : 0.52f);
            g.DrawLines(pen, new[] { new PointF(n * 0.24f, a), new PointF(n * 0.5f, b), new PointF(n * 0.76f, a) });
            g.DrawLine(pen, n * 0.16f, n * 0.82f, n * 0.84f, n * 0.82f);
            return Icon.FromHandle(image.GetHicon());
        }
    }

    // Windows 11 deja los iconos nuevos en el menu de iconos ocultos. Se saca una sola
    // vez: si despues el usuario lo mueve, se respeta.
    static bool ShowInBar() {
        using (var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings")) {
            if (root == null) return false;
            foreach (string id in root.GetSubKeyNames())
                using (var key = root.OpenSubKey(id, true)) {
                    if (key == null || !Application.ExecutablePath.Equals(key.GetValue("ExecutablePath") as string, StringComparison.OrdinalIgnoreCase)) continue;
                    if (key.GetValue("IsPromoted") == null) key.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                    return true;
                }
        }
        return false;
    }

    // Avisos que Windows manda a todas las ventanas
    class Listener : NativeWindow {
        readonly int taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        public Listener() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m) {
            if (m.Msg == taskbarCreated) {               // el Explorador se reinicio
                applied = previous = -1;
                if (!auto) SetAutoHide(hidden);
            }
            // WM_SETTINGCHANGE del area de trabajo o WM_DISPLAYCHANGE
            if ((m.Msg == 0x1A && (int)(long)m.WParam == 0x2F) || m.Msg == 0x7E) CheckArea();
            base.WndProc(ref m);
        }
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
        if (ev == FOREGROUND) {
            if (IsApp(h)) lastApp = h;
            if (!hidden) CheckArea();
            FollowForeground();
        }
        CheckFront();
        if (!auto) return;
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
        string command = args.Length > 0 ? args[0].TrimStart('/', '-').ToLowerInvariant() : "";
        if (command != "") {
            EventWaitHandle running;
            string name = command == "detener" ? Stop : command == "alternar" ? Toggle : null;
            if (name != null && EventWaitHandle.TryOpenExisting(name, out running)) running.Set();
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

            var toggle = new EventWaitHandle(false, EventResetMode.AutoReset, Toggle);
            ThreadPool.RegisterWaitForSingleObject(toggle, delegate { ui.BeginInvoke((MethodInvoker)ToggleBar); }, null, -1, false);

            timer = new System.Windows.Forms.Timer { Interval = 200 };
            timer.Tick += OnTick;
            areaTimer = new System.Windows.Forms.Timer { Interval = 500 };
            areaTimer.Tick += OnAreaTick;
            frontTimer = new System.Windows.Forms.Timer { Interval = 400 };
            frontTimer.Tick += OnFrontTick;

            toggleItem = new MenuItem("", delegate { ToggleBar(); });
            autoItem = new MenuItem("Ocultar sola al maximizar", delegate {
                SetProfile(!auto);
                File.WriteAllText(Config, auto ? "perfil=automatico" : "perfil=fijo");
            });
            tray = new NotifyIcon();
            tray.ContextMenu = new ContextMenu(new[] { toggleItem, autoItem });
            tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ToggleBar(); };

            lastApp = GetForegroundWindow();
            hidden = IsAutoHide();
            SetProfile(File.Exists(Config) && File.ReadAllText(Config).Trim() == "perfil=automatico");
            tray.Visible = true;
            int tries = 0;
            var promote = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
            promote.Tick += delegate { if (ShowInBar() || ++tries >= 60) promote.Dispose(); };

            var listener = new Listener();
            callback = OnEvent;
            SetWinEventHook(FOREGROUND, FOREGROUND, IntPtr.Zero, callback, 0, 0, 0);
            SetWinEventHook(MOVESIZEEND, MOVESIZEEND, IntPtr.Zero, callback, 0, 0, 0);
            SetWinEventHook(MINIMIZESTART, MINIMIZEEND, IntPtr.Zero, callback, 0, 0, 0);

            FollowForeground();
            CheckFront();

            Application.Run();
            GC.KeepAlive(listener);
            tray.Visible = false;
            SetAutoHide(false);
            bool changed;
            SetArea(false, true, out changed);
            mutex.ReleaseMutex();
        }
    }
}
