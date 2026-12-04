using Gwcd.Core.Usb;

namespace Gwcd.Tests.Protocol;

public sealed class StallRecoveryTests
{
    private const int ErrorSemTimeout = UsbTransferException.ErrorSemTimeout;

    /// <summary>Transferência simulada: cada item é o resultado de uma tentativa (0 = sucesso).</summary>
    private sealed class ScriptedTransfer(params int[] results)
    {
        public int Attempts { get; private set; }
        public int Clears { get; private set; }

        public bool Attempt(out uint transferred, out int error)
        {
            error = results[Attempts++];
            transferred = error == 0 ? 13u : 0u;
            return error == 0;
        }

        public void ClearHalt() => Clears++;

        public uint Run() => StallRecovery.Run(Attempt, ClearHalt);
    }

    [Fact]
    public void Run_Sucesso_NaoLimpaOEndpoint()
    {
        var t = new ScriptedTransfer(0);

        Assert.Equal(13u, t.Run());
        Assert.Equal(0, t.Clears);
    }

    [Fact]
    public void Run_StallSeguidoDeSucesso_LimpaERepete()
    {
        // Comportamento do programa original: STALL → libusb_clear_halt → mesma transferência de novo.
        var t = new ScriptedTransfer(StallRecovery.ErrorGenFailure, StallRecovery.ErrorGenFailure, 0);

        Assert.Equal(13u, t.Run());
        Assert.Equal(3, t.Attempts);
        Assert.Equal(2, t.Clears);
    }

    [Fact]
    public void Run_StallEmTodasAsTentativas_DesisteNoLimiteComEndpointLimpo()
    {
        var t = new ScriptedTransfer(Enumerable.Repeat(StallRecovery.ErrorGenFailure, 10).ToArray());

        var e = Assert.Throws<UsbTransferException>(() => t.Run());

        Assert.Equal(StallRecovery.MaxAttempts, t.Attempts);
        // A última limpeza importa: sem ela a próxima conexão começaria com o endpoint travado.
        Assert.Equal(StallRecovery.MaxAttempts, t.Clears);
        Assert.Equal(StallRecovery.ErrorGenFailure, e.Win32Error);
    }

    [Fact]
    public void Run_TempoEsgotado_FalhaNaHoraSemRepetir()
    {
        // Timeout é o sintoma do firmware dessincronizado: repetir não recupera e só atrasa a
        // reconexão; reenviar uma escrita que talvez tenha chegado em parte pode piorar.
        var t = new ScriptedTransfer(ErrorSemTimeout, 0);

        var e = Assert.Throws<UsbTransferException>(() => t.Run());
        Assert.Equal(ErrorSemTimeout, e.Win32Error);
        Assert.Equal(1, t.Attempts);
        Assert.Equal(0, t.Clears);
    }

    [Fact]
    public void Run_StallDepoisOutroErro_ParaNoOutroErro()
    {
        var t = new ScriptedTransfer(StallRecovery.ErrorGenFailure, ErrorSemTimeout, 0);

        Assert.Throws<UsbTransferException>(() => t.Run());
        Assert.Equal(2, t.Attempts);
        Assert.Equal(1, t.Clears);
    }
}
