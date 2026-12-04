using Gwcd.Core.Localization;
using Gwcd.Core.Usb;

namespace Gwcd.Tests.Protocol;

public sealed class UsbTransferExceptionTests
{
    public static TheoryData<UiLanguage> Languages => [UiLanguage.Portuguese, UiLanguage.English, UiLanguage.Spanish];

    [Fact]
    public void TempoEsgotado_DizParaReconectarOCaboEnaoFalaDeSemaforo()
    {
        // Bug real: quando a tela parou de responder, o usuário viu "O tempo limite do semáforo
        // expirou", o texto do Windows para ERROR_SEM_TIMEOUT.
        var text = new UsbTransferException(UsbTransferException.ErrorSemTimeout).Describe(Texts.Portuguese);

        Assert.DoesNotContain("semáforo", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("parou de responder", text);
        Assert.Contains("cabo USB", text);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void TempoEsgotado_EmTodoIdiomaUsaOTextoProprio(UiLanguage language)
    {
        var t = Texts.For(language, 0);

        var text = new UsbTransferException(UsbTransferException.ErrorSemTimeout).Describe(t);

        Assert.StartsWith(t.UsbTimeout, text);
        Assert.Contains("USB", text);
    }

    [Theory]
    [InlineData(UsbTransferException.ErrorSemTimeout)]
    [InlineData(UsbTransferException.ErrorGenFailure)]
    [InlineData(UsbTransferException.ErrorDeviceNotConnected)]
    [InlineData(UsbTransferException.ErrorOperationAborted)]
    [InlineData(UsbTransferException.ErrorAccessDenied)]
    [InlineData(1784)] // código que não tem texto próprio
    public void Mensagem_TerminaComOCodigoParaQuemForInvestigar(int code)
    {
        var e = new UsbTransferException(code);

        Assert.EndsWith($"(erro {code})", e.Describe(Texts.Portuguese));
        Assert.EndsWith($"(error {code})", e.Describe(Texts.English));
        Assert.Equal(code, e.Win32Error);
        Assert.IsAssignableFrom<IOException>(e); // o player trata como queda de conexão
    }

    [Theory]
    [InlineData(UsbTransferException.ErrorFileNotFound)]
    [InlineData(UsbTransferException.ErrorBadCommand)]
    [InlineData(UsbTransferException.ErrorNoSuchDevice)]
    [InlineData(UsbTransferException.ErrorDeviceNotConnected)]
    public void CaboRemovido_DizQueATelaFoiDesconectada(int code)
    {
        Assert.Equal(Texts.Portuguese.UsbDisconnected, UsbTransferException.Describe(Texts.Portuguese, code));
    }

    [Fact]
    public void AcessoNegado_DizQueOutroProgramaEstaUsando()
    {
        Assert.Equal(Texts.English.UsbInUse, UsbTransferException.Describe(Texts.English, UsbTransferException.ErrorAccessDenied));
    }

    [Fact]
    public void FalhaAoIniciar_TemTextoProprioIndependenteDoCodigo()
    {
        var e = new UsbTransferException(UsbTransferException.ErrorGenFailure, initializing: true);

        Assert.StartsWith(Texts.Spanish.UsbInitFailed, e.Describe(Texts.Spanish));
    }

    [Fact]
    public void CodigoSemTextoProprio_AindaExplicaQueEhOUsbDaTela()
    {
        var text = UsbTransferException.Describe(Texts.Portuguese, 1784);

        Assert.StartsWith("Falha na comunicação USB com a tela:", text);
    }
}
