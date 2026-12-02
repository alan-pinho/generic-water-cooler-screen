using System.Buffers.Binary;
using CoolerLcd.Core.Animation;
using CoolerLcd.Tests.Fakes;
using static CoolerLcd.Tests.Fakes.TestAnimations;

namespace CoolerLcd.Tests.Animation;

/// <summary>
/// O .lcdanim é lido do disco pelo player sem supervisão; um arquivo estragado (disco cheio,
/// edição manual, gravação interrompida) tem de virar erro claro, nunca leitura fora do arquivo
/// nem alocação gigante.
/// </summary>
public sealed class LcdAnimationFormatTests : IDisposable
{
    private readonly TempDir _dir = new();

    [Fact]
    public void GravarELer_PreservaQuadrosEDuracoes()
    {
        var path = TestAnimations.Write(_dir.File("a.lcdanim"), [50, 100, 2000], firstMarker: 10);

        using var reader = LcdAnimationReader.Open(path);

        Assert.Equal(480, reader.Index.Width);
        Assert.Equal([50, 100, 2000], reader.Index.Frames.Select(f => f.DelayMs));
        Assert.Equal([10, 11, 12], Enumerable.Range(0, 3).Select(i => reader.ReadFrame(i)[2]));
    }

    [Fact]
    public void Abrir_ArquivoQueNaoEAnimacao_InvalidData()
    {
        File.WriteAllText(_dir.File("x.lcdanim"), "isto é um texto qualquer, não uma animação");

        Assert.Throws<InvalidDataException>(() => LcdAnimationReader.Open(_dir.File("x.lcdanim")));
    }

    [Fact]
    public void Abrir_ArquivoTruncado_InvalidData()
    {
        var path = TestAnimations.Write(_dir.File("a.lcdanim"), [50, 50, 50]);
        var bytes = File.ReadAllBytes(path);
        File.WriteAllBytes(path, bytes[..^5]); // gravação interrompida

        Assert.Throws<InvalidDataException>(() => LcdAnimationReader.Open(path));
    }

    [Fact]
    public void Abrir_IndiceApontandoParaForaDoArquivo_InvalidData()
    {
        var path = TestAnimations.Write(_dir.File("a.lcdanim"), [50]);
        var bytes = File.ReadAllBytes(path);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(14), 0x7FFF_0000); // offset do quadro 0
        File.WriteAllBytes(path, bytes);

        Assert.Throws<InvalidDataException>(() => LcdAnimationReader.Open(path));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(uint.MaxValue)] // não pode tentar alocar 4 bilhões de entradas
    public void Abrir_NumeroDeQuadrosAbsurdo_InvalidData(uint count)
    {
        var path = TestAnimations.Write(_dir.File("a.lcdanim"), [50]);
        var bytes = File.ReadAllBytes(path);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(10), count);
        File.WriteAllBytes(path, bytes);

        Assert.Throws<InvalidDataException>(() => LcdAnimationReader.Open(path));
    }

    [Fact]
    public void Gravar_SemQuadros_Recusa() =>
        Assert.Throws<ArgumentException>(() => LcdAnimationFormat.Write(Stream.Null, 480, 480, []));

    [Fact]
    public void Gravar_QuadroQueNaoEJpeg_Recusa() =>
        Assert.Throws<ArgumentException>(() =>
            LcdAnimationFormat.Write(Stream.Null, 480, 480, [new AnimationFrame(new byte[] { 1, 2, 3, 4 }, 50)]));

    [Fact]
    public void Abrir_ArquivoAbertoPodeSerApagadoESubstituido_EOLeitorAntigoContinuaLendo()
    {
        // A janela reconverte a biblioteca (ex.: mudou a rotação) enquanto o player está tocando:
        // o player tem de continuar no arquivo antigo até receber o reload.
        var path = TestAnimations.Write(_dir.File("a.lcdanim"), [50], firstMarker: 1);
        using var reader = LcdAnimationReader.Open(path);
        var replacement = TestAnimations.Write(_dir.File("b.lcdanim"), [70]);

        File.Delete(path);
        File.Move(replacement, path);

        Assert.Equal(1, reader.ReadFrame(0)[2]);
        using var reopened = LcdAnimationReader.Open(path);
        Assert.Equal(70, reopened.Index.Frames[0].DelayMs);
    }

    public void Dispose() => _dir.Dispose();
}
