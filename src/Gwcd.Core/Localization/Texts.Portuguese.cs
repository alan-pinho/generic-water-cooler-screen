namespace Gwcd.Core.Localization;

public sealed partial class Texts
{
    public static readonly Texts Portuguese = new()
    {
        Language = UiLanguage.Portuguese,
        NativeName = "Português",

        WindowTitle = "GWCD – tela do water cooler",
        Subtitle = "Animações para a tela do water cooler",
        SettingsButton = "⚙  Configurações",
        NowOnScreen = "NA TELA AGORA",
        NothingPlaying = "Nada tocando.\nEscolha um GIF ao lado.",
        StopAnimation = "■  Parar animação",
        Library = "BIBLIOTECA",
        LibraryHint = "Clique para mostrar na tela  •  Arraste GIFs para cá  •  × remove",
        AddGif = "Adicionar GIF",
        AddGifButton = "+  Adicionar GIF",
        MenuShowOnScreen = "Mostrar na tela",
        MenuRemove = "Remover da biblioteca",
        PickFilesTitle = "Escolha GIFs ou imagens para a tela",
        PickFilesFilter = "Animações e imagens|*.gif;*.png;*.jpg;*.jpeg;*.bmp|Todos os arquivos|*.*",
        NoSupportedFiles = "Nenhum arquivo suportado. Use GIF, PNG, JPG ou BMP.",
        Converting = file => $"Convertendo {file}…",
        SomeFilesFailed = "Alguns arquivos não puderam ser adicionados:",
        ConfirmRemove = name => $"Remover \"{name}\" da biblioteca?",
        Removing = name => $"Removendo {name}…",
        ApplyingSettings = (i, n, name) => $"Aplicando configurações ({i}/{n}) {name}…",

        ImportTooManyFrames = (count, max) => $"A animação tem {count} quadros; o limite é {max}.",
        ImportUnsupported = formats => $"Formato não suportado. Use: {formats}.",
        ImportCorrupt = "O arquivo não é uma imagem válida ou está corrompido.",
        ImportNotFound = "Arquivo não encontrado.",
        ImportTooLarge = (w, h) => $"Imagem grande demais ({w}x{h}).",
        ImportFrameTooBig = "Um quadro ficou grande demais mesmo com compressão máxima.",

        SettingsTitle = "Configurações",
        SectionImage = "IMAGEM NA TELA",
        SectionApp = "APLICATIVO",
        Rotation = "Rotação",
        RotationNormal = "0° (normal)",
        RotationUpsideDown = "180° (de cabeça para baixo)",
        Fit = "Enquadramento",
        FitFill = "Preencher a tela (corta as bordas)",
        FitWhole = "Mostrar inteira (bordas pretas)",
        Quality = "Qualidade da imagem",
        QualityMax = "Máxima (mais nítida, quadros maiores)",
        QualityHigh = "Alta (padrão)",
        QualityMedium = "Média",
        QualityLow = "Econômica (quadros menores)",
        QualityCustom = q => $"Personalizada ({q})",
        OnClose = "Ao fechar a janela",
        OnCloseKeepPlaying = "Continuar tocando (fica no ícone da bandeja)",
        OnCloseStopAndExit = "Parar a tela e sair",
        Autostart = "Tocar automaticamente ao ligar o PC",
        LanguageLabel = "Idioma",
        LanguageSystem = "Automático (idioma do Windows)",
        Back = "←  Voltar",
        Save = "Salvar",

        HelpRotation =
            "Gira a imagem antes de mandar para a tela. Use quando o water cooler está montado de lado " +
            "ou de cabeça para baixo e a animação aparece torta.\n\n" +
            "0° é a posição de fábrica. Mudar reconverte todos os GIFs da biblioteca.",
        HelpFit =
            "Preencher a tela: a animação ocupa a tela toda e o que passar das bordas é cortado. Como " +
            "a tela é redonda, é o que fica melhor na maioria dos GIFs.\n\n" +
            "Mostrar inteira: a animação aparece completa, com faixas pretas onde sobrar espaço. Use " +
            "quando houver texto ou detalhes perto das bordas.\n\n" +
            "Mudar reconverte todos os GIFs da biblioteca.",
        HelpQuality =
            "Compressão de cada quadro enviado à tela. Mais alta fica mais nítida (menos borrões em " +
            "degradês e textos), mas cada quadro fica maior e leva mais tempo para chegar à tela.\n\n" +
            "Alta (padrão) é um bom equilíbrio. Mudar reconverte todos os GIFs da biblioteca.",
        HelpOnClose =
            "Continuar tocando: o X fecha só esta janela. A animação segue na tela e o GWCD fica no " +
            "ícone da bandeja, perto do relógio, usando pouca memória. Clique no ícone para voltar.\n\n" +
            "Parar a tela e sair: o X encerra tudo e a tela para de ser atualizada.",
        HelpAutostart =
            "Quando você entra no Windows, o GWCD começa em segundo plano e já toca a última " +
            "animação escolhida, sem abrir esta janela.",
        HelpLanguage =
            "Idioma da janela, do ícone da bandeja e das mensagens.\n\n" +
            "Automático segue o idioma do Windows; se ele não for português nem espanhol, o GWCD " +
            "aparece em inglês.",

        Starting = "Iniciando…",
        PlayerStopped = "Player parado",
        PlayerExited = "Player encerrado",
        PlayerMissing = "GWCDPlayer.exe não encontrado",
        UnknownState = "Estado desconhecido",
        Playing = size => $"Tocando na tela {size}",
        NothingSelected = "Nenhuma animação selecionada",
        AnimationDamaged = "O arquivo da animação está danificado. Remova o GIF e adicione de novo.",
        AnimationOpenFailed = "Não foi possível abrir a animação. Escolha o GIF de novo na biblioteca.",
        ScreenNotFound = "Tela não encontrada. Confira se o cabo USB dela está conectado.",
        ScreenUnexpectedReply = "A tela respondeu de forma inesperada. Reconectando…",
        ScreenConnectionLost = "A conexão com a tela caiu. Reconectando…",

        UsbTimeout = "A tela parou de responder. Desconecte e reconecte o cabo USB dela para religá-la.",
        UsbDisconnected = "A tela foi desconectada. Esperando ela voltar…",
        UsbRejected = "A tela recusou o comando. Tentando de novo…",
        UsbAborted = "A comunicação com a tela foi interrompida. Tentando de novo…",
        UsbInUse = "A tela está em uso por outro programa (feche o WebBrowserV22Port2020).",
        UsbInitFailed = "O Windows não conseguiu iniciar a comunicação com a tela. Desconecte e reconecte o cabo USB dela.",
        UsbOther = detail => $"Falha na comunicação USB com a tela: {detail}.",
        WithErrorCode = (text, code) => $"{text} (erro {code})",

        TrayOpen = app => $"Abrir {app}",
        TrayStopAndExit = "Parar a tela e sair",
    };
}
