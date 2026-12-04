using System.Diagnostics;
using System.Runtime.InteropServices;
using Gwcd.Core.Ipc;
using Gwcd.Core.Localization;
using Gwcd.Core.Player;

namespace Gwcd.Player;

/// <summary>
/// Ícone do player na Área de Notificação, feito direto na API do Windows (WinForms não roda em
/// Native AOT). Tem uma thread própria com uma janela oculta que recebe os cliques; o laço do
/// player continua na thread principal e só avisa mudanças de estado.
/// </summary>
/// <remarks>
/// Clique: abre a janela de gerenciamento. Botão direito: menu com o estado, "Abrir" e "Parar".
/// Se o Explorer ainda não subiu (player iniciado com o Windows) ou reiniciar, o ícone é recolocado.
/// </remarks>
internal sealed unsafe partial class TrayIcon : IDisposable
{
    private const string WindowClass = "GWCD.PlayerTray";
    private const string ManagerExe = "GWCD.exe";

    private const uint CallbackMessage = WM_APP + 1;
    private const uint StatusChangedMessage = WM_APP + 2;
    private const nuint RetryTimer = 1;
    private const uint RetryIntervalMs = 2000;
    private const int MenuOpen = 1;
    private const int MenuStop = 2;

    // A janela oculta é uma só por processo; o WndProc é estático e chega na instância por aqui.
    private static TrayIcon? s_current;

    private readonly Action _requestStop;
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private readonly uint _taskbarCreated;
    private IntPtr _hwnd;
    private IntPtr _icon;
    private bool _ownsIcon;
    private bool _added;
    private volatile string _tooltip = TrayText.Tooltip(null);
    private volatile string? _statusLine;
    private readonly LaunchThrottle _launchThrottle = new(intervalMs: 5000);

    /// <summary>Idioma do menu; trocado pelo player quando as configurações mudam.</summary>
    public Texts Texts { get => Volatile.Read(ref _texts); set => Volatile.Write(ref _texts, value); }
    private Texts _texts;

    public TrayIcon(Action requestStop, Texts texts)
    {
        _requestStop = requestStop;
        _texts = texts;
        _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
        s_current = this;
        _thread = new Thread(MessageLoop) { IsBackground = true, Name = "Tray" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(5));
    }

    /// <summary>Chamado da thread do player a cada mudança de estado.</summary>
    public void SetStatus(PlayerStatus status)
    {
        _tooltip = TrayText.Tooltip(status);
        _statusLine = string.IsNullOrWhiteSpace(status.Message) ? TrayText.AppName : status.Message.ReplaceLineEndings(" ");
        if (_hwnd != IntPtr.Zero)
            PostMessageW(_hwnd, StatusChangedMessage, 0, 0);
    }

