using System.ComponentModel;
using System.Drawing.Drawing2D;
using Gwcd.Core.Settings;

namespace Gwcd.Manager.Ui;

internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(24, 25, 30);
    public static readonly Color Panel = Color.FromArgb(33, 35, 42);
    public static readonly Color PanelHover = Color.FromArgb(44, 47, 56);
    public static readonly Color Border = Color.FromArgb(58, 61, 72);
    public static readonly Color Text = Color.FromArgb(232, 234, 240);
    public static readonly Color TextMuted = Color.FromArgb(150, 154, 168);
    public static readonly Color Accent = Color.FromArgb(0, 190, 255);
    public static readonly Color Ok = Color.FromArgb(70, 210, 120);
    public static readonly Color Warn = Color.FromArgb(255, 180, 60);
    public static readonly Color Error = Color.FromArgb(255, 95, 95);

    private static readonly Dictionary<(float, FontStyle), Font> Fonts = [];

    /// <summary>
    /// Fontes em cache: são usadas em todo OnPaint e cada uma segura um recurso GDI. Com trava porque
    /// os testes criam controles em várias threads ao mesmo tempo (o app em si só usa a thread da UI).
    /// </summary>
    public static Font Font(float size, FontStyle style = FontStyle.Regular)
    {
        lock (Fonts)
        {
            if (!Fonts.TryGetValue((size, style), out var font))
                Fonts[(size, style)] = font = new Font("Segoe UI", size, style);
            return font;
        }
    }
}

/// <summary>Pré-visualização redonda, como a tela do cooler. Anima GIFs com o ImageAnimator.</summary>
internal sealed class RoundPreview : Control
{
    private Image? _image;
    private bool _animating;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public FitMode Fit { get; set; } = FitMode.Fill;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Placeholder { get; set; } = "";

