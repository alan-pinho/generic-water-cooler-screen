using System.Reflection;
using Gwcd.Core.Ipc;
using Gwcd.Core.Localization;

namespace Gwcd.Tests.Localization;

public sealed class TextsTests
{
    // LANGIDs reais do Windows (idioma principal nos 10 bits de baixo, variante em cima).
    private const ushort PtBr = 0x0416, PtPt = 0x0816, EsEs = 0x0C0A, EsMx = 0x080A, EnUs = 0x0409, DeDe = 0x0407, JaJp = 0x0411;

    public static TheoryData<UiLanguage> Languages => [UiLanguage.Portuguese, UiLanguage.English, UiLanguage.Spanish];

    /// <summary>Cada texto do idioma, já formatado (as funções recebem valores de exemplo).</summary>
    private static IEnumerable<(string Name, string Value)> AllStrings(Texts t)
    {
        foreach (var p in typeof(Texts).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var value = p.GetValue(t);
            switch (value)
            {
                case string s:
                    yield return (p.Name, s);
                    break;
                case Delegate d:
                    var args = d.Method.GetParameters().Select(pi => pi.ParameterType == typeof(int) ? (object)7 : "X").ToArray();
                    yield return (p.Name, (string)d.DynamicInvoke(args)!);
                    break;
            }
        }
    }

    [Theory]
    [InlineData(PtBr, UiLanguage.Portuguese)]
    [InlineData(PtPt, UiLanguage.Portuguese)]
    [InlineData(EsEs, UiLanguage.Spanish)]
    [InlineData(EsMx, UiLanguage.Spanish)]
    [InlineData(EnUs, UiLanguage.English)]
    [InlineData(DeDe, UiLanguage.English)] // idioma sem tradução cai no inglês
    [InlineData(JaJp, UiLanguage.English)]
    public void Automatico_SegueOIdiomaDoWindows(ushort windowsLanguage, UiLanguage expected)
    {
        Assert.Equal(expected, Texts.For(UiLanguage.System, windowsLanguage).Language);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EscolhaExplicita_VenceOIdiomaDoWindows(UiLanguage chosen)
    {
        Assert.Equal(chosen, Texts.For(chosen, PtBr).Language);
        Assert.Equal(chosen, Texts.For(chosen, DeDe).Language);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void NenhumTextoVazio(UiLanguage language)
    {
        var t = Texts.For(language, 0);

        Assert.All(AllStrings(t), s => Assert.False(string.IsNullOrWhiteSpace(s.Value), $"{language}.{s.Name} está vazio"));
    }

    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Spanish)]
    public void Traducao_NaoFicouTextoEmPortugues(UiLanguage language)
    {
        // Pega o esquecimento comum: copiar a linha do português e não traduzir.
        var pt = AllStrings(Texts.Portuguese).ToDictionary(s => s.Name, s => s.Value);
        // Iguais de propósito: nomes próprios, números e o que é igual nos dois idiomas.
        string[] sameOnPurpose =
        [
            nameof(Texts.Language), nameof(Texts.RotationNormal), nameof(Texts.QualityCustom),
            nameof(Texts.Starting), nameof(Texts.Library), nameof(Texts.UnknownState), nameof(Texts.LanguageLabel),
            nameof(Texts.TrayOpen), nameof(Texts.Rotation), nameof(Texts.QualityHigh),
        ];

        var untranslated = AllStrings(Texts.For(language, 0))
            .Where(s => s.Value == pt[s.Name] && !sameOnPurpose.Contains(s.Name))
            .Select(s => s.Name)
            .ToList();

        Assert.Empty(untranslated);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void AjudaDosCamposQueReconvertem_AvisaQueReconverte(UiLanguage language)
    {
        // Reconverter a biblioteca demora; quem lê a ajuda tem de saber antes de salvar.
        var t = Texts.For(language, 0);
        var word = language switch
        {
            UiLanguage.Portuguese => "reconverte",
            UiLanguage.English => "reconverts",
            _ => "vuelve a convertir",
        };

        Assert.Contains(word, t.HelpRotation);
        Assert.Contains(word, t.HelpFit);
        Assert.Contains(word, t.HelpQuality);
        Assert.DoesNotContain(word, t.HelpOnClose);
        Assert.DoesNotContain(word, t.HelpLanguage);
    }

    [Fact]
    public void TitulosDaJanela_SaoDiferentesEOPlayerConheceTodos()
    {
        // O ícone da bandeja acha a janela aberta pelo título; com o idioma trocado depois que o
        // player começou, ele tem de reconhecer o título de qualquer idioma.
        var titles = Texts.All.Select(t => t.WindowTitle).ToList();

        Assert.Equal(titles.Count, titles.Distinct().Count());
        Assert.Equal(titles, PlayerIpc.ManagerWindowTitles);
    }

    [Fact]
    public void All_TemCadaIdiomaUmaVez()
    {
        Assert.Equal([UiLanguage.Portuguese, UiLanguage.English, UiLanguage.Spanish], Texts.All.Select(t => t.Language));
    }
}
