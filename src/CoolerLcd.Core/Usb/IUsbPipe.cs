namespace CoolerLcd.Core.Usb;

/// <summary>
/// Canal bulk com a tela: um endpoint de saída e um de entrada.
/// Qualquer falha de transporte (timeout, dispositivo removido) vira <see cref="IOException"/>.
/// </summary>
public interface IUsbPipe : IDisposable
{
    void Write(ReadOnlySpan<byte> data);

    /// <summary>Lê um pacote. Retorna quantos bytes chegaram (pode ser menos que o buffer).</summary>
    int Read(Span<byte> buffer);
}
