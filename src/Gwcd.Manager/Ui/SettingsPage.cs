using Gwcd.Core.Settings;
using static Gwcd.Manager.Ui.Widgets;

namespace Gwcd.Manager.Ui;

/// <summary>
/// Página de configurações, mostrada no lugar da biblioteca dentro da janela principal. Só edita
/// uma cópia: quem grava e aplica (reconverter a biblioteca, mexer no início automático) é a janela
/// principal, e só quando o usuário clica em Salvar.
/// </summary>
internal sealed class SettingsPage : UserControl
{
    internal static readonly (string Label, int Degrees)[] Rotations =
        [("0° (normal)", 0), ("90°", 90), ("180° (de cabeça para baixo)", 180), ("270°", 270)];

    internal static readonly (string Label, FitMode Mode)[] Fits =
        [("Preencher a tela (corta as bordas)", FitMode.Fill), ("Mostrar inteira (bordas pretas)", FitMode.Fit)];

    internal static readonly (string Label, int Quality)[] Qualities =
    [
        ("Máxima (mais nítida, quadros maiores)", AppSettings.MaxJpegQuality),
        ("Alta (padrão)", AppSettings.DefaultJpegQuality),
        ("Média", 75),
        ("Econômica (quadros menores)", 60),
    ];

    internal static readonly (string Label, CloseAction Action)[] CloseActions =
    [
        ("Continuar tocando (fica no ícone da bandeja)", CloseAction.KeepPlaying),
        ("Parar a tela e sair", CloseAction.StopAndExit),
    ];

    private const int FieldWidth = 340;
    private const int HelpMaxWidth = 440;

    /// <summary>Explicação de cada campo, mostrada à direita quando ele é selecionado.</summary>
    internal static class Help
    {
        public const string RotationTitle = "Rotação";
        public const string Rotation =
            "Gira a imagem antes de mandar para a tela. Use quando o water cooler está montado de lado " +
            "ou de cabeça para baixo e a animação aparece torta.\n\n" +
            "0° é a posição de fábrica. Mudar reconverte todos os GIFs da biblioteca.";

        public const string FitTitle = "Enquadramento";
        public const string Fit =
            "Preencher a tela: a animação ocupa a tela toda e o que passar das bordas é cortado. Como " +
            "a tela é redonda, é o que fica melhor na maioria dos GIFs.\n\n" +
            "Mostrar inteira: a animação aparece completa, com faixas pretas onde sobrar espaço. Use " +
            "quando houver texto ou detalhes perto das bordas.\n\n" +
            "Mudar reconverte todos os GIFs da biblioteca.";

        public const string QualityTitle = "Qualidade da imagem";
        public const string Quality =
            "Compressão de cada quadro enviado à tela. Mais alta fica mais nítida (menos borrões em " +
            "degradês e textos), mas cada quadro fica maior e leva mais tempo para chegar à tela.\n\n" +
            "Alta (padrão) é um bom equilíbrio. Mudar reconverte todos os GIFs da biblioteca.";

        public const string CloseTitle = "Ao fechar a janela";
        public const string Close =
            "Continuar tocando: o X fecha só esta janela. A animação segue na tela e o GWCD fica no " +
            "ícone da bandeja, perto do relógio, usando pouca memória. Clique no ícone para voltar.\n\n" +
            "Parar a tela e sair: o X encerra tudo e a tela para de ser atualizada.";

        public const string AutostartTitle = "Tocar ao ligar o PC";
        public const string Autostart =
            "Quando você entra no Windows, o GWCD começa em segundo plano e já toca a última " +
            "animação escolhida, sem abrir esta janela.";
    }

    private readonly AppSettings _original;
    private readonly List<int> _qualityValues;

    private readonly Panel _helpArea = new() { Dock = DockStyle.Fill, BackColor = Theme.Background };
    private readonly Panel _helpBox = new() { BackColor = Theme.Panel };
    private readonly Label _helpTitle = new() { AutoSize = true, Font = Theme.Font(10.5f, FontStyle.Bold), ForeColor = Theme.Accent };
    private readonly Label _helpText = new() { AutoSize = true, ForeColor = Theme.Text };
    private readonly Dictionary<Control, (string Title, string Text, Control Anchor)> _help = [];
    private Control? _helpFor;

