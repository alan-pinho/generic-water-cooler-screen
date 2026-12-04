using Gwcd.Manager.Ui;

namespace Gwcd.Tests.Ui;

public sealed class RowLayoutTests
{
    private static int Center(Control c) => c.Margin.Top + c.Height / 2;

    [Theory]
    [InlineData(38, 17)] // botão e texto de uma linha
    [InlineData(38, 22)] // marcador "●" com fonte maior
    [InlineData(38, 34)] // mensagem de status quebrada em duas linhas
    public void CenterOn_CentroDosItensBateComODoBotao(int buttonHeight, int itemHeight)
    {
        // Bug real: margens fixas deixavam o texto de status 2px abaixo do texto do botão.
        var button = new Button { Height = buttonHeight, Margin = Padding.Empty };
        var item = new Label { AutoSize = false, Height = itemHeight, Margin = new Padding(0, 99, 4, 0) };

        RowLayout.CenterOn(button, item);

        Assert.InRange(Center(item) - Center(button), -1, 1);
        Assert.Equal(4, item.Margin.Right); // só mexe na margem de cima
    }

    [Fact]
    public void BotaoAtivo_NaoFicaComCaraDeDesativado()
    {
        // Bug real: com as configurações abertas o botão era desativado e o texto cinza sumia no fundo.
        var button = new Button();
        Widgets.StyleButton(button, "⚙  Configurações", primary: false);

        Widgets.SetActive(button, true);

        Assert.True(button.Enabled);
        Assert.Equal(Theme.Accent, button.ForeColor);

        Widgets.SetActive(button, false);

        Assert.Equal(Theme.Text, button.ForeColor);
    }
}
