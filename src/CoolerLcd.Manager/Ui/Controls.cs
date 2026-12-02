using System.ComponentModel;
using System.Drawing.Drawing2D;
using CoolerLcd.Core.Settings;

namespace CoolerLcd.Manager.Ui;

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

    /// <summary>Fontes em cache: são usadas em todo OnPaint e cada uma segura um recurso GDI.</summary>
    public static Font Font(float size, FontStyle style = FontStyle.Regular)
    {
        if (!Fonts.TryGetValue((size, style), out var font))
            Fonts[(size, style)] = font = new Font("Segoe UI", size, style);
        return font;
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

/// <summary>Um item da biblioteca: miniatura redonda + nome. Clique toca na tela.</summary>
internal sealed class Tile : Control
{
    public const int TileWidth = 150;
    public const int TileHeight = 182;

    private readonly Image? _thumb;
    private bool _hover;
    private bool _isCurrent;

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
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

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
