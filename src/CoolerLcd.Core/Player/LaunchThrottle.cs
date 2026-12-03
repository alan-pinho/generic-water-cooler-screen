namespace CoolerLcd.Core.Player;

/// <summary>
/// Evita abrir a janela duas vezes quando o ícone é clicado de novo antes de ela aparecer.
/// </summary>
public sealed class LaunchThrottle(long intervalMs)
{
    private long? _lastMs;

    /// <summary>True se pode abrir agora (e marca a abertura); false se abriu há pouco.</summary>
    public bool TryAcquire(long nowMs)
    {
        // Sem "última vez" não há o que comparar: subtrair de um valor sentinela como long.MinValue
        // estoura e bloqueava a primeira abertura para sempre.
        if (_lastMs is { } last && nowMs - last < intervalMs)
            return false;
        _lastMs = nowMs;
        return true;
    }

    /// <summary>Desfaz a marca quando a abertura falhou, para o próximo clique tentar de novo.</summary>
    public void Reset() => _lastMs = null;
}
