using System.Drawing;
using System.Drawing.Imaging;
using CoolerLcd.Core.Settings;
using CoolerLcd.Manager.Imaging;
using CoolerLcd.Tests.Fakes;

namespace CoolerLcd.Tests.Imaging;

/// <summary>Integração com o GDI+ de verdade: decodifica, redimensiona e codifica imagens reais.</summary>
public sealed class FrameImporterTests : IDisposable
{
    private static readonly string ThreeFrameGif = Path.Combine(AppContext.BaseDirectory, "Assets", "tres-quadros.gif");
    private readonly TempDir _dir = new();

    [Fact]
    public void Import_GifAnimado_TrazTodosOsQuadrosComSuasDuracoes()
    {
        // O GIF de teste tem 50 ms, 0 ms e 200 ms; 0 ms toca como 100 ms, igual nos navegadores.
        var frames = FrameImporter.Import(ThreeFrameGif, new ImportOptions());

        Assert.Equal([50, 100, 200], frames.Select(f => f.DelayMs));
    }

    [Fact]
    public void Import_QuadrosTemOMesmoFormatoJpegQueATelaAceitou()
    {
        // SOF0 capturado do programa original: baseline, 480x480, 3 componentes, subamostragem 4:2:0.
        // A tela usa um decodificador simples; outro formato pode não aparecer.
        var frames = FrameImporter.Import(ThreeFrameGif, new ImportOptions());

        foreach (var f in frames)
            Assert.Equal("0801E001E003012200021101031101", Convert.ToHexString(Segment(f.Jpeg.ToArray(), 0xC0)));
    }

    [Fact]
    public void Import_PreservaAsCoresDeCadaQuadro()
    {
        var frames = FrameImporter.Import(ThreeFrameGif, new ImportOptions());

        Assert.Equal(KnownColor.Red, Dominant(Center(frames[0].Jpeg.ToArray())));
        Assert.Equal(KnownColor.Lime, Dominant(Center(frames[1].Jpeg.ToArray())));
        Assert.Equal(KnownColor.Blue, Dominant(Center(frames[2].Jpeg.ToArray())));
    }

    [Fact]
    public void Import_Preencher_NaoDeixaBordaPretaEmImagemRetangular()
    {
        var frames = FrameImporter.Import(ThreeFrameGif, new ImportOptions { Fit = FitMode.Fill });

        using var bmp = Decode(frames[0].Jpeg.ToArray());
        Assert.True(bmp.GetPixel(240, 5).R > 200);
    }

    [Fact]
    public void Import_MostrarInteira_DeixaFaixasPretasEmCimaEEmbaixo()
    {
        // GIF 60x40 (3:2) numa tela quadrada: sobra 1/6 da altura em cima e embaixo.
        var frames = FrameImporter.Import(ThreeFrameGif, new ImportOptions { Fit = FitMode.Fit });

        using var bmp = Decode(frames[0].Jpeg.ToArray());
        Assert.True(Brightness(bmp.GetPixel(240, 5)) < 30);
        Assert.True(bmp.GetPixel(240, 240).R > 200);
    }

    [Theory]
    [InlineData(0, 120, 120)]   // sem rotação: o canto branco fica em cima à esquerda
    [InlineData(90, 360, 120)]  // 90° horário: vai para cima à direita
    [InlineData(180, 360, 360)]
    [InlineData(270, 120, 360)]
    public void Import_Rotacao_GiraNoSentidoHorario(int rotation, int x, int y)
    {
        var path = _dir.File("canto.png");
        using (var src = new Bitmap(40, 40))
        {
            using var g = Graphics.FromImage(src);
            g.Clear(Color.Black);
            g.FillRectangle(Brushes.White, 0, 0, 20, 20);
            src.Save(path, ImageFormat.Png);
        }

        var frames = FrameImporter.Import(path, new ImportOptions { Rotation = rotation });

        using var bmp = Decode(frames[0].Jpeg.ToArray());
        Assert.True(Brightness(bmp.GetPixel(x, y)) > 220, $"esperava branco em ({x},{y})");
    }

    [Fact]
    public void Import_ImagemParada_ViraUmQuadroSo()
    {
        var path = _dir.File("foto.png");
        using (var src = new Bitmap(100, 100))
            src.Save(path, ImageFormat.Png);

        Assert.Single(FrameImporter.Import(path, new ImportOptions()));
    }

