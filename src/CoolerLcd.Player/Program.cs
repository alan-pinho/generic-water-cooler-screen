using System.Diagnostics;
using System.Runtime.InteropServices;
using CoolerLcd.Core.Animation;
using CoolerLcd.Core.Ipc;
using CoolerLcd.Core.Player;
using CoolerLcd.Core.Settings;
using CoolerLcd.Core.Usb;

namespace CoolerLcd.Player;

/// <summary>
/// Player em segundo plano: só um ícone na Área de Notificação, sem decodificação de imagem, só lê JPEGs prontos do disco
/// e manda para a tela. É o único processo que fala com o USB.
/// </summary>
internal static partial class Program
{
    private static int Main()
    {
        using var single = new Mutex(initiallyOwned: true, PlayerIpc.SingleInstanceMutex, out var createdNew);
        if (!createdNew)
            return 0; // já existe um player; a janela só precisa sinalizar o reload

        EnableEfficiencyMode();

        using var reload = new EventWaitHandle(false, EventResetMode.AutoReset, PlayerIpc.ReloadEvent);
        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset, PlayerIpc.StopEvent);
        var paths = AppPaths.Default;
        Directory.CreateDirectory(paths.Root);

        using var tray = new TrayIcon(requestStop: () => stop.Set());
        using var engine = new PlayerEngine(new Host(paths, reload, stop, tray));
        engine.Run();
        File.WriteAllText(paths.StatusFile, new PlayerStatus(PlayerState.Idle, "Player encerrado").Serialize());
        return 0;
    }

    private sealed class Host(AppPaths paths, WaitHandle reload, WaitHandle stop, TrayIcon tray) : IPlayerHost
    {
        private readonly WaitHandle[] _handles = [stop, reload];
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public long NowMs => _clock.ElapsedMilliseconds;

        public Wake Wait(int ms) => WaitHandle.WaitAny(_handles, ms) switch
        {
            0 => Wake.Stop,
            1 => Wake.Reload,
            _ => Wake.Timeout,
        };

        public void Sleep(int ms) => Thread.Sleep(ms);

        public CoolerLcd.Core.Usb.IUsbPipe? OpenDevice() => WinUsbPipe.TryOpen();

        public LcdAnimationReader? OpenCurrentAnimation()
        {
            var settings = AppSettings.Load(paths.SettingsFile);
            return settings.Current is null ? null : LcdAnimationReader.Open(paths.AnimationFile(settings.Current));
        }

        public void ReportStatus(PlayerStatus status)
        {
            tray.SetStatus(status);
            try
            {
                var tmp = paths.StatusFile + ".tmp";
                File.WriteAllText(tmp, status.Serialize());
                File.Move(tmp, paths.StatusFile, overwrite: true);
            }
            catch (IOException)
            {
                // Status é informativo; nunca derrubar o player por causa dele.
            }
        }
    }

    /// <summary>
    /// Pede ao Windows para tratar o processo como "eficiente" (EcoQoS): ele roda nos núcleos e
    /// frequências mais econômicos. O trabalho é mínimo, então a animação não sente.
    /// </summary>
    private static void EnableEfficiencyMode()
    {
        var state = new PowerThrottlingState
        {
            Version = 1,
            ControlMask = PowerThrottlingExecutionSpeed,
            StateMask = PowerThrottlingExecutionSpeed,
        };
        SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, Marshal.SizeOf<PowerThrottlingState>());
        SetPriorityClass(GetCurrentProcess(), BelowNormalPriorityClass);
    }

    private const int ProcessPowerThrottling = 4;
    private const uint PowerThrottlingExecutionSpeed = 0x1;
    private const uint BelowNormalPriorityClass = 0x4000;

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessInformation(IntPtr process, int infoClass, ref PowerThrottlingState info, int size);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetPriorityClass(IntPtr process, uint priorityClass);
}