    public void Dispose()
    {
        if (_hwnd != IntPtr.Zero)
            PostMessageW(_hwnd, WM_CLOSE, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
        _ready.Dispose();
        s_current = null;
    }

    // ---------------- thread do ícone ----------------

    private void MessageLoop()
    {
        try
        {
            if (!CreateHiddenWindow())
                return;
            _icon = LoadAppIcon(out _ownsIcon);
            TryAdd();
        }
        finally
        {
            _ready.Set();
        }

        MSG msg;
        while (GetMessageW(&msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }

        if (_ownsIcon)
            DestroyIcon(_icon);
    }

    private bool CreateHiddenWindow()
    {
        var instance = GetModuleHandleW(null);
        fixed (char* className = WindowClass)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = instance,
                lpszClassName = className,
            };
            if (RegisterClassExW(&wc) == 0)
                return false;

            // Janela comum (não "message-only") porque só essas recebem o aviso TaskbarCreated.
            // Nunca é mostrada.
            _hwnd = CreateWindowExW(0, className, className, 0, 0, 0, 0, 0,
                IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        }
        return _hwnd != IntPtr.Zero;
    }

    [UnmanagedCallersOnly]
    private static IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        var self = s_current;
        if (self is null || self._hwnd != hwnd)
            return DefWindowProcW(hwnd, msg, wParam, lParam);

        try
        {
            if (self.Handle(msg, wParam, lParam))
                return IntPtr.Zero;
        }
        catch (Exception)
        {
            // Exceção não pode atravessar para o Windows; o ícone é acessório, a tela segue tocando.
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private bool Handle(uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case CallbackMessage:
                switch ((uint)lParam)
                {
                    case WM_LBUTTONUP:
                        OpenManager();
                        break;
                    case WM_RBUTTONUP:
                        ShowMenu();
                        break;
                }
                return true;

            case StatusChangedMessage:
                if (_added)
                    Notify(NIM_MODIFY);
                return true;

            case WM_TIMER when (nuint)wParam == RetryTimer:
                TryAdd();
                return true;

            case WM_CLOSE:
                KillTimer(_hwnd, RetryTimer);
                if (_added)
                    Notify(NIM_DELETE);
                _added = false;
                DestroyWindow(_hwnd);
                return true;

            case WM_DESTROY:
                PostQuitMessage(0);
                return true;

            default:
                if (msg == _taskbarCreated && _taskbarCreated != 0)
                {
                    // O Explorer reiniciou e esqueceu todos os ícones.
                    _added = false;
                    TryAdd();
                    return true;
                }
                return false;
        }
    }

    private void TryAdd()
    {
        if (_added)
            return;
        _added = Notify(NIM_ADD);
        if (_added)
            KillTimer(_hwnd, RetryTimer);
        else
            SetTimer(_hwnd, RetryTimer, RetryIntervalMs, IntPtr.Zero);
    }

    private bool Notify(uint message)
    {
        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
        };
        var tip = _tooltip.AsSpan();
        tip = tip[..Math.Min(tip.Length, TrayText.MaxTooltipLength)];
        tip.CopyTo(new Span<char>(data.szTip, 128));
        data.szTip[tip.Length] = '\0';
        return Shell_NotifyIconW(message, &data);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero)
            return;
        try
        {
            var t = Texts;
            AppendMenuW(menu, MF_STRING | MF_GRAYED, 0, _statusLine ?? t.Starting);
            AppendMenuW(menu, MF_SEPARATOR, 0, null);
            AppendMenuW(menu, MF_STRING, MenuOpen, t.TrayOpen(TrayText.AppName));
            AppendMenuW(menu, MF_STRING, MenuStop, t.TrayStopAndExit);
            SetMenuDefaultItem(menu, MenuOpen, 0);

            POINT pt;
            GetCursorPos(&pt);
            // Sem isto o menu não fecha ao clicar fora dele (comportamento documentado do Shell).
            SetForegroundWindow(_hwnd);
            var command = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_NONOTIFY,
                pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
            PostMessageW(_hwnd, WM_NULL, 0, 0);

            switch (command)
            {
                case MenuOpen:
                    OpenManager();
                    break;
                case MenuStop:
                    _requestStop();
                    break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    /// <summary>Traz a janela de gerenciamento para a frente, abrindo se ainda não estiver aberta.</summary>
    private void OpenManager()
    {
        var existing = PlayerIpc.ManagerWindowTitles.Select(title => FindWindowW(null, title))
            .FirstOrDefault(h => h != IntPtr.Zero);
        if (existing != IntPtr.Zero)
        {
            if (IsIconic(existing))
                ShowWindow(existing, SW_RESTORE);
            SetForegroundWindow(existing);
            return;
        }

        var exe = Path.Combine(AppContext.BaseDirectory, ManagerExe);
        if (!File.Exists(exe))
            return;
        // Cliques seguidos antes de a janela aparecer não abrem duas.
        if (!_launchThrottle.TryAcquire(Environment.TickCount64))
            return;
        AllowSetForegroundWindow(ASFW_ANY);
        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            _launchThrottle.Reset();
        }
    }

    /// <summary>Ícone embutido no próprio executável; o genérico do Windows se não houver.</summary>
    private static IntPtr LoadAppIcon(out bool owned)
    {
        IntPtr small;
        if (Environment.ProcessPath is { } path && ExtractIconExW(path, 0, null, &small, 1) > 0 && small != IntPtr.Zero)
        {
            owned = true;
            return small;
        }
        owned = false;
        return LoadIconW(IntPtr.Zero, IDI_APPLICATION);
    }

    // ---------------- Win32 ----------------

    private const uint WM_NULL = 0x0000;
    private const uint WM_DESTROY = 0x0002;
    private const uint WM_CLOSE = 0x0010;
    private const uint WM_TIMER = 0x0113;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_RBUTTONUP = 0x0205;
    private const uint WM_APP = 0x8000;

    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4;

    private const uint MF_STRING = 0x0, MF_GRAYED = 0x1, MF_SEPARATOR = 0x800;
    private const uint TPM_RIGHTBUTTON = 0x2, TPM_NONOTIFY = 0x80, TPM_RETURNCMD = 0x100;

    private const int SW_RESTORE = 9;
    private const uint ASFW_ANY = unchecked((uint)-1);
    private static readonly IntPtr IDI_APPLICATION = 32512;

    [StructLayout(LayoutKind.Sequential)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public delegate* unmanaged<IntPtr, uint, IntPtr, IntPtr, IntPtr> lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public char* lpszMenuName;
        public char* lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        public fixed char szTip[128];
        public uint dwState;
        public uint dwStateMask;
        public fixed char szInfo[256];
        public uint uVersion;
        public fixed char szInfoTitle[64];
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
        public uint lPrivate;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr GetModuleHandleW(string? name);

    [LibraryImport("user32.dll")]
    private static partial ushort RegisterClassExW(WNDCLASSEXW* wc);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreateWindowExW(uint exStyle, char* className, char* windowName, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [LibraryImport("user32.dll")]
    private static partial IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial int GetMessageW(MSG* msg, IntPtr hwnd, uint min, uint max);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(MSG* msg);

    [LibraryImport("user32.dll")]
    private static partial IntPtr DispatchMessageW(MSG* msg);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(IntPtr hwnd, uint msg, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessageW(string name);

    [LibraryImport("user32.dll")]
    private static partial nuint SetTimer(IntPtr hwnd, nuint id, uint elapseMs, IntPtr func);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool KillTimer(IntPtr hwnd, nuint id);

    [LibraryImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Shell_NotifyIconW(uint message, NOTIFYICONDATAW* data);

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint ExtractIconExW(string file, int index, IntPtr* large, IntPtr* small, uint count);

    [LibraryImport("user32.dll")]
    private static partial IntPtr LoadIconW(IntPtr instance, IntPtr name);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr icon);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenuW(IntPtr menu, uint flags, nuint id, string? text);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetMenuDefaultItem(IntPtr menu, uint item, uint byPosition);

    [LibraryImport("user32.dll")]
    private static partial int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hwnd, IntPtr rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(IntPtr menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(POINT* point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint processId);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowW(string? className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);
}
