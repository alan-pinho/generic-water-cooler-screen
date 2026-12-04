using System.Runtime.InteropServices;

namespace Gwcd.Core.Localization;

/// <summary>Idioma escolhido nas configurações.</summary>
public enum UiLanguage
{
    /// <summary>Segue o idioma de exibição do Windows (português, espanhol; o resto vira inglês).</summary>
    System,
    Portuguese,
    English,
    Spanish,
}

/// <summary>
/// Todos os textos que o usuário vê, num idioma. Cada idioma é uma instância com todos os membros
/// obrigatórios (<c>required</c>): esquecer de traduzir um texto é erro de compilação, não um
/// buraco na tela. Feito em C# puro (sem .resx) para funcionar igual no player Native AOT.
/// </summary>
public sealed partial class Texts
{
    public required UiLanguage Language { get; init; }

    /// <summary>Nome do idioma escrito nele mesmo, para a lista de idiomas.</summary>
    public required string NativeName { get; init; }

    // ---------- janela principal ----------
    public required string WindowTitle { get; init; }
    public required string Subtitle { get; init; }
    public required string SettingsButton { get; init; }
    public required string NowOnScreen { get; init; }
    public required string NothingPlaying { get; init; }
    public required string StopAnimation { get; init; }
    public required string Library { get; init; }
    public required string LibraryHint { get; init; }
    public required string AddGif { get; init; }
    public required string AddGifButton { get; init; }
    public required string MenuShowOnScreen { get; init; }
    public required string MenuRemove { get; init; }
    public required string PickFilesTitle { get; init; }
    public required string PickFilesFilter { get; init; }
    public required string NoSupportedFiles { get; init; }
    public required Func<string, string> Converting { get; init; }
    public required string SomeFilesFailed { get; init; }
    public required Func<string, string> ConfirmRemove { get; init; }
    public required Func<string, string> Removing { get; init; }
    public required Func<int, int, string, string> ApplyingSettings { get; init; }

    // ---------- importação ----------
    public required Func<int, int, string> ImportTooManyFrames { get; init; }
    public required Func<string, string> ImportUnsupported { get; init; }
    public required string ImportCorrupt { get; init; }
    public required string ImportNotFound { get; init; }
    public required Func<int, int, string> ImportTooLarge { get; init; }
    public required string ImportFrameTooBig { get; init; }

    // ---------- configurações ----------
    public required string SettingsTitle { get; init; }
    public required string SectionImage { get; init; }
    public required string SectionApp { get; init; }
    public required string Rotation { get; init; }
    public required string RotationNormal { get; init; }
    public required string RotationUpsideDown { get; init; }
    public required string Fit { get; init; }
    public required string FitFill { get; init; }
    public required string FitWhole { get; init; }
    public required string Quality { get; init; }
    public required string QualityMax { get; init; }
    public required string QualityHigh { get; init; }
    public required string QualityMedium { get; init; }
    public required string QualityLow { get; init; }
    public required Func<int, string> QualityCustom { get; init; }
    public required string OnClose { get; init; }
    public required string OnCloseKeepPlaying { get; init; }
    public required string OnCloseStopAndExit { get; init; }
    public required string Autostart { get; init; }
    public required string LanguageLabel { get; init; }
    public required string LanguageSystem { get; init; }
    public required string Back { get; init; }
    public required string Save { get; init; }

    public required string HelpRotation { get; init; }
    public required string HelpFit { get; init; }
    public required string HelpQuality { get; init; }
    public required string HelpOnClose { get; init; }
    public required string HelpAutostart { get; init; }
    public required string HelpLanguage { get; init; }

    // ---------- estado do player (janela e ícone da bandeja) ----------
    public required string Starting { get; init; }
    public required string PlayerStopped { get; init; }
    public required string PlayerExited { get; init; }
    public required string PlayerMissing { get; init; }
    public required string UnknownState { get; init; }
    public required Func<string, string> Playing { get; init; }
    public required string NothingSelected { get; init; }
    public required string AnimationDamaged { get; init; }
    public required string AnimationOpenFailed { get; init; }
    public required string ScreenNotFound { get; init; }
    public required string ScreenUnexpectedReply { get; init; }
    public required string ScreenConnectionLost { get; init; }

    // ---------- erros de USB (o código vai no fim, para quem for investigar) ----------
    public required string UsbTimeout { get; init; }
    public required string UsbDisconnected { get; init; }
    public required string UsbRejected { get; init; }
    public required string UsbAborted { get; init; }
    public required string UsbInUse { get; init; }
    public required string UsbInitFailed { get; init; }
    public required Func<string, string> UsbOther { get; init; }
    public required Func<string, int, string> WithErrorCode { get; init; }

    // ---------- menu do ícone da bandeja ----------
    public required Func<string, string> TrayOpen { get; init; }
    public required string TrayStopAndExit { get; init; }

    public static IReadOnlyList<Texts> All => [Portuguese, English, Spanish];

    /// <summary>Textos do idioma escolhido; <see cref="UiLanguage.System"/> segue o Windows.</summary>
    public static Texts For(UiLanguage language) => For(language, SystemLanguageId());

    /// <param name="systemLanguageId">LANGID do idioma de exibição do Windows.</param>
    public static Texts For(UiLanguage language, ushort systemLanguageId) => language switch
    {
        UiLanguage.Portuguese => Portuguese,
        UiLanguage.English => English,
        UiLanguage.Spanish => Spanish,
        _ => FromSystem(systemLanguageId),
    };

    /// <summary>
    /// Idioma principal do LANGID (os 10 bits de baixo): qualquer variante de português ou de
    /// espanhol serve; o resto cai no inglês, que mais gente entende.
    /// </summary>
    public static Texts FromSystem(ushort languageId) => (languageId & 0x3FF) switch
    {
        LangPortuguese => Portuguese,
        LangSpanish => Spanish,
        _ => English,
    };

    private const int LangPortuguese = 0x16;
    private const int LangSpanish = 0x0A;

    /// <summary>
    /// Pergunta ao Windows, e não ao CultureInfo: o player é publicado com InvariantGlobalization,
    /// onde a cultura atual é sempre a invariante.
    /// </summary>
    private static ushort SystemLanguageId() => GetUserDefaultUILanguage();

    [LibraryImport("kernel32.dll")]
    private static partial ushort GetUserDefaultUILanguage();
}
