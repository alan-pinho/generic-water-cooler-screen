using CoolerLcd.Core.Protocol;
using CoolerLcd.Tests.Fakes;
using static CoolerLcd.Tests.Fakes.TestAnimations;

namespace CoolerLcd.Tests.Protocol;

public class LcdDeviceTests
{
    private static LcdDevice Connect(FakeScreen screen, List<int>? sleeps = null) =>
        LcdDevice.Connect(screen, ms =>
        {
            sleeps?.Add(ms);
            screen.Settled();
        });

    [Fact]
    public void Connect_EsperaUmSegundoDepoisDaConsultaAntesDoPrimeiroQuadro()
    {
        // Bug real: mandar o quadro logo após a consulta dessincronizava o firmware, que só voltava
        // desligando da energia. O programa original espera 1 s; nós também.
        var screen = new FakeScreen();
        var sleeps = new List<int>();

        using var device = Connect(screen, sleeps);
        device.SendFrame(FakeJpeg(1));

        Assert.Equal([LcdProtocol.SettleAfterQueryMs], sleeps);
        Assert.Equal(["query", "settled", "frame"], screen.Events);
    }

    [Fact]
    public void Connect_LeOTamanhoInformadoPelaTela()
    {
        using var device = Connect(new FakeScreen(320, 240));

        Assert.Equal(new ScreenSize(320, 240), device.Size);
    }

    [Fact]
    public void Connect_TelaNaoResponde_DescartaOPipe()
    {
        var screen = new FakeScreen();
        var silent = new SilentPipe(screen);

        Assert.Throws<IOException>(() => LcdDevice.Connect(silent, _ => { }));
        Assert.True(screen.Disposed);
    }

    [Fact]
    public void SendFrame_VariosQuadros_ChegamInteirosENaOrdem()
    {
        var screen = new FakeScreen();
        using var device = Connect(screen);

        device.SendFrame(FakeJpeg(1, 100));
        device.SendFrame(FakeJpeg(2, 5000));
        device.SendFrame(FakeJpeg(3, 7));

        Assert.Equal([1, 2, 3], screen.Frames.Select(Marker));
        Assert.Equal([100, 5000, 7], screen.Frames.Select(f => f.Length));
    }

    [Fact]
    public void SendFrame_StatusComTagErrado_LancaParaForcarReconexao()
    {
        var screen = new FakeScreen();
        using var device = Connect(screen);
        screen.CorruptNextCsw = true;

        Assert.Throws<LcdProtocolException>(() => device.SendFrame(FakeJpeg(1)));
    }

    [Fact]
    public void SendFrame_TelaRecusaOQuadro_Lanca()
    {
        var screen = new FakeScreen { FrameStatus = 1 };
        using var device = Connect(screen);

        Assert.Throws<LcdProtocolException>(() => device.SendFrame(FakeJpeg(1)));
    }

    [Fact]
    public void SendFrame_DadosQueNaoSaoJpeg_RecusaSemTocarNoUsb()
    {
        var screen = new FakeScreen();
        using var device = Connect(screen);

        Assert.Throws<ArgumentException>(() => device.SendFrame([1, 2, 3, 4, 5]));
        Assert.Empty(screen.Frames);
    }

    [Fact]
    public void SendFrame_MaiorQueOBufferDaTela_RecusaSemTocarNoUsb()
    {
        var screen = new FakeScreen();
        using var device = Connect(screen);

        Assert.Throws<ArgumentException>(() => device.SendFrame(FakeJpeg(1, LcdProtocol.MaxFrameBytes + 1)));
        Assert.Empty(screen.Frames);
    }

    /// <summary>Aceita escritas mas nunca responde (tela travada).</summary>
    private sealed class SilentPipe(FakeScreen inner) : CoolerLcd.Core.Usb.IUsbPipe
    {
        public void Write(ReadOnlySpan<byte> data) { }
        public int Read(Span<byte> buffer) => throw new IOException("Timeout.");
        public void Dispose() => inner.Dispose();
    }
}
