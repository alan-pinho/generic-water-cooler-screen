using Gwcd.Core.Animation;
using Gwcd.Core.Localization;
using Gwcd.Core.Usb;
using Gwcd.Core.Player;
using Gwcd.Tests.Fakes;
using static Gwcd.Tests.Fakes.TestAnimations;

namespace Gwcd.Tests.Player;

public sealed class PlayerEngineTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly FakeHost _host = new();

    private string Anim(string name, int[] delays, byte firstMarker = 0) =>
        TestAnimations.Write(_dir.File(name), delays, firstMarker);

    private PlayerEngine Engine(string? animationPath, FakeScreen? screen = null)
    {
        _host.AnimationFactory = () => animationPath is null ? null : LcdAnimationReader.Open(animationPath);
        if (screen is not null)
            _host.DeviceFactory = () => screen;
        return new PlayerEngine(_host);
    }

    private static void Steps(PlayerEngine engine, int n)
    {
        for (var i = 0; i < n; i++)
            Assert.True(engine.Step());
    }

    [Fact]
    public void Tocando_MandaOsQuadrosEmLoopEEsperaADuracaoDeCada()
    {
        var screen = new FakeScreen();
        using var engine = Engine(Anim("a.lcdanim", [50, 100, 200]), screen);

        Steps(engine, 4);

        Assert.Equal([0, 1, 2, 0], screen.Frames.Select(Marker));
        Assert.Equal([50, 100, 200, 50], _host.Waits);
        Assert.Equal(PlayerState.Playing, _host.Statuses[^1].State);
    }

    [Fact]
    public void Tocando_TempoGastoNoUsbEDescontadoDaEspera()
    {
        // Sem isso a animação fica mais lenta que o GIF original (o envio leva alguns ms).
        var screen = new FakeScreen();
        screen.OnFrame = () => _host.Advance(20);
        using var engine = Engine(Anim("a.lcdanim", [50, 50]), screen);

        Steps(engine, 3);

        Assert.Equal([30, 30, 30], _host.Waits);
    }

    [Fact]
    public void Tocando_DepoisDeUmTravamentoLongo_NaoDisparaQuadrosAtrasadosEmRajada()
    {
        // Ex.: o PC voltou da suspensão. Recuperar 10 s de atraso mandaria centenas de quadros sem pausa.
        var screen = new FakeScreen();
        var first = true;
        screen.OnFrame = () =>
        {
            if (first) _host.Advance(10_000);
            first = false;
        };
        using var engine = Engine(Anim("a.lcdanim", [100, 100]), screen);

        Steps(engine, 3);

        Assert.Equal([0, 100, 100], _host.Waits);
    }

    [Fact]
    public void ImagemParada_ReenviaUmaVezPorSegundo()
    {
        // A tela exibe o quadro anterior ao último recebido: uma imagem enviada uma vez só nunca aparece.
        var screen = new FakeScreen();
        using var engine = Engine(Anim("a.lcdanim", [100]), screen);

        Steps(engine, 3);

        Assert.Equal(3, screen.Frames.Count);
        Assert.Equal([PlayerEngine.StaticResendMs, PlayerEngine.StaticResendMs, PlayerEngine.StaticResendMs], _host.Waits);
    }

    [Fact]
    public void TelaDesconectaNoMeio_ReconectaRefazendoAConsultaERecomecaDoPrimeiroQuadro()
    {
        var first = new FakeScreen { UnplugAfterFrames = 2 };
        var second = new FakeScreen();
        var screens = new Queue<FakeScreen>([first, second]);
        _host.DeviceFactory = () => screens.Dequeue();
        _host.AnimationFactory = () => LcdAnimationReader.Open(Anim("a.lcdanim", [50, 50, 50]));
        using var engine = new PlayerEngine(_host);

        Steps(engine, 5); // 2 quadros, falha, reconecta, 2 quadros

        Assert.True(first.Disposed);
        Assert.Equal([0, 1], first.Frames.Select(Marker));
        Assert.Equal("query", second.Events[0]);
        Assert.Equal([0, 1], second.Frames.Select(Marker));
        Assert.Contains(_host.Statuses, s => s.State == PlayerState.NoDevice);
        Assert.Equal(PlayerState.Playing, _host.Statuses[^1].State);
    }

    [Fact]
    public void TelaRespondeForaDeSincronia_DescartaAConexaoEmVezDeContinuarMandando()
    {
        var first = new FakeScreen();
        using var engine = Engine(Anim("a.lcdanim", [50, 50]), first);

        engine.Step();
        first.CorruptNextCsw = true;
        engine.Step();

        Assert.True(first.Disposed);
        Assert.Equal(PlayerEngine.RetryDelayMs, _host.Waits[^1]);
    }

    [Fact]
    public void SemTela_TentaDeNovoACada3SegundosSemTravar()
    {
        using var engine = Engine(Anim("a.lcdanim", [50]));

        Steps(engine, 3);

        Assert.Equal(3, _host.OpenDeviceCalls);
        Assert.Equal([3000, 3000, 3000], _host.Waits);
        Assert.Single(_host.Statuses); // status repetido não é regravado a cada tentativa
        Assert.Equal(PlayerState.NoDevice, _host.Statuses[0].State);
    }

    /// <summary>Tela travada de verdade: aceita abrir, mas toda transferência estoura o tempo.</summary>
    private sealed class FrozenScreen : IUsbPipe
    {
        public void Write(ReadOnlySpan<byte> data) => throw new UsbTransferException(UsbTransferException.ErrorSemTimeout);
        public int Read(Span<byte> buffer) => throw new UsbTransferException(UsbTransferException.ErrorSemTimeout);
        public void Dispose() { }
    }

    [Fact]
    public void TelaParouDeResponder_StatusDizOQueFazerSemTextoTecnico()
    {
        using var engine = Engine(Anim("a.lcdanim", [50]));
        _host.DeviceFactory = () => new FrozenScreen();

        Steps(engine, 2);

        var status = Assert.Single(_host.Statuses); // continua tentando, mas sem piscar o status
        Assert.Equal(PlayerState.NoDevice, status.State);
        Assert.Contains("cabo USB", status.Message);
        Assert.DoesNotContain("semáforo", status.Message);
        Assert.DoesNotContain(": ", status.Message); // sem "Conexão perdida: Falha ao enviar: ..." encadeado
    }

    [Fact]
    public void TelaForaDeSincronia_StatusNaoMostraDetalheDeProtocolo()
    {
        var screen = new FakeScreen();
        using var engine = Engine(Anim("a.lcdanim", [50, 50]), screen);

        engine.Step();
        screen.CorruptNextCsw = true;
        engine.Step();

        var status = _host.Statuses[^1];
        Assert.Equal(PlayerState.NoDevice, status.State);
        Assert.DoesNotContain("esperado", status.Message);
        Assert.Contains("Reconectando", status.Message);
    }

    [Fact]
    public void Status_SaiNoIdiomaDoHost()
    {
        var screen = new FakeScreen();
        using var engine = Engine(Anim("a.lcdanim", [50]), screen);
        _host.Texts = Texts.English;

        engine.Step();

        Assert.Equal(Texts.English.Playing("480x480"), _host.Statuses[^1].Message);
    }

    [Fact]
    public void TrocarIdiomaERecarregar_ProximoStatusJaSaiNoIdiomaNovo()
    {
        // A janela troca o idioma, grava e manda o player recarregar; o host relê o idioma.
        using var engine = Engine(animationPath: null);
        engine.Step();
        Assert.Equal(Texts.Portuguese.NothingSelected, _host.Statuses[^1].Message);

        _host.Texts = Texts.Spanish;
        _host.QueueWake(Wake.Reload);
        engine.Step(); // a espera é interrompida pelo reload
        engine.Step(); // recarrega e reporta de novo

        Assert.Equal(Texts.Spanish.NothingSelected, _host.Statuses[^1].Message);
    }

    [Fact]
    public void TelaEmUsoPorOutroPrograma_MostraOMotivoNoIdioma()
    {
        using var engine = Engine(Anim("a.lcdanim", [50]));
        _host.Texts = Texts.English;
        _host.DeviceFactory = () => throw new UsbTransferException(UsbTransferException.ErrorAccessDenied);

        engine.Step();

        Assert.StartsWith(Texts.English.UsbInUse, _host.Statuses[^1].Message);
    }

    [Fact]
    public void NadaSelecionado_NaoAbreATela()
    {
        using var engine = Engine(animationPath: null);

        Steps(engine, 2);

        Assert.Equal(0, _host.OpenDeviceCalls);
        Assert.Equal(PlayerState.Idle, _host.Statuses[^1].State);
    }

    [Fact]
    public void Reload_TrocaDeAnimacaoEComecaDoPrimeiroQuadroDaNova()
    {
        var screen = new FakeScreen();
        var a = Anim("a.lcdanim", [50, 50, 50], firstMarker: 0);
        var b = Anim("b.lcdanim", [50, 50], firstMarker: 100);
        var current = a;
        _host.AnimationFactory = () => LcdAnimationReader.Open(current);
        _host.DeviceFactory = () => screen;
        using var engine = new PlayerEngine(_host);

        engine.Step();
        current = b;
        _host.QueueWake(Wake.Reload);
        Steps(engine, 3);

        Assert.Equal([0, 1, 100, 101], screen.Frames.Select(Marker));
    }

    [Fact]
    public void Stop_EncerraOLaco()
    {
        var screen = new FakeScreen();
        using var engine = Engine(Anim("a.lcdanim", [50]), screen);
        _host.QueueWake(Wake.Stop);

        engine.Run(); // retornar já é a asserção: o laço não pode ficar preso

        Assert.Single(screen.Frames);
    }

    [Fact]
    public void AnimacaoCorrompida_NaoMandaNadaParaATela()
    {
        var path = _dir.File("ruim.lcdanim");
        File.WriteAllText(path, "lixo");
        var screen = new FakeScreen();
        using var engine = Engine(path, screen);

        Steps(engine, 2);

        Assert.Empty(screen.Frames);
        Assert.Equal(PlayerState.Error, _host.Statuses[^1].State);
    }

    [Fact]
    public void QuadroCorrompidoNoDisco_ParaDeTocarEmVezDeMandarLixo()
    {
        var path = Anim("a.lcdanim", [50, 50]);
        var bytes = File.ReadAllBytes(path);
        bytes[^16] = 0x00; // estraga o início (FF D8) do 2º quadro
        File.WriteAllBytes(path, bytes);
        var screen = new FakeScreen();
        using var engine = Engine(path, screen);

        Steps(engine, 3);

        Assert.Single(screen.Frames);
        Assert.Equal(PlayerState.Error, _host.Statuses[^1].State);
    }

    public void Dispose() => _dir.Dispose();
}
