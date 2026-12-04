using System.ComponentModel;

namespace Gwcd.Core.Usb;

/// <summary>
/// Falha do WinUSB com uma mensagem que o usuário entende e diz o que fazer. O texto do
/// Windows para o mesmo código costuma não fazer sentido aqui: o tempo esgotado do USB, por
/// exemplo, aparece como "O tempo limite do semáforo expirou".
/// </summary>
public sealed class UsbTransferException(int win32Error)
    : IOException($"{Describe(win32Error)} (erro {win32Error})")
{
    public const int ErrorFileNotFound = 2;
    public const int ErrorInvalidHandle = 6;
    public const int ErrorBadCommand = 22;
    public const int ErrorGenFailure = 31;
    public const int ErrorSemTimeout = 121;
    public const int ErrorNoSuchDevice = 433;
    public const int ErrorOperationAborted = 995;
    public const int ErrorDeviceNotConnected = 1167;

    /// <summary>Código Win32 original, para quem precisar investigar.</summary>
    public int Win32Error { get; } = win32Error;

    public static string Describe(int win32Error) => win32Error switch
    {
        // O firmware dessincroniza e para de aceitar dados; nenhum comando USB o recupera,
        // só cortar a energia da tela (verificado no aparelho real).
        ErrorSemTimeout => "A tela parou de responder. Desconecte e reconecte o cabo USB dela para religá-la.",
        ErrorFileNotFound or ErrorInvalidHandle or ErrorBadCommand or ErrorNoSuchDevice or ErrorDeviceNotConnected
            => "A tela foi desconectada. Esperando ela voltar…",
        ErrorGenFailure => "A tela recusou o comando. Tentando de novo…",
        ErrorOperationAborted => "A comunicação com a tela foi interrompida. Tentando de novo…",
        _ => $"Falha na comunicação USB com a tela: {new Win32Exception(win32Error).Message.TrimEnd('.', ' ')}.",
    };
}
