using CoolerLcd.Core.Animation;

namespace CoolerLcd.Tests.Fakes;

internal sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "coolerlcd-tests", Guid.NewGuid().ToString("N"));

    public TempDir() => Directory.CreateDirectory(Path);

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); }
        catch (IOException) { }
    }
}

internal static class TestAnimations
{
    /// <summary>"JPEG" mínimo cujo 3º byte identifica o quadro (a tela falsa não decodifica).</summary>
    public static byte[] FakeJpeg(byte marker, int size = 16)
    {
        var b = new byte[size];
        b[0] = 0xFF;
        b[1] = 0xD8;
        b[2] = marker;
        b[^2] = 0xFF;
        b[^1] = 0xD9;
        return b;
    }

    /// <summary>Grava uma animação com um quadro por duração; o quadro i tem marcador <paramref name="firstMarker"/>+i.</summary>
    public static string Write(string path, int[] delays, byte firstMarker = 0)
    {
        var frames = delays.Select((d, i) => new AnimationFrame(FakeJpeg((byte)(firstMarker + i)), d)).ToList();
        using var fs = System.IO.File.Create(path);
        LcdAnimationFormat.Write(fs, 480, 480, frames);
        return path;
    }

    public static byte Marker(byte[] frame) => frame[2];
}
