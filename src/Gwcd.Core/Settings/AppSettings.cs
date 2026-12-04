using System.Text.Json;
using System.Text.Json.Serialization;
using Gwcd.Core.Localization;

namespace Gwcd.Core.Settings;

/// <summary>
/// Pastas do aplicativo. Tudo fica em %LOCALAPPDATA%\CoolerLCD:
///   settings.json        configurações (o que tocar, rotação, enquadramento, qualidade...)
///   status.txt           estado do player, escrito por ele e lido pela janela
///   library\{id}\        um item: source.* (original), anim.lcdanim, thumb.png, name.txt
/// </summary>
public sealed class AppPaths(string root)
{
    // A pasta guarda o nome antigo do projeto de propósito: trocar exigiria migrar a biblioteca de
    // quem já usa o app, com o player possivelmente segurando arquivos dela.
    public static AppPaths Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CoolerLCD"));

    public string Root { get; } = root;
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string StatusFile => Path.Combine(Root, "status.txt");
    public string LibraryDir => Path.Combine(Root, "library");

    /// <summary>Pasta de um item. O id vem de arquivo editável, então é validado contra path traversal.</summary>
    public string ItemDir(string id)
    {
        if (!LibraryId.IsValid(id))
            throw new ArgumentException("Id de biblioteca inválido.", nameof(id));
        return Path.Combine(LibraryDir, id);
    }

    public string AnimationFile(string id) => Path.Combine(ItemDir(id), "anim.lcdanim");
}

public static class LibraryId
{
    public static string New() => Guid.NewGuid().ToString("N");

    /// <summary>Só aceita o formato que nós geramos: 32 dígitos hexadecimais minúsculos.</summary>
    public static bool IsValid(string? id) =>
        id is { Length: 32 } && id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}

public enum FitMode
{
    /// <summary>Preenche a tela inteira, cortando o que sobrar (bom para tela redonda).</summary>
    Fill,
    /// <summary>Mostra a imagem inteira, com bordas pretas.</summary>
    Fit,
}

/// <summary>O que acontece quando o usuário fecha a janela no X.</summary>
public enum CloseAction
{
    /// <summary>A tela continua tocando; o app fica no ícone da bandeja.</summary>
    KeepPlaying,
    /// <summary>Para a tela e encerra tudo, inclusive o ícone da bandeja.</summary>
    StopAndExit,
}

public sealed record AppSettings
{
    public const int DefaultJpegQuality = 85;
    public const int MinJpegQuality = 50;
    public const int MaxJpegQuality = 95;

    /// <summary>Item da biblioteca que está tocando, ou null para nenhum.</summary>
    public string? Current { get; init; }

    /// <summary>Rotação em graus, no sentido horário: 0, 90, 180 ou 270.</summary>
    public int Rotation { get; init; }

    public FitMode Fit { get; init; } = FitMode.Fill;

    /// <summary>
    /// Qualidade JPEG dos quadros mandados para a tela. Mais alta fica mais nítida, mas cada
    /// quadro é maior (mais tempo de USB por quadro).
    /// </summary>
    public int JpegQuality { get; init; } = DefaultJpegQuality;

    public CloseAction OnClose { get; init; } = CloseAction.KeepPlaying;

    /// <summary>Idioma da janela e do player; o padrão segue o Windows.</summary>
    public UiLanguage Language { get; init; } = UiLanguage.System;

    public static readonly AppSettings Empty = new();

    public AppSettings Normalized() => this with
    {
        Current = LibraryId.IsValid(Current) ? Current : null,
        Rotation = Rotation is 90 or 180 or 270 ? Rotation : 0,
        Fit = Enum.IsDefined(Fit) ? Fit : FitMode.Fill,
        JpegQuality = JpegQuality is >= MinJpegQuality and <= MaxJpegQuality ? JpegQuality : DefaultJpegQuality,
        OnClose = Enum.IsDefined(OnClose) ? OnClose : CloseAction.KeepPlaying,
        Language = Enum.IsDefined(Language) ? Language : UiLanguage.System,
    };

    /// <summary>
    /// True quando a mudança afeta os quadros já convertidos (eles ficam com rotação,
    /// enquadramento e qualidade "gravados") e a biblioteca precisa ser reconvertida.
    /// </summary>
    public bool ChangesConversion(AppSettings other) =>
        Rotation != other.Rotation || Fit != other.Fit || JpegQuality != other.JpegQuality;

    /// <summary>Lê as configurações. Arquivo ausente ou corrompido vira o padrão, nunca exceção.</summary>
    public static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
                return Empty;
            var json = File.ReadAllBytes(path);
            return (JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings) ?? Empty).Normalized();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return Empty;
        }
    }

    /// <summary>Grava de forma atômica, para o player nunca ler um arquivo pela metade.</summary>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(Normalized(), SettingsJsonContext.Default.AppSettings));
        File.Move(tmp, path, overwrite: true);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;
