using Gwcd.Core.Localization;
using Gwcd.Core.Settings;
using Gwcd.Manager.Imaging;
using Gwcd.Manager.Ui;

namespace Gwcd.Tests.Ui;

public sealed class SettingsPageTests
{
    private static readonly AppSettings Sample = new()
    {
        Current = LibraryId.New(), Rotation = 180, Fit = FitMode.Fit, JpegQuality = 60,
        OnClose = CloseAction.StopAndExit, Language = UiLanguage.Spanish,
    };

    private static SettingsPage Page(AppSettings settings, bool startsWithWindows = false, Texts? texts = null) =>
        new(settings, startsWithWindows, texts ?? Texts.Portuguese);

    [Fact]
    public void AbrirESalvarSemMexer_DevolveAsMesmasConfiguracoes()
    {
        // Se algum campo voltasse ao padrão ao abrir a página, "Salvar" reconverteria a biblioteca
        // inteira (ou trocaria o idioma, ou a ação ao fechar) sem o usuário ter pedido.
        using var page = Page(Sample, startsWithWindows: true);

        Assert.Equal(Sample, page.Result);
        Assert.True(page.StartsWithWindows);
        Assert.False(page.Result.ChangesConversion(Sample));
    }

    [Theory]
    [InlineData(UiLanguage.System)]
    [InlineData(UiLanguage.Portuguese)]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Spanish)]
    public void Idioma_AbreSelecionadoEVoltaIgual(UiLanguage language)
    {
        using var page = Page(Sample with { Language = language });

        Assert.Equal(language, page.Result.Language);
    }

    [Fact]
    public void ListaDeIdiomas_AutomaticoPrimeiroDepoisCadaUmNoProprioIdioma()
    {
        // Quem caiu num idioma que não lê precisa achar o seu pelo nome escrito nele mesmo.
        using var page = Page(Sample, texts: Texts.English);

        var items = page.LanguageBox.Items.Cast<string>().ToList();

        Assert.Equal(Texts.English.LanguageSystem, items[0]);
        Assert.Equal(["Português", "English", "Español"], items.Skip(1));
    }

    [Fact]
    public void QualidadeEditadaAMao_AparecePersonalizadaENaoEPerdida()
    {
        var custom = Sample with { JpegQuality = 70 }; // não é um dos valores da lista
        using var page = Page(custom);

        Assert.Contains("70", page.QualityBox.SelectedItem as string);
        Assert.Equal(70, page.Result.JpegQuality);
    }

    [Fact]
    public void TrocarOpcoes_ApareceNoResultadoEPreservaOQueEstaTocando()
    {
        using var page = Page(Sample);

        page.RotationBox.SelectedIndex = Array.IndexOf(SettingsPage.Rotations, 90);
        page.QualityBox.SelectedIndex = Array.IndexOf(SettingsPage.Qualities, AppSettings.MaxJpegQuality);
        page.CloseBox.SelectedIndex = Array.IndexOf(SettingsPage.CloseActions, CloseAction.KeepPlaying);
        page.LanguageBox.SelectedIndex = Array.IndexOf(SettingsPage.Languages, UiLanguage.English);
        page.AutostartBox.Checked = true;

        var result = page.Result;
        Assert.Equal(90, result.Rotation);
        Assert.Equal(AppSettings.MaxJpegQuality, result.JpegQuality);
        Assert.Equal(CloseAction.KeepPlaying, result.OnClose);
        Assert.Equal(UiLanguage.English, result.Language);
        Assert.Equal(Sample.Current, result.Current);
        Assert.Equal(Sample.Fit, result.Fit);
        Assert.True(page.StartsWithWindows);
    }

    [Fact]
    public void OpcoesDeQualidade_FicamDentroDaFaixaAceita()
    {
        // Uma opção fora da faixa seria trocada pelo padrão ao carregar, e a escolha "não pegaria".
        Assert.All(SettingsPage.Qualities, q =>
            Assert.InRange(q, AppSettings.MinJpegQuality, AppSettings.MaxJpegQuality));
    }

    [Fact]
    public void QualidadeEscolhida_ChegaNaConversao()
    {
        Assert.Equal(60, ImportOptions.From(new AppSettings { JpegQuality = 60 }).Quality);
    }

    [Fact]
    public void BotoesSalvarEVoltar_AvisamAJanelaPrincipal()
    {
        using var page = Page(Sample);
        var events = new List<string>();
        page.Saved += (_, _) => events.Add("salvar");
        page.BackRequested += (_, _) => events.Add("voltar");

        Button(page, Texts.Portuguese.Save).PerformClick();
        Button(page, Texts.Portuguese.Back).PerformClick();

        Assert.Equal(["salvar", "voltar"], events);
    }

    public static TheoryData<UiLanguage> Languages => [UiLanguage.Portuguese, UiLanguage.English, UiLanguage.Spanish];

    [Theory]
    [MemberData(nameof(Languages))]
    public void CadaCampo_TemExplicacaoPropriaNoIdiomaDaPagina(UiLanguage language)
    {
        var t = Texts.For(language, 0);
        using var page = Page(Sample, texts: t);
        Control[] fields = [page.RotationBox, page.FitBox, page.QualityBox, page.LanguageBox, page.CloseBox, page.AutostartBox];

        Assert.Equal(fields.ToHashSet(), page.FieldsWithHelp.ToHashSet());
        string[] expected = [t.HelpRotation, t.HelpFit, t.HelpQuality, t.HelpLanguage, t.HelpOnClose, t.HelpAutostart];
        for (var i = 0; i < fields.Length; i++)
        {
            page.ShowHelp(fields[i]);
            Assert.Equal(expected[i], page.HelpText);
            Assert.False(string.IsNullOrWhiteSpace(page.HelpTitle));
        }
    }

    [Fact]
    public void AoAbrir_AAjudaJaMostraOPrimeiroCampo()
    {
        using var page = Page(Sample);

        Assert.Equal(Texts.Portuguese.Rotation, page.HelpTitle);
    }

    [Fact]
    public void TextosDaPagina_VemDoIdiomaEscolhido()
    {
        using var page = Page(Sample, texts: Texts.Spanish);

        var buttons = Descendants(page).OfType<Button>().Select(b => b.Text).ToList();

        Assert.Contains(Texts.Spanish.Save, buttons);
        Assert.Contains(Texts.Spanish.Back, buttons);
        Assert.Contains(Texts.Spanish.FitFill, page.FitBox.Items.Cast<string>());
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void OpcoesDasListas_CabemNaCaixaSemCortar(UiLanguage language)
    {
        // Bug real: em espanhol "Seguir reproduciendo (queda en el icono de la bandeja)" saía cortado.
        using var page = Page(Sample with { JpegQuality = 70 }, texts: Texts.For(language, 0)); // inclui "Personalizada"
        var usable = SettingsPage.FieldWidth - SystemInformation.VerticalScrollBarWidth - 8; // seta e bordas

        var tooWide = page.Combos
            .SelectMany(c => c.Items.Cast<string>().Select(item => (item, width: TextRenderer.MeasureText(item, c.Font).Width)))
            .Where(x => x.width > usable)
            .Select(x => $"{x.item} ({x.width}px > {usable}px)")
            .ToList();

        Assert.Empty(tooWide);
    }

    private static Button Button(Control root, string text) =>
        Descendants(root).OfType<Button>().Single(b => b.Text == text);

    private static IEnumerable<Control> Descendants(Control c) =>
        c.Controls.Cast<Control>().SelectMany(child => Descendants(child).Prepend(child));
}
