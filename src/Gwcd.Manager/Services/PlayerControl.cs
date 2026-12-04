using System.Diagnostics;
using Gwcd.Core.Ipc;
using Gwcd.Core.Localization;
using Gwcd.Core.Player;
using Gwcd.Core.Settings;
using Microsoft.Win32;

namespace Gwcd.Manager.Services;

/// <summary>Liga a janela ao player em segundo plano.</summary>
/// <param name="runKey">Chave de HKCU com a inicialização automática; os testes passam uma descartável.</param>
public sealed class PlayerControl(AppPaths paths, string runKey = PlayerControl.WindowsRunKey)
{
    public const string WindowsRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string RunValue = "GWCD";

    /// <summary>Nome da entrada nas versões chamadas CoolerLCD; apontava para CoolerLcdPlayer.exe.</summary>
    public const string LegacyRunValue = "CoolerLCD";

    public static string PlayerExe => Path.Combine(AppContext.BaseDirectory, "GWCDPlayer.exe");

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

    /// <summary>Grava e, se o player estiver rodando, manda ele reler (sem iniciar se estiver parado).</summary>
    public void Reload(AppSettings settings)
    {
        settings.Save(paths.SettingsFile);
        PlayerIpc.SignalReload();
    }

    public void StartPlayer()
    {
        if (!PlayerExists || PlayerIpc.IsPlayerRunning())
            return;
        Process.Start(new ProcessStartInfo(PlayerExe) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory });
    }

    public void StopPlayer() => PlayerIpc.SignalStop();

    public PlayerStatus ReadStatus(Texts t)
    {
        if (!PlayerIpc.IsPlayerRunning())
            return new PlayerStatus(PlayerState.Idle, PlayerExists ? t.PlayerStopped : t.PlayerMissing);
        try
        {
            return File.Exists(paths.StatusFile)
                ? PlayerStatus.Parse(File.ReadAllText(paths.StatusFile), t)
                : new PlayerStatus(PlayerState.Idle, t.Starting);
        }
        catch (IOException)
        {
            return new PlayerStatus(PlayerState.Idle, t.Starting);
        }
    }

    public bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(runKey);
            return key?.GetValue(RunValue) is string || key?.GetValue(LegacyRunValue) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(runKey);
            key.DeleteValue(LegacyRunValue, throwOnMissingValue: false);
            if (value)
                key.SetValue(RunValue, $"\"{PlayerExe}\"");
            else
                key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
    }

    /// <summary>
    /// Quem instalou a versão chamada CoolerLCD tem a entrada antiga, que aponta para um executável
    /// que não existe mais: troca pela nova, mantendo a escolha de iniciar com o Windows.
    /// </summary>
    public void MigrateLegacyAutostart()
    {
        using var key = Registry.CurrentUser.OpenSubKey(runKey);
        if (key?.GetValue(LegacyRunValue) is string)
            StartsWithWindows = true;
    }
}
