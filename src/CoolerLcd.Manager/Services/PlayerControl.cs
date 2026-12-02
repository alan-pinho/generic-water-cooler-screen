using System.Diagnostics;
using CoolerLcd.Core.Ipc;
using CoolerLcd.Core.Player;
using CoolerLcd.Core.Settings;
using Microsoft.Win32;

namespace CoolerLcd.Manager.Services;

/// <summary>Liga a janela ao player em segundo plano.</summary>
public sealed class PlayerControl(AppPaths paths)
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "CoolerLCD";

    public static string PlayerExe => Path.Combine(AppContext.BaseDirectory, "CoolerLcdPlayer.exe");

    public bool PlayerExists => File.Exists(PlayerExe);

    /// <summary>Aplica as configurações: grava, garante o player rodando e manda ele recarregar.</summary>
    public void Apply(AppSettings settings)
    {
        settings.Save(paths.SettingsFile);
        if (PlayerIpc.IsPlayerRunning())
            PlayerIpc.SignalReload();
        else
            StartPlayer();
    }

    public void StartPlayer()
    {
        if (!PlayerExists || PlayerIpc.IsPlayerRunning())
            return;
        Process.Start(new ProcessStartInfo(PlayerExe) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory });
    }

    public void StopPlayer() => PlayerIpc.SignalStop();

    public PlayerStatus ReadStatus()
    {
        if (!PlayerIpc.IsPlayerRunning())
            return new PlayerStatus(PlayerState.Idle, PlayerExists ? "Player parado" : "CoolerLcdPlayer.exe não encontrado");
        try
        {
            return File.Exists(paths.StatusFile)
                ? PlayerStatus.Parse(File.ReadAllText(paths.StatusFile))
                : new PlayerStatus(PlayerState.Idle, "Iniciando…");
        }
        catch (IOException)
        {
            return new PlayerStatus(PlayerState.Idle, "Iniciando…");
        }
    }

    public bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunValue) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
                key.SetValue(RunValue, $"\"{PlayerExe}\"");
            else
                key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
    }
}
