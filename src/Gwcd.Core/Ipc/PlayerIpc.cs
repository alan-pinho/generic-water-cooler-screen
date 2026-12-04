namespace Gwcd.Core.Ipc;

/// <summary>Nomes compartilhados entre o player e a janela de gerenciamento.</summary>
public static class PlayerIpc
{
    /// <summary>Mutex que garante um único player e permite à janela saber se ele está rodando.</summary>
    public const string SingleInstanceMutex = @"Local\GWCD.Player";

    /// <summary>Evento que a janela sinaliza depois de mudar o settings.json.</summary>
    public const string ReloadEvent = @"Local\GWCD.Reload";

    /// <summary>Evento que a janela sinaliza para encerrar o player.</summary>
    public const string StopEvent = @"Local\GWCD.Stop";

    /// <summary>
    /// Títulos possíveis da janela de gerenciamento, um por idioma. O ícone do player procura a
    /// janela por eles para não abrir duas, e o idioma pode ter mudado depois que ele começou.
    /// </summary>
    public static IEnumerable<string> ManagerWindowTitles => Gwcd.Core.Localization.Texts.All.Select(t => t.WindowTitle);

    /// <summary>Avisa o player (se estiver rodando) para reler as configurações.</summary>
    public static void SignalReload() => Signal(ReloadEvent);

    public static void SignalStop() => Signal(StopEvent);

    public static bool IsPlayerRunning()
    {
        if (!Mutex.TryOpenExisting(SingleInstanceMutex, out var m))
            return false;
        m.Dispose();
        return true;
    }

    private static void Signal(string name)
    {
        if (EventWaitHandle.TryOpenExisting(name, out var ev))
            using (ev)
                ev.Set();
    }
}
