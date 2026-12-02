using CoolerLcd.Core.Protocol;

namespace CoolerLcd.Tests.Protocol;

/// <summary>
/// Os valores esperados aqui foram capturados (com Frida) do WebBrowserV22Port2020.exe tocando um
/// GIF numa tela real. Se algum destes testes quebrar, o player deixou de falar igual ao original.
/// </summary>
public class LcdProtocolTests
{
    [Fact]
    public void BuildCbw_ConsultaDeTamanho_IgualAoCapturadoDoProgramaOriginal()
    {
        var cbw = LcdProtocol.BuildCbw(1, 5, dataIn: true, LcdProtocol.QueryScreenCdb);

        Assert.Equal("555342430100000005000000800010CD000000000300000000000000000000", Convert.ToHexString(cbw));
    }

    [Fact]
    public void BuildCbw_QuadroDe480x480_IgualAoCapturadoDoProgramaOriginal()
    {
        var cbw = LcdProtocol.BuildCbw(2, 0x1083, dataIn: false, LcdProtocol.BuildFrameCdb(480, 480));

        Assert.Equal("555342430200000083100000000010CD00000000063000000000DF01DF0100", Convert.ToHexString(cbw));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    public void BuildCbw_CdbForaDe1a16Bytes_Recusa(int cdbLength) =>
        Assert.Throws<ArgumentException>(() => LcdProtocol.BuildCbw(1, 0, false, new byte[cdbLength]));

    [Fact]
    public void ParseScreenInfo_RespostaRealDaTela_Le480x480() =>
        Assert.Equal(new ScreenSize(480, 480), LcdProtocol.ParseScreenInfo(Convert.FromHexString("E001E001FF")));

    [Theory]
    [InlineData("E001E001")]          // curta
    [InlineData("0000E001FF")]        // largura zero
    [InlineData("FFFFE001FF")]        // 65535 de largura
    public void ParseScreenInfo_RespostaImplausivel_LancaErroDeProtocolo(string hex) =>
        Assert.Throws<LcdProtocolException>(() => LcdProtocol.ParseScreenInfo(Convert.FromHexString(hex)));

    [Fact]
    public void ParseCsw_RespostaRealAoQuadro_DevolveStatusZero() =>
        Assert.Equal(0, LcdProtocol.ParseCsw(Convert.FromHexString("55534253020000008310000000"), expectedTag: 2));

    [Fact]
    public void ParseCsw_TagDeOutroComando_AcusaDessincronia()
    {
        // Tag errado = a resposta é de outro comando; continuar mandando dados travaria a tela.
        var e = Assert.Throws<LcdProtocolException>(() =>
            LcdProtocol.ParseCsw(Convert.FromHexString("55534253020000008310000000"), expectedTag: 3));
        Assert.Contains("esperado 3", e.Message);
    }

    [Fact]
    public void ParseCsw_PedacoDeJpegNoLugarDoStatus_AcusaDessincronia()
    {
        // Bytes que a tela devolveu de verdade quando dessincronizou durante a engenharia reversa:
        // ela ecoava trechos do JPEG como se fossem comandos.
        Assert.Throws<LcdProtocolException>(() =>
            LcdProtocol.ParseCsw(Convert.FromHexString("4A535455565758595A63646566"), expectedTag: 2));
    }

    [Fact]
    public void ParseCsw_TamanhoDiferenteDe13_LancaErroDeProtocolo() =>
        Assert.Throws<LcdProtocolException>(() => LcdProtocol.ParseCsw([], expectedTag: 1));

    [Fact]
    public void BuildFrameCdb_DimensaoInvalida_Recusa() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => LcdProtocol.BuildFrameCdb(0, 480));
}
