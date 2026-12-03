using CoolerLcd.Core.Settings;
using CoolerLcd.Manager.Services;
using CoolerLcd.Tests.Fakes;
using Microsoft.Win32;

namespace CoolerLcd.Tests.Services;

/// <summary>
/// Usa uma chave descartável em HKCU\Software\GWCD.Tests, nunca a Run de verdade: o teste não pode
/// mexer no que inicia com o Windows de quem roda a suíte.
/// </summary>
public sealed class PlayerControlAutostartTests : IDisposable
{
    private const string TestsRoot = @"Software\GWCD.Tests";
    private readonly string _runKey = $@"{TestsRoot}\{Guid.NewGuid():N}";
    private readonly TempDir _dir = new();
    private readonly PlayerControl _control;

    public PlayerControlAutostartTests() => _control = new PlayerControl(new AppPaths(_dir.Path), _runKey);

    private RegistryKey RunKey() => Registry.CurrentUser.CreateSubKey(_runKey);

    private object? Value(string name)
    {
        using var key = RunKey();
        return key.GetValue(name);
    }

    [Fact]
    public void Ligar_GravaEntradaGwcdApontandoParaOPlayerNovo()
    {
        _control.StartsWithWindows = true;

        Assert.Equal($"\"{PlayerControl.PlayerExe}\"", Value(PlayerControl.RunValue));
        Assert.EndsWith("GWCDPlayer.exe\"", (string)Value(PlayerControl.RunValue)!);
    }

    [Fact]
    public void Migrar_EntradaAntiga_TrocaPelaNovaEMantemLigado()
    {
        // Quem instalou a versão chamada CoolerLCD tem esta entrada, que aponta para um executável
        // que a instalação nova não tem mais: sem migrar, o player deixaria de subir com o Windows.
        using (var key = RunKey())
            key.SetValue(PlayerControl.LegacyRunValue, @"""C:\Programs\CoolerLCD\CoolerLcdPlayer.exe""");

        _control.MigrateLegacyAutostart();

        Assert.Null(Value(PlayerControl.LegacyRunValue));
        Assert.Equal($"\"{PlayerControl.PlayerExe}\"", Value(PlayerControl.RunValue));
        Assert.True(_control.StartsWithWindows);
    }

    [Fact]
    public void Migrar_SemEntradaAntiga_NaoLigaSozinho()
    {
        // Quem desligou a inicialização automática não pode tê-la religada pela migração.
        _control.MigrateLegacyAutostart();

        Assert.Null(Value(PlayerControl.RunValue));
        Assert.False(_control.StartsWithWindows);
    }

    [Fact]
    public void Desligar_ApagaTambemAEntradaAntiga()
    {
        using (var key = RunKey())
            key.SetValue(PlayerControl.LegacyRunValue, "antigo");

        _control.StartsWithWindows = false;

        Assert.Null(Value(PlayerControl.LegacyRunValue));
        Assert.Null(Value(PlayerControl.RunValue));
        Assert.False(_control.StartsWithWindows);
    }

    [Fact]
    public void EntradaAntigaSozinha_ContaComoLigado()
    {
        // Antes da migração rodar, a caixa "Tocar ao ligar o PC" tem que refletir a escolha antiga.
        using (var key = RunKey())
            key.SetValue(PlayerControl.LegacyRunValue, "antigo");

        Assert.True(_control.StartsWithWindows);
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_runKey, throwOnMissingSubKey: false);
        using (var root = Registry.CurrentUser.OpenSubKey(TestsRoot, writable: true))
            if (root is { SubKeyCount: 0, ValueCount: 0 })
                Registry.CurrentUser.DeleteSubKey(TestsRoot, throwOnMissingSubKey: false);
        _dir.Dispose();
    }
}