    internal ComboBox RotationBox { get; } = new();
    internal ComboBox FitBox { get; } = new();
    internal ComboBox QualityBox { get; } = new();
    internal ComboBox CloseBox { get; } = new();
    internal CheckBox AutostartBox { get; } = new();

    /// <summary>Usuário clicou em Salvar: ler <see cref="Result"/> e <see cref="StartsWithWindows"/>.</summary>
    public event EventHandler? Saved;

    /// <summary>Usuário clicou em Voltar (ou Esc): voltar à biblioteca sem aplicar nada.</summary>
    public event EventHandler? BackRequested;

    public SettingsPage(AppSettings settings, bool startsWithWindows)
    {
        _original = settings.Normalized();

        // Valor editado à mão no settings.json que não está na lista: aparece como opção própria,
        // para salvar sem mexer em nada não trocar a qualidade (e reconverter tudo) sem querer.
        var qualities = Qualities.ToList();
        if (!qualities.Exists(q => q.Quality == _original.JpegQuality))
            qualities.Add(($"Personalizada ({_original.JpegQuality})", _original.JpegQuality));
        _qualityValues = qualities.ConvertAll(q => q.Quality);

        Dock = DockStyle.Fill;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);

        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = FieldWidth + 28 + 28 + SystemInformation.VerticalScrollBarWidth,
            FlowDirection = FlowDirection.TopDown, WrapContents = false,
            AutoScroll = true, Padding = new Padding(28, 20, 28, 20),
        };

        body.Controls.Add(new Label
        {
            Text = "Configurações", Font = Theme.Font(14, FontStyle.Bold), ForeColor = Theme.Text,
            AutoSize = true, Margin = new Padding(0, 0, 0, 16),
        });
        body.Controls.Add(SectionLabel("IMAGEM NA TELA"));
        var rotationLabel = FieldLabel("Rotação");
        body.Controls.Add(rotationLabel);
        StyleCombo(RotationBox, Rotations.Select(r => r.Label), FieldWidth);
        body.Controls.Add(RotationBox);
        var fitLabel = FieldLabel("Enquadramento");
        body.Controls.Add(fitLabel);
        StyleCombo(FitBox, Fits.Select(f => f.Label), FieldWidth);
        body.Controls.Add(FitBox);
        var qualityLabel = FieldLabel("Qualidade da imagem");
        body.Controls.Add(qualityLabel);
        StyleCombo(QualityBox, qualities.Select(q => q.Label), FieldWidth);
        body.Controls.Add(QualityBox);
        body.Controls.Add(HintLabel(
            "Mudar rotação, enquadramento ou qualidade reconverte todos os GIFs da biblioteca.", FieldWidth));

        body.Controls.Add(SectionLabel("APLICATIVO", top: 22));
        var closeLabel = FieldLabel("Ao fechar a janela");
        body.Controls.Add(closeLabel);
        StyleCombo(CloseBox, CloseActions.Select(c => c.Label), FieldWidth);
        body.Controls.Add(CloseBox);
        AutostartBox.Text = "Tocar automaticamente ao ligar o PC";
        AutostartBox.AutoSize = true;
        AutostartBox.ForeColor = Theme.Text;
        AutostartBox.Margin = new Padding(0, 14, 0, 0);
        body.Controls.Add(AutostartBox);

        // Os dois botões ocupam juntos a largura exata dos campos, alinhados com eles dos dois lados.
        const int buttonGap = 12;
        var buttonWidth = (FieldWidth - buttonGap) / 2;
        var back = new Button();
        StyleButton(back, "←  Voltar", primary: false);
        back.Width = buttonWidth;
        back.Margin = new Padding(0, 0, buttonGap, 0);
        back.Click += (_, _) => GoBack();
        var save = new Button();
        StyleButton(save, "Salvar", primary: true);
        save.Width = FieldWidth - buttonWidth - buttonGap;
        save.Margin = Padding.Empty;
        save.Click += (_, _) => Saved?.Invoke(this, EventArgs.Empty);
        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            // Margem esquerda igual à padrão das caixas de seleção, para as bordas baterem.
            Size = new Size(FieldWidth, back.Height), Margin = new Padding(RotationBox.Margin.Left, 24, 0, 0),
        };
        buttons.Controls.AddRange([back, save]);
        body.Controls.Add(buttons);

        _helpBox.Controls.AddRange([_helpTitle, _helpText]);
        _helpBox.Paint += (_, e) =>
        {
            using var accent = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(accent, 0, 0, 3, _helpBox.Height);
        };
        _helpArea.Controls.Add(_helpBox);
        _helpArea.Resize += (_, _) => LayoutHelp();
        body.Scroll += (_, _) => LayoutHelp();
        body.MouseWheel += (_, _) => LayoutHelp();

        Controls.Add(_helpArea);
        Controls.Add(body);

        RegisterHelp(RotationBox, rotationLabel, Help.RotationTitle, Help.Rotation);
        RegisterHelp(FitBox, fitLabel, Help.FitTitle, Help.Fit);
        RegisterHelp(QualityBox, qualityLabel, Help.QualityTitle, Help.Quality);
        RegisterHelp(CloseBox, closeLabel, Help.CloseTitle, Help.Close);
        RegisterHelp(AutostartBox, AutostartBox, Help.AutostartTitle, Help.Autostart);
        ShowHelp(RotationBox); // nunca começa vazia

        RotationBox.SelectedIndex = Math.Max(0, Array.FindIndex(Rotations, r => r.Degrees == _original.Rotation));
        FitBox.SelectedIndex = Math.Max(0, Array.FindIndex(Fits, f => f.Mode == _original.Fit));
        QualityBox.SelectedIndex = _qualityValues.IndexOf(_original.JpegQuality);
        CloseBox.SelectedIndex = Math.Max(0, Array.FindIndex(CloseActions, c => c.Action == _original.OnClose));
        AutostartBox.Checked = startsWithWindows;
    }

    /// <summary>As configurações como ficaram na janela (o que não aparece nela é preservado).</summary>
    public AppSettings Result => _original with
    {
        Rotation = Rotations[RotationBox.SelectedIndex].Degrees,
        Fit = Fits[FitBox.SelectedIndex].Mode,
        JpegQuality = _qualityValues[QualityBox.SelectedIndex],
        OnClose = CloseActions[CloseBox.SelectedIndex].Action,
    };

    public bool StartsWithWindows => AutostartBox.Checked;

    internal string HelpTitle => _helpTitle.Text;
    internal string HelpText => _helpText.Text;
    internal IEnumerable<Control> FieldsWithHelp => _help.Keys;

    private void RegisterHelp(Control field, Control anchor, string title, string text)
    {
        _help[field] = (title, text, anchor);
        field.Enter += (_, _) => ShowHelp(field);
    }

    /// <summary>Mostra, na área à direita, a explicação do campo selecionado, na altura dele.</summary>
    internal void ShowHelp(Control field)
    {
        var (title, text, _) = _help[field];
        _helpFor = field;
        _helpTitle.Text = title;
        _helpText.Text = text;
        LayoutHelp();
    }

    private void LayoutHelp()
    {
        if (_helpFor is null)
            return;
        const int padX = 20, padY = 14, margin = 20;
        var width = Math.Min(HelpMaxWidth, _helpArea.ClientSize.Width - margin * 2);
        _helpBox.Visible = width >= 200; // janela estreita demais: melhor sem ajuda que espremida
        if (!_helpBox.Visible)
            return;

        _helpTitle.MaximumSize = _helpText.MaximumSize = new Size(width - padX * 2, 0);
        _helpTitle.Location = new Point(padX, padY);
        _helpText.Location = new Point(padX, _helpTitle.Bottom + 8);
        _helpBox.Size = new Size(width, _helpText.Bottom + padY + 2);

        // Alinha com o rótulo do campo (as duas colunas começam no topo da página), sem sair da área.
        var anchorTop = _help[_helpFor].Anchor.Top;
        var maxTop = Math.Max(margin, _helpArea.ClientSize.Height - _helpBox.Height - margin);
        _helpBox.Location = new Point(margin, Math.Clamp(anchorTop, margin, maxTop));
        _helpBox.Invalidate();
    }

    internal void GoBack() => BackRequested?.Invoke(this, EventArgs.Empty);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            GoBack();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
