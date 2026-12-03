using CoolerLcd.Core.Player;

namespace CoolerLcd.Tests.Player;

public sealed class LaunchThrottleTests
{
    [Theory]
    [InlineData(0L)]
    [InlineData(12_345L)]
    [InlineData(long.MaxValue)]
    public void TryAcquire_PrimeiroClique_Abre(long now)
    {
        // Bug real: a "última abertura" começava em long.MinValue; now - long.MinValue estoura para
        // negativo, parecia "abriu agora há pouco" e o ícone da bandeja nunca abria a janela.
        Assert.True(new LaunchThrottle(5000).TryAcquire(now));
    }

    [Fact]
    public void TryAcquire_CliqueRepetidoDentroDoIntervalo_NaoAbreDeNovo()
    {
        var throttle = new LaunchThrottle(5000);
        throttle.TryAcquire(1_000);

        Assert.False(throttle.TryAcquire(5_999));
    }

    [Fact]
    public void TryAcquire_DepoisDoIntervalo_AbreDeNovo()
    {
        var throttle = new LaunchThrottle(5000);
        throttle.TryAcquire(1_000);

        Assert.True(throttle.TryAcquire(6_000));
    }

    [Fact]
    public void Reset_DepoisDeFalharAoAbrir_DeixaOProximoCliqueTentar()
    {
        var throttle = new LaunchThrottle(5000);
        throttle.TryAcquire(1_000);

        throttle.Reset();

        Assert.True(throttle.TryAcquire(1_001));
    }
}
