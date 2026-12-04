using Gwcd.Core.Animation;
using Gwcd.Core.Protocol;
using Gwcd.Core.Usb;

namespace Gwcd.Core.Player;

public enum Wake
{
    Timeout,
    Reload,
    Stop,
}

/// <summary>Tudo o que o laço do player precisa do mundo externo (substituível em teste).</summary>
public interface IPlayerHost
{
    long NowMs { get; }

    /// <summary>Espera até <paramref name="ms"/> ms ou até a janela pedir para recarregar/parar.</summary>
    Wake Wait(int ms);

    /// <summary>Pausa curta e não interrompível (usada na conexão com a tela).</summary>
    void Sleep(int ms);

    /// <summary>Abre a tela; null se não estiver conectada. Pode lançar IOException.</summary>
    IUsbPipe? OpenDevice();

    /// <summary>Abre a animação escolhida; null se nenhuma. Pode lançar IOException/InvalidDataException.</summary>
    LcdAnimationReader? OpenCurrentAnimation();

    void ReportStatus(PlayerStatus status);
}

public enum PlayerState
{
    Idle,
    NoDevice,
    Playing,
    Error,
}

public readonly record struct PlayerStatus(PlayerState State, string Message)
{
    public string Serialize() => $"{State}\n{Message}";

    public static PlayerStatus Parse(string text)
    {
        var parts = text.Split('\n', 2);
        return Enum.TryParse<PlayerState>(parts[0].Trim(), out var s)
            ? new PlayerStatus(s, parts.Length > 1 ? parts[1].Trim() : "")
            : new PlayerStatus(PlayerState.Error, "Estado desconhecido");
    }
}

/// <summary>
/// Laço do player: manda o quadro atual, espera a duração dele e repete. Reconecta sozinho
/// quando a tela some (cabo, suspensão do PC, outro programa) e troca de animação quando a janela
/// avisa.
/// </summary>
public sealed class PlayerEngine(IPlayerHost host) : IDisposable
{
    public const int RetryDelayMs = 3000;

    /// <summary>
    /// A tela exibe sempre o quadro anterior ao último recebido, então uma imagem parada precisa
    /// ser reenviada; uma vez por segundo também serve de "keep-alive".
    /// </summary>
    public const int StaticResendMs = 1000;

    /// <summary>Atraso tolerado antes de desistir de "alcançar" o cronograma (ex.: volta da suspensão).</summary>
    public const int MaxLagMs = 1000;

    private const int IdleWaitMs = 60_000;

    private LcdDevice? _device;
    private LcdAnimationReader? _animation;
    private bool _animationLoaded;
    private int _frame;
    private long _nextDue;
    private PlayerStatus? _lastStatus;

    public void Run()
    {
        while (Step()) { }
    }

    /// <summary>Uma iteração do laço. Retorna false quando foi pedido para parar.</summary>
    public bool Step()
    {
        if (!_animationLoaded)
            LoadAnimation();

        if (_animation is null)
            return Continue(host.Wait(IdleWaitMs));

        if (_device is null && !TryConnect())
            return Continue(host.Wait(RetryDelayMs));

        var frames = _animation.Index.Frames;
        try
        {
            _device!.SendFrame(_animation.ReadFrame(_frame));
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException)
        {
            // Arquivo corrompido: parar de tocar em vez de mandar lixo para a tela.
            CloseAnimation();
            Report(PlayerState.Error, $"Animação corrompida: {e.Message}");
            return Continue(host.Wait(IdleWaitMs));
        }
        catch (IOException e)
        {
            DropDevice();
            Report(PlayerState.NoDevice, DescribeDeviceError(e));
            return Continue(host.Wait(RetryDelayMs));
        }

        Report(PlayerState.Playing, $"Tocando na tela {_device.Size}");

        var delay = frames.Length == 1 ? StaticResendMs : frames[_frame].DelayMs;
        _frame = (_frame + 1) % frames.Length;

        // Cronograma absoluto: o tempo gasto no USB não acumula atraso na animação.
        _nextDue += delay;
        var now = host.NowMs;
        if (now - _nextDue > MaxLagMs)
            _nextDue = now;
        return Continue(host.Wait((int)Math.Max(0, _nextDue - now)));
    }

    private bool Continue(Wake wake)
    {
        switch (wake)
        {
            case Wake.Stop:
                return false;
            case Wake.Reload:
                _animationLoaded = false;
                break;
        }
        return true;
    }

    private void LoadAnimation()
    {
        CloseAnimation();
        _animationLoaded = true;
        _frame = 0;
        _nextDue = host.NowMs;
        try
        {
            _animation = host.OpenCurrentAnimation();
            if (_animation is null)
                Report(PlayerState.Idle, "Nenhuma animação selecionada");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Report(PlayerState.Error, $"Não foi possível abrir a animação: {e.Message}");
        }
    }

    private bool TryConnect()
    {
        IUsbPipe? pipe;
        try
        {
            pipe = host.OpenDevice();
        }
        catch (IOException e)
        {
            Report(PlayerState.NoDevice, e.Message);
            return false;
        }
        if (pipe is null)
        {
            Report(PlayerState.NoDevice, "Tela não encontrada. Confira se o cabo USB dela está conectado.");
            return false;
        }

        try
        {
            _device = LcdDevice.Connect(pipe, host.Sleep);
        }
        catch (IOException e)
        {
            Report(PlayerState.NoDevice, DescribeDeviceError(e));
            return false;
        }
        _frame = 0;
        _nextDue = host.NowMs;
        return true;
    }

    /// <summary>
    /// Texto para o usuário: o que aconteceu e o que fazer. As falhas de USB já vêm assim
    /// (<see cref="UsbTransferException"/>); detalhes de protocolo não ajudam quem lê.
    /// </summary>
    public static string DescribeDeviceError(IOException e) => e switch
    {
        LcdProtocolException => "A tela respondeu de forma inesperada. Reconectando…",
        _ => e.Message,
    };

    private void DropDevice()
    {
        _device?.Dispose();
        _device = null;
    }

    private void CloseAnimation()
    {
        _animation?.Dispose();
        _animation = null;
    }

    private void Report(PlayerState state, string message)
    {
        var status = new PlayerStatus(state, message);
        if (status == _lastStatus)
            return;
        _lastStatus = status;
        host.ReportStatus(status);
    }

    public void Dispose()
    {
        DropDevice();
        CloseAnimation();
    }
}