    [Fact]
    public void Import_QuadroPesado_ReduzQualidadeAteCaberNoLimite()
    {
        var path = Noise(_dir.File("ruido.png"));

        var frames = FrameImporter.Import(path, new ImportOptions { MaxFrameBytes = 80_000 });

        Assert.True(frames[0].Jpeg.Length <= 80_000, $"{frames[0].Jpeg.Length} bytes");
    }

    [Fact]
    public void Import_LimiteImpossivelDeAtingir_ErroClaro()
    {
        var path = Noise(_dir.File("ruido.png"));

        Assert.Throws<ImportException>(() => FrameImporter.Import(path, new ImportOptions { MaxFrameBytes = 2_000 }));
    }

    [Fact]
    public void Import_ArquivoComExtensaoDeImagemMasConteudoInvalido_ErroClaro()
    {
        var path = _dir.File("falso.gif");
        File.WriteAllText(path, "não sou um gif");

        Assert.Throws<ImportException>(() => FrameImporter.Import(path, new ImportOptions()));
    }

    [Fact]
    public void Import_FormatoNaoSuportado_ErroClaro()
    {
        var path = _dir.File("video.mp4");
        File.WriteAllBytes(path, [0, 0, 0, 0x18]);

        var e = Assert.Throws<ImportException>(() => FrameImporter.Import(path, new ImportOptions()));
        Assert.Contains(".gif", e.Message);
    }

    [Fact]
    public void Import_ImagemComMaisPixelsQueOPermitido_Recusa() =>
        Assert.Throws<ImportException>(() =>
            FrameImporter.Import(ThreeFrameGif, new ImportOptions { MaxSourcePixels = 60 * 40 - 1 }));

    [Fact]
    public void Import_GifComMaisQuadrosQueOLimite_Recusa() =>
        Assert.Throws<ImportException>(() => FrameImporter.Import(ThreeFrameGif, new ImportOptions { MaxFrames = 2 }));

    [Fact]
    public void Import_Cancelado_InterrompeAConversao() =>
        Assert.Throws<OperationCanceledException>(() =>
            FrameImporter.Import(ThreeFrameGif, new ImportOptions(), ct: new CancellationToken(canceled: true)));

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 100)]
    [InlineData(2, 20)]
    [InlineData(5, 50)]
    [InlineData(100_000, 65_535)]
    [InlineData(-3, 100)]
    public void NormalizeGifDelay_SegueAConvencaoDosNavegadores(int centiseconds, int expectedMs) =>
        Assert.Equal(expectedMs, FrameImporter.NormalizeGifDelay(centiseconds));

    // ---- helpers ----

    private static Bitmap Decode(byte[] jpeg)
    {
        using var ms = new MemoryStream(jpeg);
        using var img = Image.FromStream(ms);
        Assert.Equal(new Size(480, 480), img.Size);
        return new Bitmap(img);
    }

    private static Color Center(byte[] jpeg)
    {
        using var bmp = Decode(jpeg);
        return bmp.GetPixel(240, 240);
    }

    private static KnownColor Dominant(Color c) =>
        c.R > 200 && c.G < 60 && c.B < 60 ? KnownColor.Red
        : c.G > 200 && c.R < 60 && c.B < 60 ? KnownColor.Lime
        : c.B > 200 && c.R < 60 && c.G < 60 ? KnownColor.Blue
        : KnownColor.Transparent;

    private static int Brightness(Color c) => (c.R + c.G + c.B) / 3;

    private static byte[] Segment(byte[] jpeg, byte marker)
    {
        for (var i = 2; i + 4 < jpeg.Length;)
        {
            var m = jpeg[i + 1];
            var len = (jpeg[i + 2] << 8) | jpeg[i + 3];
            if (m == marker)
                return jpeg[(i + 4)..(i + 2 + len)];
            i += 2 + len;
        }
        throw new InvalidOperationException($"Segmento {marker:X2} não encontrado.");
    }

    private static string Noise(string path)
    {
        var rnd = new Random(42); // semente fixa: teste determinístico
        using var bmp = new Bitmap(480, 480);
        for (var y = 0; y < 480; y++)
            for (var x = 0; x < 480; x++)
                bmp.SetPixel(x, y, Color.FromArgb(rnd.Next(256), rnd.Next(256), rnd.Next(256)));
        bmp.Save(path, ImageFormat.Png);
        return path;
    }

    public void Dispose() => _dir.Dispose();
}
