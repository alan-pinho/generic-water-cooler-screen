using Gwcd.Manager.Ui;

namespace Gwcd.Tests.Ui;

public sealed class HeaderLayoutTests
{
    private const string HintText = "Clique para mostrar na tela  •  Arraste GIFs para cá  •  × remove";

    private static (Panel Header, Label Hint, Button Button) Build(int headerWidth)
    {
        var header = new Panel { Width = headerWidth, Height = 64 };
        var hint = new Label { Text = HintText, AutoSize = true, Location = new Point(8, 24), Font = Theme.Font(9.5f) };
        var button = new Button { Width = 180, Height = 38 };
        header.Controls.AddRange([hint, button]);
        return (header, hint, button);
    }

    [Theory]
    [InlineData(250)]  // mais estreito do que a janela permite: o pior caso
    [InlineData(450)]  // largura da biblioteca com a janela no tamanho mínimo
    [InlineData(1200)] // janela maximizada
    public void Apply_DicaNuncaPassaPorBaixoDoBotao(int width)
    {
        // Bug real: a dica tinha posição e largura fixas e o botão "Adicionar GIF" acompanhava a
        // borda direita; com a janela estreita ou escala de tela maior, um cobria o outro.
        var (header, hint, button) = Build(width);

        HeaderLayout.Apply(header, hint, button);

        Assert.False(hint.Bounds.IntersectsWith(button.Bounds),
            $"dica {hint.Bounds} sobrepõe o botão {button.Bounds}");
        Assert.True(header.Height >= hint.Bottom, "o cabeçalho tem que caber a dica inteira");
    }

    [Fact]
    public void Apply_Estreito_QuebraADicaECresceOCabecalho()
    {
        var (header, hint, button) = Build(450);
        var oneLine = TextRenderer.MeasureText("X", hint.Font).Height;

        HeaderLayout.Apply(header, hint, button);

        Assert.True(hint.Height > oneLine, "a dica deveria quebrar em mais de uma linha");
        Assert.True(header.Height >= hint.Bottom, "o cabeçalho tem que caber a dica inteira");
    }

    [Fact]
    public void Apply_Largo_DicaEmUmaLinhaEBotaoNaDireita()
    {
        var (header, hint, button) = Build(1200);
        var oneLine = TextRenderer.MeasureText("X", hint.Font).Height;

        HeaderLayout.Apply(header, hint, button);

        Assert.True(hint.Height < oneLine * 2, "com espaço sobrando a dica fica numa linha só");
        Assert.True(button.Right <= header.Width && button.Right > header.Width - 20);
    }
}
