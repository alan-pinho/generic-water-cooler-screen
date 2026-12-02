using System.Buffers.Binary;
using CoolerLcd.Core.Protocol;
using Microsoft.Win32.SafeHandles;

namespace CoolerLcd.Core.Animation;

/// <summary>
/// Arquivo .lcdanim: os quadros já prontos para a tela (JPEG) e a duração de cada um.
/// O trabalho pesado (decodificar o GIF, redimensionar, comprimir) acontece uma vez só, na
/// importação; o player só lê bytes do disco e manda para o USB.
///
/// Layout (little-endian):
///   0  "LCDA"           4 bytes
///   4  versão (1)       u16
///   6  largura          u16
///   8  altura           u16
///  10  nº de quadros    u32
///  14  índice: por quadro { offset u32, tamanho u32, duração ms u16, reservado u16 }
///  ..  dados JPEG
/// </summary>
public static class LcdAnimationFormat
{
    public const ushort Version = 1;
    public const int MaxFrames = 10_000;
    internal const int HeaderLength = 14;
    internal const int EntryLength = 12;
    private static ReadOnlySpan<byte> Magic => "LCDA"u8;

    public static void Write(Stream output, int width, int height, IReadOnlyList<AnimationFrame> frames)
    {
        if (frames.Count is 0 or > MaxFrames)
            throw new ArgumentException($"A animação precisa ter de 1 a {MaxFrames} quadros.", nameof(frames));
        if (width is < 1 or > ushort.MaxValue || height is < 1 or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(width));

        var header = new byte[HeaderLength + EntryLength * frames.Count];
        Magic.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(4), Version);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(6), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(8), (ushort)height);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(10), (uint)frames.Count);

        long offset = header.Length;
        for (var i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            ValidateJpeg(f.Jpeg.Span, i);
            var entry = header.AsSpan(HeaderLength + i * EntryLength);
            BinaryPrimitives.WriteUInt32LittleEndian(entry, checked((uint)offset));
            BinaryPrimitives.WriteUInt32LittleEndian(entry[4..], (uint)f.Jpeg.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(entry[8..], (ushort)Math.Clamp(f.DelayMs, 1, ushort.MaxValue));
            offset += f.Jpeg.Length;
        }

        output.Write(header);
        foreach (var f in frames)
            output.Write(f.Jpeg.Span);
    }

    private static void ValidateJpeg(ReadOnlySpan<byte> jpeg, int index)
    {
        if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8)
            throw new ArgumentException($"O quadro {index} não é JPEG.");
        if (jpeg.Length > LcdProtocol.MaxFrameBytes)
            throw new ArgumentException($"O quadro {index} passa do limite de {LcdProtocol.MaxFrameBytes} bytes.");
    }

    /// <summary>
    /// Lê e valida só o índice. O arquivo vem do disco e é tratado como não confiável: qualquer
    /// inconsistência vira <see cref="InvalidDataException"/>, nunca leitura fora do arquivo.
    /// </summary>
    public static AnimationIndex ReadIndex(ReadOnlySpan<byte> start, long fileLength)
    {
        if (start.Length < HeaderLength || !start[..4].SequenceEqual(Magic))
            throw new InvalidDataException("Não é um arquivo de animação da tela.");
        var version = BinaryPrimitives.ReadUInt16LittleEndian(start[4..]);
        if (version != Version)
            throw new InvalidDataException($"Versão {version} de animação não suportada.");
        int width = BinaryPrimitives.ReadUInt16LittleEndian(start[6..]);
        int height = BinaryPrimitives.ReadUInt16LittleEndian(start[8..]);
        var count = BinaryPrimitives.ReadUInt32LittleEndian(start[10..]);
        if (width == 0 || height == 0)
            throw new InvalidDataException("Animação sem dimensões.");
        if (count is 0 or > MaxFrames)
            throw new InvalidDataException($"Número de quadros inválido: {count}.");

        var indexEnd = HeaderLength + (long)count * EntryLength;
        if (start.Length < indexEnd)
            throw new InvalidDataException("Arquivo de animação truncado.");

        var entries = new FrameEntry[count];
        for (var i = 0; i < count; i++)
        {
            var e = start[(int)(HeaderLength + i * EntryLength)..];
            long offset = BinaryPrimitives.ReadUInt32LittleEndian(e);
            int length = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(e[4..]), int.MaxValue);
            int delay = BinaryPrimitives.ReadUInt16LittleEndian(e[8..]);
            if (offset < indexEnd || length < 4 || length > LcdProtocol.MaxFrameBytes || offset + length > fileLength)
                throw new InvalidDataException($"Quadro {i} aponta para fora do arquivo.");
            entries[i] = new FrameEntry(offset, length, Math.Max(delay, 1));
        }
        return new AnimationIndex(width, height, entries);
    }

    internal static int IndexLength(int frameCount) => HeaderLength + frameCount * EntryLength;
}

public readonly record struct AnimationFrame(ReadOnlyMemory<byte> Jpeg, int DelayMs);

public readonly record struct FrameEntry(long Offset, int Length, int DelayMs);

public sealed record AnimationIndex(int Width, int Height, FrameEntry[] Frames)
{
    public int MaxFrameLength => Frames.Max(f => f.Length);
}

/// <summary>
/// Animação aberta para tocar. Mantém só o índice na memória; cada quadro é lido do disco na
/// hora de enviar, então a RAM do player não cresce com o tamanho do GIF (o cache de arquivos do
/// Windows cuida de manter os bytes quentes).
/// </summary>
public sealed class LcdAnimationReader : IDisposable
{
    private readonly SafeFileHandle _file;
    private readonly byte[] _buffer;

    public AnimationIndex Index { get; }

    private LcdAnimationReader(SafeFileHandle file, AnimationIndex index)
    {
        _file = file;
        Index = index;
        _buffer = new byte[index.MaxFrameLength];
    }

    public static LcdAnimationReader Open(string path)
    {
        var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        try
        {
            var length = RandomAccess.GetLength(file);
            // Primeiro o cabeçalho, para saber quantos quadros ler do índice.
            var head = new byte[LcdAnimationFormat.HeaderLength];
            if (RandomAccess.Read(file, head, 0) < head.Length)
                throw new InvalidDataException("Arquivo de animação truncado.");
            var count = BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(10));
            var indexLength = LcdAnimationFormat.IndexLength((int)Math.Min(count, LcdAnimationFormat.MaxFrames + 1));
            var start = new byte[Math.Min(indexLength, length)];
            var read = RandomAccess.Read(file, start, 0);
            var index = LcdAnimationFormat.ReadIndex(start.AsSpan(0, read), length);
            return new LcdAnimationReader(file, index);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>Lê o quadro num buffer reaproveitado (válido até a próxima chamada).</summary>
    public ReadOnlySpan<byte> ReadFrame(int i)
    {
        var e = Index.Frames[i];
        var span = _buffer.AsSpan(0, e.Length);
        var read = RandomAccess.Read(_file, span, e.Offset);
        if (read != e.Length)
            throw new InvalidDataException($"Quadro {i} truncado no disco.");
        return span;
    }

    public void Dispose() => _file.Dispose();
}
