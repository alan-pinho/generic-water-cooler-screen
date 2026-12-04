using Gwcd.Core.Localization;
using Gwcd.Core.Settings;
using static Gwcd.Manager.Ui.Widgets;

namespace Gwcd.Manager.Ui;

/// <summary>
/// Página de configurações, mostrada no lugar da biblioteca dentro da janela principal. Só edita
/// uma cópia: quem grava e aplica (reconverter a biblioteca, mexer no início automático, trocar o
/// idioma) é a janela principal, e só quando o usuário clica em Salvar.
/// </summary>
internal sealed class SettingsPage : UserControl
{
    // Valores de cada lista, na ordem em que aparecem; os rótulos vêm do idioma.
    internal static readonly int[] Rotations = [0, 90, 180, 270];
    internal static readonly FitMode[] Fits = [FitMode.Fill, FitMode.Fit];
    internal static readonly int[] Qualities = [AppSettings.MaxJpegQuality, AppSettings.DefaultJpegQuality, 75, 60];
    internal static readonly CloseAction[] CloseActions = [CloseAction.KeepPlaying, CloseAction.StopAndExit];
    internal static readonly UiLanguage[] Languages = [UiLanguage.System, .. Texts.All.Select(t => t.Language)];

    internal const int FieldWidth = 340;
    private const int HelpMaxWidth = 440;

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
    internal ComboBox LanguageBox { get; } = new();
    internal ComboBox CloseBox { get; } = new();

    internal IEnumerable<ComboBox> Combos => [RotationBox, FitBox, QualityBox, LanguageBox, CloseBox];
    internal CheckBox AutostartBox { get; } = new();

    /// <summary>Usuário clicou em Salvar: ler <see cref="Result"/> e <see cref="StartsWithWindows"/>.</summary>
    public event EventHandler? Saved;

    /// <summary>Usuário clicou em Voltar (ou Esc): voltar à biblioteca sem aplicar nada.</summary>
    public event EventHandler? BackRequested;

    public SettingsPage(AppSettings settings, bool startsWithWindows, Texts t)
    {
        _original = settings.Normalized();

        // Valor editado à mão no settings.json que não está na lista: aparece como opção própria,
        // para salvar sem mexer em nada não trocar a qualidade (e reconverter tudo) sem querer.
        _qualityValues = [.. Qualities];
        string[] qualityLabels = [t.QualityMax, t.QualityHigh, t.QualityMedium, t.QualityLow];
        if (!_qualityValues.Contains(_original.JpegQuality))
        {
            _qualityValues.Add(_original.JpegQuality);
            qualityLabels = [.. qualityLabels, t.QualityCustom(_original.JpegQuality)];
        }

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
            Text = t.SettingsTitle, Font = Theme.Font(14, FontStyle.Bold), ForeColor = Theme.Text,
            AutoSize = true, Margin = new Padding(0, 0, 0, 16),
        });
        // O aviso de que mudar reconverte a biblioteca fica na ajuda à direita de cada campo.
        body.Controls.Add(SectionLabel(t.SectionImage));
        var rotationLabel = AddCombo(body, RotationBox, t.Rotation, [t.RotationNormal, "90°", t.RotationUpsideDown, "270°"]);
        var fitLabel = AddCombo(body, FitBox, t.Fit, [t.FitFill, t.FitWhole]);
        var qualityLabel = AddCombo(body, QualityBox, t.Quality, qualityLabels);

        body.Controls.Add(SectionLabel(t.SectionApp, top: 22));
        var languageLabel = AddCombo(body, LanguageBox, t.LanguageLabel,
            [t.LanguageSystem, .. Texts.All.Select(l => l.NativeName)]);
        var closeLabel = AddCombo(body, CloseBox, t.OnClose, [t.OnCloseKeepPlaying, t.OnCloseStopAndExit]);
        AutostartBox.Text = t.Autostart;
        AutostartBox.AutoSize = true;
        AutostartBox.ForeColor = Theme.Text;
        AutostartBox.Margin = new Padding(0, 14, 0, 0);
        body.Controls.Add(AutostartBox);

        // Os dois botões ocupam juntos a largura exata dos campos, alinhados com eles dos dois lados.
        const int buttonGap = 12;
        var buttonWidth = (FieldWidth - buttonGap) / 2;
        var back = new Button();
        StyleButton(back, t.Back, primary: false);
        back.Width = buttonWidth;
        back.Margin = new Padding(0, 0, buttonGap, 0);
        back.Click += (_, _) => GoBack();
        var save = new Button();
        StyleButton(save, t.Save, primary: true);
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

        RegisterHelp(RotationBox, rotationLabel, t.Rotation, t.HelpRotation);
        RegisterHelp(FitBox, fitLabel, t.Fit, t.HelpFit);
        RegisterHelp(QualityBox, qualityLabel, t.Quality, t.HelpQuality);
        RegisterHelp(LanguageBox, languageLabel, t.LanguageLabel, t.HelpLanguage);
        RegisterHelp(CloseBox, closeLabel, t.OnClose, t.HelpOnClose);
        RegisterHelp(AutostartBox, AutostartBox, t.Autostart, t.HelpAutostart);
        ShowHelp(RotationBox); // nunca começa vazia

        RotationBox.SelectedIndex = Math.Max(0, Array.IndexOf(Rotations, _original.Rotation));
        FitBox.SelectedIndex = Math.Max(0, Array.IndexOf(Fits, _original.Fit));
        QualityBox.SelectedIndex = _qualityValues.IndexOf(_original.JpegQuality);
        LanguageBox.SelectedIndex = Math.Max(0, Array.IndexOf(Languages, _original.Language));
        CloseBox.SelectedIndex = Math.Max(0, Array.IndexOf(CloseActions, _original.OnClose));
        AutostartBox.Checked = startsWithWindows;
    }

    private static Label AddCombo(FlowLayoutPanel body, ComboBox combo, string label, IEnumerable<string> items)
    {
        var fieldLabel = FieldLabel(label);
        body.Controls.Add(fieldLabel);
        StyleCombo(combo, items, FieldWidth);
        body.Controls.Add(combo);
        return fieldLabel;
    }

    /// <summary>As configurações como ficaram na janela (o que não aparece nela é preservado).</summary>
    public AppSettings Result => _original with
    {
        Rotation = Rotations[RotationBox.SelectedIndex],
        Fit = Fits[FitBox.SelectedIndex],
        JpegQuality = _qualityValues[QualityBox.SelectedIndex],
        Language = Languages[LanguageBox.SelectedIndex],
        OnClose = CloseActions[CloseBox.SelectedIndex],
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