    public RoundPreview()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Background;
    }

    /// <summary>Troca a imagem exibida. A imagem passa a ser deste controle (ele a descarta).</summary>
    public void SetImage(Image? image)
    {
        StopAnimation();
        _image?.Dispose();
        _image = image;
        StartAnimation();
        Invalidate();
    }

    public void StartAnimation()
    {
        if (_image is not null && !_animating && ImageAnimator.CanAnimate(_image))
        {
            ImageAnimator.Animate(_image, OnFrameChanged);
            _animating = true;
        }
    }

    public void StopAnimation()
    {
        if (_image is not null && _animating)
            ImageAnimator.StopAnimate(_image, OnFrameChanged);
        _animating = false;
    }

    private void OnFrameChanged(object? sender, EventArgs e)
    {
        if (IsHandleCreated && !IsDisposed)
            BeginInvoke(Invalidate);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.Bilinear;
        var d = Math.Min(Width, Height) - 12;
        var circle = new Rectangle((Width - d) / 2, (Height - d) / 2, d, d);

        using (var bezel = new SolidBrush(Color.Black))
            g.FillEllipse(bezel, Rectangle.Inflate(circle, 4, 4));

        if (_image is not null)
        {
            ImageAnimator.UpdateFrames(_image);
            using var clip = new GraphicsPath();
            clip.AddEllipse(circle);
            g.SetClip(clip);
            var scale = Fit == FitMode.Fill
                ? Math.Max((float)d / _image.Width, (float)d / _image.Height)
                : Math.Min((float)d / _image.Width, (float)d / _image.Height);
            float w = _image.Width * scale, h = _image.Height * scale;
            g.DrawImage(_image, circle.X + (d - w) / 2, circle.Y + (d - h) / 2, w, h);
            g.ResetClip();
        }
        else if (Placeholder.Length > 0)
        {
            TextRenderer.DrawText(g, Placeholder, Theme.Font(10), circle, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        using var ring = new Pen(Theme.Border, 3);
        g.DrawEllipse(ring, Rectangle.Inflate(circle, 4, 4));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopAnimation();
            _image?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Um item da biblioteca: miniatura redonda + nome. Clique toca na tela; o "×" no canto remove.
/// </summary>
internal sealed class Tile : Control
{
    public const int TileWidth = 150;
    public const int TileHeight = 182;
    private const int RemoveSize = 26;
    private const int RemoveMargin = 6;

    private readonly Image? _thumb;
    private bool _hover;
    private bool _hoverRemove;
    private bool _isCurrent;

    /// <summary>Clique no cartão (fora do "×"): tocar este item, ou abrir arquivos no cartão de adicionar.</summary>
    public event EventHandler? Activated;

    /// <summary>Clique no "×" do canto.</summary>
    public event EventHandler? RemoveRequested;

    /// <summary>Área do botão de remover; vazia no cartão de adicionar, que não tem o que remover.</summary>
    public Rectangle RemoveBounds => IsAddButton
        ? Rectangle.Empty
        : new Rectangle(Width - RemoveSize - RemoveMargin, RemoveMargin, RemoveSize, RemoveSize);

    public string ItemId { get; }
    public bool IsAddButton { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsCurrent
    {
        get => _isCurrent;
        set { _isCurrent = value; Invalidate(); }
    }

    public Tile(string itemId, string name, Image? thumb, bool isAddButton = false)
    {
        ItemId = itemId;
        Text = name;
        _thumb = thumb;
        IsAddButton = isAddButton;
        Size = new Size(TileWidth, TileHeight);
        Margin = new Padding(8);
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Background;
        AccessibleName = isAddButton ? "Adicionar GIF" : name;
        AccessibleRole = AccessibleRole.PushButton;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = _hoverRemove = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var overRemove = RemoveBounds.Contains(e.Location);
        if (overRemove != _hoverRemove)
        {
            _hoverRemove = overRemove;
            Invalidate(RemoveBounds);
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left)
            HandleLeftClick(e.Location);
    }

    /// <summary>Decide se o clique em <paramref name="point"/> é para remover ou para tocar.</summary>
    internal void HandleLeftClick(Point point)
    {
        if (RemoveBounds.Contains(point))
            RemoveRequested?.Invoke(this, EventArgs.Empty);
        else
            Activated?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        var card = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Rounded(card, 12))
        {
            using var fill = new SolidBrush(_hover ? Theme.PanelHover : Theme.Panel);
            g.FillPath(fill, path);
            using var border = new Pen(_isCurrent ? Theme.Accent : Theme.Border, _isCurrent ? 2.5f : 1f);
            g.DrawPath(border, path);
        }

        var circle = new Rectangle((Width - 124) / 2, 12, 124, 124);
        if (IsAddButton)
        {
            using var dash = new Pen(_hover ? Theme.Accent : Theme.TextMuted, 2) { DashStyle = DashStyle.Dash };
            g.DrawEllipse(dash, circle);
            TextRenderer.DrawText(g, "+", Theme.Font(30), circle, _hover ? Theme.Accent : Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        else if (_thumb is not null)
        {
            using var clip = new GraphicsPath();
            clip.AddEllipse(circle);
            g.SetClip(clip);
            g.DrawImage(_thumb, circle);
            g.ResetClip();
            using var ring = new Pen(Color.Black, 2);
            g.DrawEllipse(ring, circle);
        }

        var label = new Rectangle(8, 142, Width - 16, 34);
        TextRenderer.DrawText(g, Text, Theme.Font(9, _isCurrent ? FontStyle.Bold : FontStyle.Regular), label,
            _isCurrent ? Theme.Accent : Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.WordBreak);

        if (!IsAddButton)
            DrawRemoveButton(g);
    }

    /// <summary>"×" sempre visível, discreto; vermelho quando o mouse está sobre ele.</summary>
    private void DrawRemoveButton(Graphics g)
    {
        var r = RemoveBounds;
        using (var fill = new SolidBrush(_hoverRemove ? Theme.Error : Color.FromArgb(200, Theme.Background)))
            g.FillEllipse(fill, r);
        using (var border = new Pen(_hoverRemove ? Theme.Error : Theme.Border))
            g.DrawEllipse(border, r);

        var inset = r.Width * 0.33f;
        using var cross = new Pen(_hoverRemove ? Color.White : Theme.TextMuted, 2f)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round,
        };
        g.DrawLine(cross, r.Left + inset, r.Top + inset, r.Right - inset, r.Bottom - inset);
        g.DrawLine(cross, r.Right - inset, r.Top + inset, r.Left + inset, r.Bottom - inset);
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        var d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _thumb?.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// Cabeçalho da biblioteca: botão encostado à direita e a dica ocupando só o espaço à esquerda dele,
/// quebrando linha quando falta largura (janela estreita ou escala de tela maior que 100%).
/// </summary>
internal static class HeaderLayout
{
    public const int Gap = 16;
    private const int HintTop = 24;
    private const int ButtonTop = 8;
    private const int RightMargin = 4;
    private const int BottomPadding = 8;
    private const int MinHintWidth = 160;

    public static void Apply(Control header, Label hint, Control button)
    {
        button.Location = new Point(header.Width - button.Width - RightMargin, ButtonTop);

        // AutoSize com largura máxima: o rótulo quebra em linhas em vez de passar por baixo do botão.
        // Sem espaço útil ao lado do botão, a dica desce para baixo dele e usa a largura toda.
        var beside = button.Left - Gap - hint.Left;
        if (beside >= MinHintWidth)
        {
            hint.Top = HintTop;
            hint.MaximumSize = new Size(beside, 0);
        }
        else
        {
            hint.Top = button.Bottom + 6;
            hint.MaximumSize = new Size(Math.Max(1, header.Width - hint.Left - RightMargin), 0);
        }

        var height = Math.Max(button.Bottom, hint.Bottom) + BottomPadding;
        if (header.Height != height)
            header.Height = height;
    }
}

/// <summary>Alinha pelo centro vertical os itens de uma linha (FlowLayoutPanel), usando a margem de cima.</summary>
internal static class RowLayout
{
    /// <summary>
    /// Centraliza <paramref name="items"/> na altura de <paramref name="reference"/>. Calculado a
    /// partir das alturas reais, e não de margens fixas, para continuar alinhado com outra escala
    /// de tela ou quando o texto quebra em duas linhas.
    /// </summary>
    public static void CenterOn(Control reference, params Control[] items)
    {
        foreach (var item in items)
        {
            var top = reference.Margin.Top + (reference.Height - item.Height) / 2;
            if (item.Margin.Top != top)
                item.Margin = item.Margin with { Top = top };
        }
    }
}
