namespace CoolerLcd.Core.Player;

/// <summary>Textos do ícone do player na Área de Notificação.</summary>
public static class TrayText
{
    /// <summary>O Windows corta a dica do ícone em 127 caracteres (szTip tem 128, com o nulo).</summary>
    public const int MaxTooltipLength = 127;

    public const string AppName = "CoolerLCD";

    /// <summary>Dica mostrada ao passar o mouse: nome do app e o estado atual do player.</summary>
    public static string Tooltip(PlayerStatus? status)
    {
        var message = status?.Message.ReplaceLineEndings(" ").Trim();
        var text = string.IsNullOrEmpty(message) ? AppName : $"{AppName}: {message}";
        return text.Length <= MaxTooltipLength ? text : string.Concat(text.AsSpan(0, MaxTooltipLength - 1), "…");
    }
}
