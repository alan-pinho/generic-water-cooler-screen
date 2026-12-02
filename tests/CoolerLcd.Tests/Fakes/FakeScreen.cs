using System.Buffers.Binary;
using CoolerLcd.Core.Protocol;
using CoolerLcd.Core.Usb;

namespace CoolerLcd.Tests.Fakes;

/// <summary>
/// Simula o firmware da tela 2A55:9990 do lado do USB. É rigorosa de propósito: qualquer coisa
/// que travaria a tela real (dados com tamanho diferente do anunciado, comando desconhecido,
/// quadro antes de o firmware se acomodar) falha o teste em vez de passar em silêncio.
/// </summary>
internal sealed class FakeScreen(int width = 480, int height = 480) : IUsbPipe
{
    private readonly Queue<byte[]> _toHost = new();
    private uint? _pendingTag;
    private int _pendingLength;

    public List<byte[]> Frames { get; } = [];
    public List<string> Events { get; } = [];
    public bool Disposed { get; private set; }

    /// <summary>Depois de tantos quadros, o "cabo" é desconectado.</summary>
    public int UnplugAfterFrames { get; set; } = int.MaxValue;

    /// <summary>Faz o próximo status devolver um tag diferente (fluxo dessincronizado).</summary>
    public bool CorruptNextCsw { get; set; }

    public byte FrameStatus { get; set; }

    /// <summary>Chamado a cada quadro aceito (para simular o tempo do USB).</summary>
    public Action? OnFrame { get; set; }

    public void Write(ReadOnlySpan<byte> data)
    {
        if (Disposed)
            throw new IOException("Pipe fechado.");

        if (_pendingTag is { } tag)
        {
            if (data.Length != _pendingLength)
                throw new InvalidOperationException(
                    $"Dados com {data.Length} bytes depois de anunciar {_pendingLength}: isto trava a tela real.");
            if (Frames.Count >= UnplugAfterFrames)
                throw new IOException("Dispositivo removido.");
            Frames.Add(data.ToArray());
            Events.Add("frame");
            _pendingTag = null;
            EnqueueCsw(tag, FrameStatus);
            OnFrame?.Invoke();
            return;
        }

        if (data.Length != LcdProtocol.CbwLength || BinaryPrimitives.ReadUInt32LittleEndian(data) != 0x43425355)
            throw new InvalidOperationException("Esperava um CBW de 31 bytes.");
        var cbwTag = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(data[8..]);
        var cdb = data.Slice(15, 16);

        if (cdb[..6].SequenceEqual(LcdProtocol.QueryScreenCdb))
        {
            if (data[12] != 0x80 || length != 5)
                throw new InvalidOperationException("Consulta com direção/tamanho errados.");
            Events.Add("query");
            var info = new byte[5];
            BinaryPrimitives.WriteUInt16LittleEndian(info, (ushort)width);
            BinaryPrimitives.WriteUInt16LittleEndian(info.AsSpan(2), (ushort)height);
            info[4] = 0xFF;
            _toHost.Enqueue(info);
            EnqueueCsw(cbwTag, 0);
            return;
        }

        if (cdb.SequenceEqual(LcdProtocol.BuildFrameCdb(width, height)))
        {
            if (data[12] != 0)
                throw new InvalidOperationException("Quadro com direção de leitura.");
            if (!Events.Contains("settled"))
                throw new InvalidOperationException("Quadro mandado antes de o firmware se acomodar: trava a tela real.");
            _pendingTag = cbwTag;
            _pendingLength = length;
            return;
        }

        throw new InvalidOperationException($"Comando desconhecido: {Convert.ToHexString(cdb)}");
    }

    /// <summary>O host chama isto quando faz a pausa pós-consulta.</summary>
    public void Settled() => Events.Add("settled");

    public int Read(Span<byte> buffer)
    {
        if (Disposed)
            throw new IOException("Pipe fechado.");
        if (!_toHost.TryDequeue(out var packet))
            throw new IOException("Timeout lendo da tela.");
        packet.CopyTo(buffer);
        return packet.Length;
    }

    private void EnqueueCsw(uint tag, byte status)
    {
        var csw = new byte[13];
        BinaryPrimitives.WriteUInt32LittleEndian(csw, 0x53425355);
        BinaryPrimitives.WriteUInt32LittleEndian(csw.AsSpan(4), CorruptNextCsw ? tag + 7 : tag);
        csw[12] = status;
        CorruptNextCsw = false;
        _toHost.Enqueue(csw);
    }

    public void Dispose() => Disposed = true;
}
