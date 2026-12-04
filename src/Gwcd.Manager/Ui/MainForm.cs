using Gwcd.Core.Ipc;
using Gwcd.Core.Player;
using Gwcd.Core.Settings;
using Gwcd.Manager.Imaging;
using Gwcd.Manager.Library;
using Gwcd.Manager.Services;
using static Gwcd.Manager.Ui.Widgets;

namespace Gwcd.Manager.Ui;

/// <summary>
/// Janela de gerenciamento. Só existe enquanto está aberta: fechar a janela não para a tela,
/// quem toca é o player em segundo plano.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly AppPaths _paths = AppPaths.Default;
    private readonly LibraryStore _library;
    private readonly PlayerControl _player;
    private AppSettings _settings;

    private readonly Label _statusDot = new();
    private readonly Label _statusText = new();
    private readonly RoundPreview _preview = new();
    private readonly Label _currentName = new();
    private readonly Button _stopButton = new();
    private readonly Button _settingsButton = new();
    private readonly Panel _content = new() { Dock = DockStyle.Fill };
    private SettingsPage? _settingsPage;
    private readonly FlowLayoutPanel _gallery = new();
    private readonly Panel _progressPanel = new();
    private readonly ProgressBar _progress = new();
    private readonly Label _progressText = new();
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 1500 };
    private readonly ContextMenuStrip _tileMenu = new();
    private bool _busy;

    public MainForm()
    {
        _library = new LibraryStore(_paths);
        _player = new PlayerControl(_paths);
        _player.MigrateLegacyAutostart();
        _settings = AppSettings.Load(_paths.SettingsFile);

        Text = PlayerIpc.ManagerWindowTitle;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(1000, 660);
        MinimumSize = new Size(840, 580);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        AllowDrop = true;

        BuildLayout();
        RefreshGallery();
        UpdateCurrent();
        WireDragAndDrop(this);

        _statusTimer.Tick += (_, _) => RefreshStatus();
        _statusTimer.Start();
        RefreshStatus();

        // Garante que o que estava tocando continue (ex.: player foi fechado).
        if (_settings.Current is not null)
            _player.StartPlayer();
    }

    // ---------------- layout ----------------

    private void BuildLayout()
    {
        // Cabeçalho
        var header = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Theme.Panel, Padding = new Padding(24, 0, 24, 0) };
        var title = new Label
        {
            Text = "GWCD", Font = Theme.Font(17, FontStyle.Bold), ForeColor = Theme.Text,
            AutoSize = true, Location = new Point(22, 10),
        };
        var subtitle = new Label
        {
            Text = "Animações para a tela do water cooler", ForeColor = Theme.TextMuted,
            AutoSize = true, Location = new Point(25, 44),
        };
        var status = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, Padding = new Padding(0, 17, 0, 0), BackColor = Theme.Panel,
        };
        _statusDot.Text = "●";
        _statusDot.AutoSize = true;
        _statusDot.Font = Theme.Font(12);
        _statusDot.Margin = new Padding(0, 0, 4, 0);
        _statusText.AutoSize = true;
        _statusText.MaximumSize = new Size(420, 0);
        _statusText.Margin = new Padding(0, 0, 20, 0);
        _statusText.ForeColor = Theme.Text;
        StyleButton(_settingsButton, "⚙  Configurações", primary: false);
        _settingsButton.Width = 160;
        _settingsButton.Margin = new Padding(0);
        // Com as configurações abertas o botão fica destacado (não desativado: o cinza de desativado
        // some no fundo escuro) e clicar nele de novo volta para a biblioteca.
        _settingsButton.Click += (_, _) =>
        {
            if (_settingsPage is null)
                OpenSettings();
            else
                CloseSettings();
        };
        status.Controls.AddRange([_statusDot, _statusText, _settingsButton]);
        RowLayout.CenterOn(_settingsButton, _statusDot, _statusText);
        header.Controls.AddRange([status, title, subtitle]);

        // Coluna esquerda: o que está na tela
        var left = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 330, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(28, 20, 20, 20), BackColor = Theme.Background, AutoScroll = true,
        };
        left.Controls.Add(SectionLabel("NA TELA AGORA"));
        _preview.Size = new Size(270, 270);
        _preview.Margin = new Padding(0, 6, 0, 6);
        _preview.Placeholder = "Nada tocando.\nEscolha um GIF ao lado.";
        left.Controls.Add(_preview);

        _currentName.AutoSize = false;
        _currentName.Size = new Size(270, 26);
        _currentName.TextAlign = ContentAlignment.MiddleCenter;
        _currentName.Font = Theme.Font(11, FontStyle.Bold);
        left.Controls.Add(_currentName);

        StyleButton(_stopButton, "■  Parar animação", primary: false);
        _stopButton.Width = 270;
        _stopButton.Click += (_, _) => Play(null);
        left.Controls.Add(_stopButton);

        // Área da biblioteca
        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 20, 24, 12), BackColor = Theme.Background };
        var libHeader = new Panel { Dock = DockStyle.Top, Height = 64 };
        var libTitle = new Label { Text = "BIBLIOTECA", Font = Theme.Font(9, FontStyle.Bold), ForeColor = Theme.TextMuted, AutoSize = true, Location = new Point(8, 0) };
        var libHint = new Label
        {
            Text = "Clique para mostrar na tela  •  Arraste GIFs para cá  •  × remove",
            ForeColor = Theme.TextMuted, AutoSize = true, Location = new Point(8, 24),
        };
        var addButton = new Button();
        StyleButton(addButton, "+  Adicionar GIF", primary: true);
        addButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        addButton.Click += (_, _) => PickFiles();
        libHeader.Controls.AddRange([libTitle, libHint, addButton]);
        libHeader.Resize += (_, _) => HeaderLayout.Apply(libHeader, libHint, addButton);

        _gallery.Dock = DockStyle.Fill;
        _gallery.AutoScroll = true;
        _gallery.BackColor = Theme.Background;
        _gallery.Padding = new Padding(0, 4, 0, 4);
        right.Controls.Add(_gallery);
        right.Controls.Add(libHeader);

        // Barra de progresso (importação / reconversão)
        _progressPanel.Dock = DockStyle.Bottom;
        _progressPanel.Height = 44;
        _progressPanel.BackColor = Theme.Panel;
        _progressPanel.Visible = false;
        _progressPanel.Padding = new Padding(24, 12, 24, 12);
        _progress.Dock = DockStyle.Right;
        _progress.Width = 300;
        _progressText.Dock = DockStyle.Fill;
        _progressText.TextAlign = ContentAlignment.MiddleLeft;
        _progressPanel.Controls.AddRange([_progressText, _progress]);

        var removeItem = new ToolStripMenuItem("Remover da biblioteca");
        removeItem.Click += async (_, _) =>
        {
            if (_tileMenu.SourceControl is Tile t)
                await Remove(t.ItemId, t.Text);
        };
        var playItem = new ToolStripMenuItem("Mostrar na tela");
        playItem.Click += (_, _) =>
        {
            if (_tileMenu.SourceControl is Tile t)
                Play(t.ItemId);
        };
        _tileMenu.Items.AddRange([playItem, removeItem]);

        // Biblioteca + coluna esquerda ficam num painel só, que some enquanto as configurações estão abertas.
        _content.Controls.Add(right);
        _content.Controls.Add(left);
        Controls.Add(_content);
        Controls.Add(_progressPanel);
        Controls.Add(header);
    }

    // ---------------- estado ----------------

    private void RefreshGallery()
    {
        _gallery.SuspendLayout();
        foreach (Control c in _gallery.Controls.Cast<Control>().ToList())
            c.Dispose();
        _gallery.Controls.Clear();

        var add = new Tile("", "Adicionar GIF", null, isAddButton: true);
        add.Activated += (_, _) => PickFiles();
        _gallery.Controls.Add(add);

        foreach (var item in _library.List())
        {
            var tile = new Tile(item.Id, item.Name, LoadThumb(item.ThumbPath)) { IsCurrent = item.Id == _settings.Current };
            tile.Activated += (_, _) => Play(item.Id);
            tile.RemoveRequested += async (_, _) => await Remove(item.Id, item.Name);
            tile.ContextMenuStrip = _tileMenu;
            _gallery.Controls.Add(tile);
        }
        _gallery.ResumeLayout();
        WireDragAndDrop(_gallery);
    }

    private static Image? LoadThumb(string path)
    {
        try
        {
            // Cópia em memória: não deixa o arquivo travado (precisa poder apagar/regravar).
            using var ms = new MemoryStream(File.ReadAllBytes(path));
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch (Exception e) when (e is IOException or ArgumentException or OutOfMemoryException)
        {
            return null;
        }
    }

    private void UpdateCurrent()
    {
        var item = _library.TryRead(_settings.Current);
        _preview.Fit = _settings.Fit;
        Image? image = null;
        if (item is not null)
        {
            try
            {
                image = Image.FromFile(item.SourcePath);
            }
            catch (Exception e) when (e is IOException or OutOfMemoryException or ArgumentException)
            {
                image = null;
            }
        }
        _preview.SetImage(image);
        _currentName.Text = item?.Name ?? "";
        _stopButton.Enabled = item is not null;
        foreach (var tile in _gallery.Controls.OfType<Tile>())
            tile.IsCurrent = item is not null && tile.ItemId == item.Id;
    }

    private void RefreshStatus()
    {
        var status = _player.ReadStatus();
        _statusDot.ForeColor = status.State switch
        {
            PlayerState.Playing => Theme.Ok,
            PlayerState.NoDevice => Theme.Warn,
            PlayerState.Error => Theme.Error,
            _ => Theme.TextMuted,
        };
        _statusText.Text = status.Message;
        RowLayout.CenterOn(_settingsButton, _statusDot, _statusText); // a mensagem pode quebrar linha
    }

    // ---------------- ações ----------------

    private void Play(string? id)
    {
        if (_busy)
            return;
        _settings = _settings with { Current = id };
        _player.Apply(_settings);
        UpdateCurrent();
        RefreshStatus();
    }

    private void PickFiles()
    {
        if (_busy)
            return;
        using var dialog = new OpenFileDialog
        {
            Title = "Escolha GIFs ou imagens para a tela",
            Filter = "Animações e imagens|*.gif;*.png;*.jpg;*.jpeg;*.bmp|Todos os arquivos|*.*",
            Multiselect = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _ = AddFiles(dialog.FileNames);
    }

    private async Task AddFiles(IReadOnlyList<string> files)
    {
        if (_busy)
            return;
        var supported = files.Where(f => FrameImporter.SupportedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
        if (supported.Count == 0)
        {
            MessageBox.Show(this, "Nenhum arquivo suportado. Use GIF, PNG, JPG ou BMP.", TrayText.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var options = ImportOptions.From(_settings);
        var errors = new List<string>();
        LibraryItem? last = null;
        await RunBusy(async report =>
        {
            for (var i = 0; i < supported.Count; i++)
            {
                var file = supported[i];
                var prefix = supported.Count > 1 ? $"({i + 1}/{supported.Count}) " : "";
                report($"{prefix}Convertendo {Path.GetFileName(file)}…", 0);
                try
                {
                    last = await Task.Run(() => _library.Add(file, options,
                        new Progress<double>(p => report($"{prefix}Convertendo {Path.GetFileName(file)}…", p))));
                }
                catch (Exception e) when (e is ImportException or IOException or UnauthorizedAccessException)
                {
                    errors.Add($"{Path.GetFileName(file)}: {e.Message}");
                }
            }
        });

        RefreshGallery();
        if (last is not null)
            Play(last.Id); // quem adiciona um GIF quase sempre quer vê-lo na tela
        if (errors.Count > 0)
            MessageBox.Show(this, "Alguns arquivos não puderam ser adicionados:\n\n" + string.Join("\n", errors),
                TrayText.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private async Task Remove(string id, string name)
    {
        if (_busy)
            return;
        if (MessageBox.Show(this, $"Remover \"{name}\" da biblioteca?", TrayText.AppName,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        if (_settings.Current == id)
            Play(null); // solta o arquivo no player e na pré-visualização antes de apagar
        await RunBusy(async report =>
        {
            report($"Removendo {name}…", 0);
            await Task.Run(() => _library.Remove(id));
        });
        RefreshGallery();
    }

    /// <summary>Mostra as configurações no lugar da biblioteca, na própria janela.</summary>
    private void OpenSettings()
    {
        if (_busy || _settingsPage is not null)
            return;
        _settingsPage = new SettingsPage(_settings, _player.StartsWithWindows);
        _settingsPage.Saved += async (_, _) => await SaveSettings();
        _settingsPage.BackRequested += (_, _) => CloseSettings();
        SetActive(_settingsButton, true);
        _content.Visible = false;
        Controls.Add(_settingsPage);
        _settingsPage.BringToFront(); // o Dock = Fill tem de ser resolvido depois do cabeçalho
        _settingsPage.Focus();
        _preview.StopAnimation();
    }

    private void CloseSettings()
    {
        if (_settingsPage is null)
            return;
        Controls.Remove(_settingsPage);
        _settingsPage.Dispose();
        _settingsPage = null;
        _content.Visible = true;
        SetActive(_settingsButton, false);
        if (WindowState != FormWindowState.Minimized)
            _preview.StartAnimation();
    }

    private async Task SaveSettings()
    {
        if (_settingsPage is null)
            return;
        var autostart = _settingsPage.StartsWithWindows;
        var updated = _settingsPage.Result with { Current = _settings.Current };
        CloseSettings();

        if (autostart != _player.StartsWithWindows)
            _player.StartsWithWindows = autostart;
        if (updated == _settings)
            return;
        var rebuild = updated.ChangesConversion(_settings);
        _settings = updated;
        _settings.Save(_paths.SettingsFile);
        if (rebuild)
            await RebuildLibrary();
    }

    /// <summary>Rotação, enquadramento e qualidade ficam "gravados" nos quadros: reconverte tudo.</summary>
    private async Task RebuildLibrary()
    {
        _preview.Fit = _settings.Fit;
        _preview.Invalidate();

        var items = _library.List();
        var options = ImportOptions.From(_settings);
        var errors = new List<string>();
        await RunBusy(async report =>
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var prefix = $"Aplicando configurações ({i + 1}/{items.Count}) {item.Name}…";
                try
                {
                    await Task.Run(() => _library.Build(item, options, new Progress<double>(p => report(prefix, p))));
                }
                catch (Exception e) when (e is ImportException or IOException or UnauthorizedAccessException)
                {
                    errors.Add($"{item.Name}: {e.Message}");
                }
            }
        });
        _player.Apply(_settings);
        RefreshGallery();
        UpdateCurrent();
        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), TrayText.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private async Task RunBusy(Func<Action<string, double>, Task> work)
    {
        _busy = true;
        UseWaitCursor = true;
        _settingsButton.Enabled = _gallery.Enabled = false;
        _progressPanel.Visible = true;
        void Report(string text, double fraction)
        {
            _progressText.Text = text;
            _progress.Value = (int)Math.Clamp(fraction * 100, 0, 100);
        }
        try
        {
            await work(Report);
        }
        finally
        {
            _progressPanel.Visible = false;
            _settingsButton.Enabled = _gallery.Enabled = true;
            UseWaitCursor = false;
            _busy = false;
        }
    }

    // ---------------- arrastar e soltar ----------------

    private void WireDragAndDrop(Control root)
    {
        foreach (var c in Descendants(root).Prepend(root))
        {
            c.AllowDrop = true;
            c.DragEnter -= OnDragEnter;
            c.DragDrop -= OnDragDrop;
            c.DragEnter += OnDragEnter;
            c.DragDrop += OnDragDrop;
        }
    }

    private static IEnumerable<Control> Descendants(Control c) =>
        c.Controls.Cast<Control>().SelectMany(child => Descendants(child).Prepend(child));

    private void OnDragEnter(object? sender, DragEventArgs e) =>
        e.Effect = !_busy && e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
            _ = AddFiles(files);
    }

    // ---------------- ciclo de vida ----------------

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        // No desligamento do Windows não faz sentido subir nem parar nada.
        if (e.Cancel || e.CloseReason != CloseReason.UserClosing)
            return;
        if (_settings.OnClose == CloseAction.StopAndExit)
        {
            _player.StopPlayer();
            return;
        }
        // Fechar a janela manda o app para a bandeja: quem fica lá é o player (poucos MB), não esta
        // janela. Ele pode não estar rodando (nada selecionado, ou "Parar a tela e sair" no ícone),
        // então é iniciado aqui; sem animação ele só espera, com o ícone para reabrir a janela.
        _player.StartPlayer();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        // Minimizada (ou escondida atrás das configurações) não gasta CPU animando a pré-visualização.
        if (WindowState == FormWindowState.Minimized || _settingsPage is not null)
            _preview.StopAnimation();
        else
            _preview.StartAnimation();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusTimer.Dispose();
            _tileMenu.Dispose();
        }
        base.Dispose(disposing);
    }
}
