using Gwcd.Core.Usb;

namespace Gwcd.Tests.Protocol;

public sealed class UsbTransferExceptionTests
{
    [Fact]
    public void TempoEsgotado_DizParaReconectarOCaboEnaoFalaDeSemaforo()
    {
        // Bug real: quando a tela parou de responder, o usuário viu "O tempo limite do semáforo
        // expirou", o texto do Windows para ERROR_SEM_TIMEOUT.
        var e = new UsbTransferException(UsbTransferException.ErrorSemTimeout);

        Assert.DoesNotContain("semáforo", e.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("semaphore", e.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("parou de responder", e.Message);
        Assert.Contains("cabo USB", e.Message);
    }

    [Theory]
    [InlineData(UsbTransferException.ErrorSemTimeout)]
    [InlineData(UsbTransferException.ErrorGenFailure)]
    [InlineData(UsbTransferException.ErrorDeviceNotConnected)]
    [InlineData(UsbTransferException.ErrorOperationAborted)]
    [InlineData(1784)] // código que não tem texto próprio
    public void Mensagem_TerminaComOCodigoParaQuemForInvestigar(int code)
    {
        var e = new UsbTransferException(code);

        Assert.EndsWith($"(erro {code})", e.Message);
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
        Assert.Contains("desconectada", UsbTransferException.Describe(code));
    }

    [Fact]
    public void CodigoSemTextoProprio_AindaExplicaQueEhOUsbDaTela()
    {
        var text = UsbTransferException.Describe(1784);

        Assert.StartsWith("Falha na comunicação USB com a tela:", text);
    }
}
