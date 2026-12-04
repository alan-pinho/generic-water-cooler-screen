using System.ComponentModel;
using Gwcd.Core.Localization;

namespace Gwcd.Core.Usb;

/// <summary>
/// Falha do WinUSB. Guarda só o código: o texto para o usuário sai de <see cref="Describe"/>, no
/// idioma escolhido. O texto do Windows para o mesmo código costuma não fazer sentido aqui: o
/// tempo esgotado do USB, por exemplo, aparece como "O tempo limite do semáforo expirou".
/// </summary>
/// <param name="initializing">A falha foi ao iniciar o WinUSB, não numa transferência.</param>
public sealed class UsbTransferException(int win32Error, bool initializing = false)
    : IOException($"USB error {win32Error}{(initializing ? " (WinUsb_Initialize)" : "")}")
{
    public const int ErrorFileNotFound = 2;
    public const int ErrorAccessDenied = 5;
    public const int ErrorInvalidHandle = 6;
    public const int ErrorBadCommand = 22;
    public const int ErrorGenFailure = 31;
    public const int ErrorSemTimeout = 121;
    public const int ErrorNoSuchDevice = 433;
    public const int ErrorOperationAborted = 995;
    public const int ErrorDeviceNotConnected = 1167;

    /// <summary>Código Win32 original, para quem precisar investigar.</summary>
    public int Win32Error { get; } = win32Error;

    public bool Initializing { get; } = initializing;

    /// <summary>O que aconteceu e o que fazer, com o código no fim.</summary>
    public string Describe(Texts t)
    {
        var text = Initializing ? t.UsbInitFailed : Describe(t, Win32Error);
        return t.WithErrorCode(text, Win32Error);
    }

    public static string Describe(Texts t, int win32Error) => win32Error switch
    {
        // O firmware dessincroniza e para de aceitar dados; nenhum comando USB o recupera,
        // só cortar a energia da tela (verificado no aparelho real).
        ErrorSemTimeout => t.UsbTimeout,
        ErrorFileNotFound or ErrorInvalidHandle or ErrorBadCommand or ErrorNoSuchDevice or ErrorDeviceNotConnected
            => t.UsbDisconnected,
        ErrorGenFailure => t.UsbRejected,
        ErrorOperationAborted => t.UsbAborted,
        ErrorAccessDenied => t.UsbInUse,
        // Último recurso: o texto do Windows vem no idioma do sistema, não no escolhido.
        _ => t.UsbOther(new Win32Exception(win32Error).Message.TrimEnd('.', ' ')),
    };
}
