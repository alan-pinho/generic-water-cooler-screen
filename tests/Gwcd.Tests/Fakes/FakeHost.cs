using Gwcd.Core.Animation;
using Gwcd.Core.Localization;
using Gwcd.Core.Player;
using Gwcd.Core.Usb;

namespace Gwcd.Tests.Fakes;

/// <summary>Host do player com relógio controlado: esperar só avança o tempo, nada dorme de verdade.</summary>
internal sealed class FakeHost : IPlayerHost
{
    private readonly Queue<Wake> _scriptedWakes = new();
    private FakeScreen? _currentScreen;

    public long NowMs { get; private set; }
    public Texts Texts { get; set; } = Texts.Portuguese;
    public List<int> Waits { get; } = [];
    public List<int> Sleeps { get; } = [];
    public List<PlayerStatus> Statuses { get; } = [];
    public int OpenDeviceCalls { get; private set; }

    public Func<IUsbPipe?> DeviceFactory { get; set; } = () => null;
    public Func<LcdAnimationReader?> AnimationFactory { get; set; } = () => null;

    public void Advance(int ms) => NowMs += ms;

    /// <summary>A próxima espera é interrompida por este evento (reload/stop da janela).</summary>
    public void QueueWake(Wake wake) => _scriptedWakes.Enqueue(wake);

    public Wake Wait(int ms)
    {
        Waits.Add(ms);
        if (_scriptedWakes.TryDequeue(out var wake))
            return wake;
        NowMs += ms;
        return Wake.Timeout;
    }

    public void Sleep(int ms)
    {
        Sleeps.Add(ms);
        NowMs += ms;
        _currentScreen?.Settled();
    }

    public IUsbPipe? OpenDevice()
    {
        OpenDeviceCalls++;
        var pipe = DeviceFactory();
        _currentScreen = pipe as FakeScreen;
        return pipe;
    }

    public LcdAnimationReader? OpenCurrentAnimation() => AnimationFactory();

    public void ReportStatus(PlayerStatus status) => Statuses.Add(status);
}
