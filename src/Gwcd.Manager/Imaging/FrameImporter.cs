using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Gwcd.Core.Animation;
using Gwcd.Core.Localization;
using Gwcd.Core.Settings;

namespace Gwcd.Manager.Imaging;

public sealed record ImportOptions
{
    public int Width { get; init; } = 480;
    public int Height { get; init; } = 480;

    /// <summary>Graus no sentido horário: 0, 90, 180 ou 270.</summary>
    public int Rotation { get; init; }

    public FitMode Fit { get; init; } = FitMode.Fill;

    public int Quality { get; init; } = AppSettings.DefaultJpegQuality;

    /// <summary>Quadros maiores que isso são recomprimidos com qualidade menor.</summary>
    public int MaxFrameBytes { get; init; } = 512 * 1024;

    public int MaxFrames { get; init; } = 2000;

    /// <summary>Protege contra imagens gigantes (ex.: GIF que declara 30000x30000).</summary>
    public long MaxSourcePixels { get; init; } = 4096L * 4096;

    public static ImportOptions From(AppSettings s) => new() { Rotation = s.Rotation, Fit = s.Fit, Quality = s.JpegQuality };
}

/// <summary>
/// Falha ao converter um arquivo. Guarda o texto como função do idioma: a mensagem para o usuário
/// sai de <see cref="Describe"/>; <see cref="Exception.Message"/> fica em inglês, para diagnóstico.
/// </summary>
public sealed class ImportException(Func<Texts, string> describe, Exception? inner = null)
    : Exception(describe(Texts.English), inner)
{
    public string Describe(Texts t) => describe(t);
}

/// <summary>
/// Converte GIF/PNG/JPG/BMP em quadros JPEG no tamanho da tela. Usa o codificador JPEG do GDI+,
/// o mesmo do programa original: a tela aceitou esse formato no teste com o hardware.
/// </summary>
public static class FrameImporter
{
    public static readonly string[] SupportedExtensions = [".gif", ".png", ".jpg", ".jpeg", ".bmp"];

    private const int PropertyTagFrameDelay = 0x5100;
    private const int MinQuality = 30;

    public static IReadOnlyList<AnimationFrame> Import(string path, ImportOptions options,
        IProgress<double>? progress = null, CancellationToken ct = default)
    {
        using var image = Load(path, options);
        var count = FrameCount(image);
        if (count > options.MaxFrames)
            throw new ImportException(t => t.ImportTooManyFrames(count, options.MaxFrames));
        var delays = ReadDelays(image, count);

        using var canvas = new Bitmap(options.Width, options.Height, PixelFormat.Format24bppRgb);
        var frames = new List<AnimationFrame>(count);
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (count > 1)
                image.SelectActiveFrame(FrameDimension.Time, i);
            Render(image, canvas, options.Rotation, options.Fit);
            frames.Add(new AnimationFrame(EncodeJpeg(canvas, options), delays[i]));
            progress?.Report((i + 1) / (double)count);
        }
        return frames;
    }

    /// <summary>Primeiro quadro, já enquadrado, para miniatura e pré-visualização.</summary>
    public static Bitmap RenderThumbnail(string path, int size, FitMode fit)
    {
        using var image = Load(path, new ImportOptions());
        var thumb = new Bitmap(size, size, PixelFormat.Format24bppRgb);
        Render(image, thumb, rotation: 0, fit);
        return thumb;
    }

    /// <summary>
    /// Duração de um quadro de GIF em ms. Como os navegadores, trata 0 e 10 ms como 100 ms:
    /// muitos GIFs gravam 0 contando com isso, e tocá-los "na velocidade máxima" fica errado.
    /// </summary>
    public static int NormalizeGifDelay(int centiseconds)
    {
        var ms = (long)centiseconds * 10;
        return ms <= 10 ? 100 : (int)Math.Min(ms, ushort.MaxValue);
    }

    private static Image Load(string path, ImportOptions options)
    {
        if (!SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            throw new ImportException(t => t.ImportUnsupported(string.Join(", ", SupportedExtensions)));

        Image image;
        try
        {
            image = Image.FromFile(path);
        }
        catch (Exception e) when (e is OutOfMemoryException or ArgumentException or ExternalException)
        {
            // O GDI+ lança OutOfMemoryException para arquivo de imagem inválido.
            throw new ImportException(t => t.ImportCorrupt, e);
        }
        catch (FileNotFoundException e)
        {
            throw new ImportException(t => t.ImportNotFound, e);
        }

        if ((long)image.Width * image.Height > options.MaxSourcePixels)
        {
            var (w, h) = (image.Width, image.Height);
            image.Dispose();
            throw new ImportException(t => t.ImportTooLarge(w, h));
        }
        return image;
    }

    private static int FrameCount(Image image) =>
        image.FrameDimensionsList.Contains(FrameDimension.Time.Guid) ? image.GetFrameCount(FrameDimension.Time) : 1;

    private static int[] ReadDelays(Image image, int count)
    {
        var delays = new int[count];
        byte[]? raw = null;
        if (count > 1 && image.PropertyIdList.Contains(PropertyTagFrameDelay))
            raw = image.GetPropertyItem(PropertyTagFrameDelay)?.Value;
        for (var i = 0; i < count; i++)
        {
            var cs = raw is not null && raw.Length >= (i + 1) * 4 ? BitConverter.ToInt32(raw, i * 4) : 0;
            delays[i] = NormalizeGifDelay(cs);
        }
        return delays;
    }

    /// <summary>Desenha o quadro atual da imagem no canvas, enquadrado e girado.</summary>
    private static void Render(Image image, Bitmap canvas, int rotation, FitMode fit)
    {
        int w = canvas.Width, h = canvas.Height;
        // Tamanho "lógico" antes de girar: em 90/270 largura e altura trocam.
        var sideways = rotation is 90 or 270;
        float lw = sideways ? h : w, lh = sideways ? w : h;
        var scale = fit == FitMode.Fill
            ? Math.Max(lw / image.Width, lh / image.Height)
            : Math.Min(lw / image.Width, lh / image.Height);
        float dw = image.Width * scale, dh = image.Height * scale;

        using var g = Graphics.FromImage(canvas);
        g.Clear(Color.Black);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.TranslateTransform(w / 2f, h / 2f);
        g.RotateTransform(rotation);

        using var attributes = new ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY); // evita borda escura no redimensionamento
        var dest = new[]
        {
            new PointF(-dw / 2, -dh / 2),
            new PointF(dw / 2, -dh / 2),
            new PointF(-dw / 2, dh / 2),
        };
        g.DrawImage(image, dest, new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel, attributes);
    }

    private static readonly ImageCodecInfo JpegCodec =
        ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);

    private static byte[] EncodeJpeg(Bitmap bitmap, ImportOptions options)
    {
        for (var quality = options.Quality; ; quality -= 10)
        {
            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(Encoder.Quality, (long)Math.Max(quality, MinQuality));
            using var ms = new MemoryStream();
            bitmap.Save(ms, JpegCodec, parameters);
            if (ms.Length <= options.MaxFrameBytes)
                return ms.ToArray();
            if (quality <= MinQuality)
                throw new ImportException(t => t.ImportFrameTooBig);
        }
    }
}
