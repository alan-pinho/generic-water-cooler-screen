using CoolerLcd.Core.Usb;

namespace CoolerLcd.Core.Protocol;

/// <summary>
/// Uma sessão aberta com a tela. Não é thread-safe: um único laço de envio deve ser dono dela.
/// Qualquer exceção deixa a sessão inutilizável; o chamador descarta e reconecta.
/// </summary>
public sealed class LcdDevice : IDisposable
{
    private readonly IUsbPipe _pipe;
    private readonly Action<int> _sleep;
    private readonly byte[] _frameCdb;
    private readonly byte[] _cswBuffer = new byte[64];
    private uint _tag;

    public ScreenSize Size { get; }

    private LcdDevice(IUsbPipe pipe, Action<int> sleep, ScreenSize size, uint lastTag)
    {
        _pipe = pipe;
        _sleep = sleep;
        Size = size;
        _tag = lastTag;
        _frameCdb = LcdProtocol.BuildFrameCdb(size.Width, size.Height);
    }

    /// <summary>
    /// Consulta o tamanho da tela e espera o firmware se acomodar. Em caso de falha o pipe é
    /// descartado.
    /// </summary>
    public static LcdDevice Connect(IUsbPipe pipe, Action<int>? sleep = null)
    {
        sleep ??= Thread.Sleep;
        try
        {
            const uint tag = 1;
            pipe.Write(LcdProtocol.BuildCbw(tag, LcdProtocol.ScreenInfoLength, dataIn: true, LcdProtocol.QueryScreenCdb));
            var info = new byte[64];
            var n = pipe.Read(info);
            var size = LcdProtocol.ParseScreenInfo(info.AsSpan(0, n));
            var csw = new byte[64];
            n = pipe.Read(csw);
            LcdProtocol.ParseCsw(csw.AsSpan(0, n), tag);

            sleep(LcdProtocol.SettleAfterQueryMs);
            return new LcdDevice(pipe, sleep, size, tag);
        }
        catch
        {
            pipe.Dispose();
            throw;
        }
    }

    public void SendFrame(ReadOnlySpan<byte> jpeg)
    {
        // Validar antes de tocar no USB: um CBW anunciando um tamanho e dados diferentes chegando
        // é exatamente o que trava o firmware.
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8)
            throw new ArgumentException("O quadro não é um JPEG.", nameof(jpeg));
        if (jpeg.Length > LcdProtocol.MaxFrameBytes)
            throw new ArgumentException($"Quadro com {jpeg.Length} bytes passa do limite da tela.", nameof(jpeg));

        var tag = unchecked(++_tag);
        _pipe.Write(LcdProtocol.BuildCbw(tag, (uint)jpeg.Length, dataIn: false, _frameCdb));
        _pipe.Write(jpeg);
        var n = _pipe.Read(_cswBuffer);
        var status = LcdProtocol.ParseCsw(_cswBuffer.AsSpan(0, n), tag);
        if (status != 0)
            throw new LcdProtocolException($"A tela recusou o quadro (status {status}).");
    }

    public void Dispose() => _pipe.Dispose();
}
