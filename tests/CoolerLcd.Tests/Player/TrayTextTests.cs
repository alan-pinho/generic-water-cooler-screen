using CoolerLcd.Core.Player;

namespace CoolerLcd.Tests.Player;

public sealed class TrayTextTests
{
    [Fact]
    public void Tooltip_SemStatus_MostraSoONome() =>
        Assert.Equal("CoolerLCD", TrayText.Tooltip(null));

    [Fact]
    public void Tooltip_ComStatus_MostraNomeEMensagem() =>
        Assert.Equal("CoolerLCD: Tocando na tela 480x480",
            TrayText.Tooltip(new PlayerStatus(PlayerState.Playing, "Tocando na tela 480x480")));

    [Fact]
    public void Tooltip_MensagemVazia_MostraSoONome() =>
        Assert.Equal("CoolerLCD", TrayText.Tooltip(new PlayerStatus(PlayerState.Idle, "  ")));

    [Fact]
    public void Tooltip_MensagemComQuebraDeLinha_FicaNumaLinhaSo()
    {
        // Mensagens de erro vêm de exceções e podem ter várias linhas; a dica do ícone é uma linha só.
        var tip = TrayText.Tooltip(new PlayerStatus(PlayerState.Error, "falhou\r\nde novo"));

        Assert.Equal("CoolerLCD: falhou de novo", tip);
    }

    [Fact]
    public void Tooltip_MensagemLonga_CortaNoLimiteDoWindows()
    {
        // Passar de 127 caracteres estoura o campo szTip do NOTIFYICONDATA.
        var tip = TrayText.Tooltip(new PlayerStatus(PlayerState.Error, new string('x', 500)));

        Assert.Equal(TrayText.MaxTooltipLength, tip.Length);
        Assert.EndsWith("…", tip);
    }

    [Fact]
    public void Tooltip_MensagemNoLimiteExato_NaoCorta()
    {
        var message = new string('x', TrayText.MaxTooltipLength - "CoolerLCD: ".Length);

        var tip = TrayText.Tooltip(new PlayerStatus(PlayerState.Playing, message));

        Assert.Equal(TrayText.MaxTooltipLength, tip.Length);
        Assert.DoesNotContain("…", tip);
    }
}
