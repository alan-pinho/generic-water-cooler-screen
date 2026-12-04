using Gwcd.Core.Settings;
using Gwcd.Manager.Imaging;
using Gwcd.Manager.Ui;

namespace Gwcd.Tests.Ui;

public sealed class SettingsPageTests
{
    private static readonly AppSettings Sample = new()
    {
        Current = LibraryId.New(), Rotation = 180, Fit = FitMode.Fit, JpegQuality = 60,
        OnClose = CloseAction.StopAndExit,
    };

    [Fact]
    public void AbrirESalvarSemMexer_DevolveAsMesmasConfiguracoes()
    {
        // Se algum campo voltasse ao padrão ao abrir a página, "Salvar" reconverteria a biblioteca
        // inteira (ou trocaria a ação ao fechar) sem o usuário ter pedido.
        using var page = new SettingsPage(Sample, startsWithWindows: true);

        Assert.Equal(Sample, page.Result);
        Assert.True(page.StartsWithWindows);
        Assert.False(page.Result.ChangesConversion(Sample));
    }

    [Fact]
    public void QualidadeEditadaAMao_AparecePersonalizadaENaoEPerdida()
    {
        var custom = Sample with { JpegQuality = 70 }; // não é um dos valores da lista
        using var page = new SettingsPage(custom, startsWithWindows: false);

        Assert.Contains("70", page.QualityBox.SelectedItem as string);
        Assert.Equal(70, page.Result.JpegQuality);
    }

    [Fact]
    public void TrocarOpcoes_ApareceNoResultadoEPreservaOQueEstaTocando()
    {
        using var page = new SettingsPage(Sample, startsWithWindows: false);

        page.RotationBox.SelectedIndex = Array.FindIndex(SettingsPage.Rotations, r => r.Degrees == 90);
        page.QualityBox.SelectedIndex = Array.FindIndex(SettingsPage.Qualities, q => q.Quality == AppSettings.MaxJpegQuality);
        page.CloseBox.SelectedIndex = Array.FindIndex(SettingsPage.CloseActions, c => c.Action == CloseAction.KeepPlaying);
        page.AutostartBox.Checked = true;

        var result = page.Result;
        Assert.Equal(90, result.Rotation);
        Assert.Equal(AppSettings.MaxJpegQuality, result.JpegQuality);
        Assert.Equal(CloseAction.KeepPlaying, result.OnClose);
        Assert.Equal(Sample.Current, result.Current);
        Assert.Equal(Sample.Fit, result.Fit);
        Assert.True(page.StartsWithWindows);
    }

    [Fact]
    public void OpcoesDeQualidade_FicamDentroDaFaixaAceita()
    {
        // Uma opção fora da faixa seria trocada pelo padrão ao carregar, e a escolha "não pegaria".
        Assert.All(SettingsPage.Qualities, q =>
            Assert.InRange(q.Quality, AppSettings.MinJpegQuality, AppSettings.MaxJpegQuality));
    }

    [Fact]
    public void QualidadeEscolhida_ChegaNaConversao()
    {
        Assert.Equal(60, ImportOptions.From(new AppSettings { JpegQuality = 60 }).Quality);
    }

    [Fact]
    public void BotoesSalvarEVoltar_AvisamAJanelaPrincipal()
    {
        using var page = new SettingsPage(Sample, startsWithWindows: false);
        var events = new List<string>();
        page.Saved += (_, _) => events.Add("salvar");
        page.BackRequested += (_, _) => events.Add("voltar");

        Button(page, "Salvar").PerformClick();
        Button(page, "←  Voltar").PerformClick();

        Assert.Equal(["salvar", "voltar"], events);
    }

    [Fact]
    public void CadaCampo_TemExplicacaoPropria()
    {
        using var page = new SettingsPage(Sample, startsWithWindows: false);
        Control[] fields = [page.RotationBox, page.FitBox, page.QualityBox, page.CloseBox, page.AutostartBox];

        Assert.Equal(fields.ToHashSet(), page.FieldsWithHelp.ToHashSet());
        var texts = fields.Select(f =>
        {
            page.ShowHelp(f);
            Assert.False(string.IsNullOrWhiteSpace(page.HelpTitle));
            Assert.False(string.IsNullOrWhiteSpace(page.HelpText));
            return page.HelpText;
        }).ToList();
        Assert.Equal(texts.Count, texts.Distinct().Count());
    }

    [Fact]
    public void AoAbrir_AAjudaJaMostraOPrimeiroCampo()
    {
        using var page = new SettingsPage(Sample, startsWithWindows: false);

        Assert.Equal(SettingsPage.Help.RotationTitle, page.HelpTitle);
    }

    [Fact]
    public void AjudaDosCamposQueReconvertem_AvisaQueReconverte()
    {
        // Reconverter a biblioteca demora; quem lê a ajuda tem de saber antes de salvar.
        Assert.Contains("reconverte", SettingsPage.Help.Rotation);
        Assert.Contains("reconverte", SettingsPage.Help.Fit);
        Assert.Contains("reconverte", SettingsPage.Help.Quality);
        Assert.DoesNotContain("reconverte", SettingsPage.Help.Close);
        Assert.DoesNotContain("reconverte", SettingsPage.Help.Autostart);
    }

    private static Button Button(Control root, string text) =>
        Descendants(root).OfType<Button>().Single(b => b.Text == text);

    private static IEnumerable<Control> Descendants(Control c) =>
        c.Controls.Cast<Control>().SelectMany(child => Descendants(child).Prepend(child));
}
