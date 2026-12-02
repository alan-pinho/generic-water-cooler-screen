using CoolerLcd.Core.Settings;
using CoolerLcd.Tests.Fakes;

namespace CoolerLcd.Tests.Settings;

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
