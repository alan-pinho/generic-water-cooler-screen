using System.ComponentModel;

namespace CoolerLcd.Core.Usb;

/// <summary>
/// Recuperação de endpoint travado (STALL), igual à do programa original: ele limpa o endpoint
/// (libusb_clear_halt) e repete a mesma transferência, até 5 vezes.
/// </summary>
/// <remarks>
/// Só STALL é repetido. Tempo esgotado não: é o sintoma de firmware dessincronizado, que nenhum
/// comando USB recupera, e insistir só atrasaria a reconexão.
/// </remarks>
internal static class StallRecovery
{
    public const int MaxAttempts = 5;

    /// <summary>O WinUSB devolve ERROR_GEN_FAILURE quando o dispositivo responde STALL.</summary>
    public const int ErrorGenFailure = 31;

    /// <summary>Uma tentativa; em falha, <paramref name="error"/> é o código Win32 da chamada.</summary>
    public delegate bool Attempt(out uint transferred, out int error);

    /// <exception cref="IOException">A transferência falhou por outro motivo ou travou em todas as tentativas.</exception>
    public static uint Run(Attempt attempt, Action clearHalt, string what)
    {
        for (var i = 1; ; i++)
        {
            if (attempt(out var transferred, out var error))
                return transferred;
            if (error != ErrorGenFailure)
                throw new IOException($"{what}: {new Win32Exception(error).Message}");

            // Limpa também depois da última tentativa, para o endpoint não ficar travado na próxima conexão.
            clearHalt();
            if (i >= MaxAttempts)
                throw new IOException($"{what}: a tela travou o endpoint {MaxAttempts} vezes seguidas ({new Win32Exception(error).Message})");
        }
    }
}
