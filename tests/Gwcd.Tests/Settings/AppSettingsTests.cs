using Gwcd.Core.Localization;
using Gwcd.Core.Settings;
using Gwcd.Tests.Fakes;

namespace Gwcd.Tests.Settings;

public sealed class AppSettingsTests : IDisposable
{
    private readonly TempDir _dir = new();
    private string SettingsFile => _dir.File("settings.json");

    [Fact]
    public void Load_ArquivoAusente_UsaPadrao() =>
        Assert.Equal(AppSettings.Empty, AppSettings.Load(SettingsFile));

    [Fact]
    public void Load_JsonCorrompido_UsaPadraoSemLancar()
    {
        // O player lê isto sozinho na inicialização do Windows; não pode morrer por um arquivo ruim.
        File.WriteAllText(SettingsFile, "{ \"current\": ");

        Assert.Equal(AppSettings.Empty, AppSettings.Load(SettingsFile));
    }

    [Fact]
    public void SalvarECarregar_PreservaOsValores()
    {
        var id = LibraryId.New();
        new AppSettings { Current = id, Rotation = 270, Fit = FitMode.Fit }.Save(SettingsFile);

        var loaded = AppSettings.Load(SettingsFile);

        Assert.Equal(new AppSettings { Current = id, Rotation = 270, Fit = FitMode.Fit }, loaded);
    }

    [Theory]
    [InlineData(@"..\..\..\Windows\System32")]
    [InlineData("C:\\")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF")] // maiúsculas: não é o formato que geramos
    public void Load_CurrentQueNaoEIdDaBiblioteca_EIgnorado(string current)
    {
        // settings.json é editável à mão; o id vira caminho de arquivo, então tem de ser validado.
        File.WriteAllText(SettingsFile, $"{{ \"current\": {System.Text.Json.JsonSerializer.Serialize(current)} }}");

        Assert.Null(AppSettings.Load(SettingsFile).Current);
    }

    [Fact]
    public void SalvarECarregar_PreservaQualidadeEAcaoAoFechar()
    {
        var settings = new AppSettings { JpegQuality = 60, OnClose = CloseAction.StopAndExit, Language = UiLanguage.Spanish };
        settings.Save(SettingsFile);

        Assert.Equal(settings, AppSettings.Load(SettingsFile));
    }

    [Fact]
    public void Load_ArquivoDeVersaoAnterior_UsaPadraoNasOpcoesNovas()
    {
        // settings.json gravado antes de existir a janela de configurações.
        File.WriteAllText(SettingsFile, "{ \"rotation\": 90, \"fit\": \"Fit\" }");

        var loaded = AppSettings.Load(SettingsFile);

        Assert.Equal(90, loaded.Rotation);
        Assert.Equal(AppSettings.DefaultJpegQuality, loaded.JpegQuality);
        Assert.Equal(CloseAction.KeepPlaying, loaded.OnClose);
        Assert.Equal(UiLanguage.System, loaded.Language); // segue o Windows
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(100)]
    [InlineData(-5)]
    public void Load_QualidadeForaDaFaixa_VoltaAoPadrao(int quality)
    {
        File.WriteAllText(SettingsFile, $"{{ \"jpegQuality\": {quality} }}");

        Assert.Equal(AppSettings.DefaultJpegQuality, AppSettings.Load(SettingsFile).JpegQuality);
    }

    [Fact]
    public void ChangesConversion_SoRotacaoEnquadramentoEQualidade()
    {
        // Só essas mudam os quadros já convertidos; trocar o resto não pode reconverter a biblioteca.
        var s = new AppSettings();

        Assert.True(s.ChangesConversion(s with { Rotation = 90 }));
        Assert.True(s.ChangesConversion(s with { Fit = FitMode.Fit }));
        Assert.True(s.ChangesConversion(s with { JpegQuality = 60 }));
        Assert.False(s.ChangesConversion(s with { OnClose = CloseAction.StopAndExit }));
        Assert.False(s.ChangesConversion(s with { Current = LibraryId.New() }));
        Assert.False(s.ChangesConversion(s with { Language = UiLanguage.English }));
    }

    [Fact]
    public void Load_RotacaoForaDeMultiplosDe90_ViraZero()
    {
        File.WriteAllText(SettingsFile, "{ \"rotation\": 45 }");

        Assert.Equal(0, AppSettings.Load(SettingsFile).Rotation);
    }

    [Fact]
    public void ItemDir_IdComPathTraversal_Recusa() =>
        Assert.Throws<ArgumentException>(() => new AppPaths(_dir.Path).ItemDir(@"..\fora"));

    public void Dispose() => _dir.Dispose();
}
