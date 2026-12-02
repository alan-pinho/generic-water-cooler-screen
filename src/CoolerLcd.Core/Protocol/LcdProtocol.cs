using System.Buffers.Binary;

namespace CoolerLcd.Core.Protocol;

/// <summary>
/// Protocolo da tela 2A55:9990 ("QTKeJi SmatCool", 480x480), obtido por engenharia reversa do
/// WebBrowserV22Port2020.exe e confirmado capturando o tráfego dele.
///
/// O formato imita o USB Mass Storage Bulk-Only: um CBW de 31 bytes, a fase de dados e um CSW de
/// 13 bytes. Comandos são CDBs proprietários começando em 0xCD.
///
/// Os comandos de gravação na flash (FB D8 / FB D9 / FB DA) existem no firmware mas NÃO são
/// usados aqui de propósito: um erro neles pode apagar o firmware da tela.
/// </summary>
public static class LcdProtocol
{
    public const ushort VendorId = 0x2A55;
    public const ushort ProductId = 0x9990;

    public const int CbwLength = 31;
    public const int CswLength = 13;
    public const int ScreenInfoLength = 5;

    /// <summary>O programa original aloca 2 MB para o JPEG; acima disso ele recusa o quadro.</summary>
    public const int MaxFrameBytes = 2 * 1024 * 1024;

    /// <summary>
    /// Depois da consulta de tamanho o firmware precisa de um tempo antes do primeiro quadro.
    /// O original espera 1 s. Mandar o quadro antes disso dessincroniza o firmware, que passa a
    /// tratar o JPEG como comandos e trava até ser desligado da energia.
    /// </summary>
    public const int SettleAfterQueryMs = 1000;

    private const uint CbwSignature = 0x43425355; // "USBC"
    private const uint CswSignature = 0x53425355; // "USBS"
    private const byte DirectionIn = 0x80;

    public static ReadOnlySpan<byte> QueryScreenCdb => [0xCD, 0, 0, 0, 0, 0x03];

    public static byte[] BuildCbw(uint tag, uint dataLength, bool dataIn, ReadOnlySpan<byte> cdb)
    {
        if (cdb.Length is 0 or > 16)
            throw new ArgumentException("O CDB tem de ter entre 1 e 16 bytes.", nameof(cdb));

        var cbw = new byte[CbwLength];
        BinaryPrimitives.WriteUInt32LittleEndian(cbw.AsSpan(0), CbwSignature);
        BinaryPrimitives.WriteUInt32LittleEndian(cbw.AsSpan(4), tag);
        BinaryPrimitives.WriteUInt32LittleEndian(cbw.AsSpan(8), dataLength);
        cbw[12] = dataIn ? DirectionIn : (byte)0;
        cbw[13] = 0;  // LUN
        cbw[14] = 16; // tamanho do CDB: o original manda sempre 16
        cdb.CopyTo(cbw.AsSpan(15));
        return cbw;
    }

    /// <summary>CDB de "desenhar JPEG na janela (0,0)-(w-1,h-1)".</summary>
    public static byte[] BuildFrameCdb(int width, int height)
    {
        if (width is < 1 or > 0x10000 || height is < 1 or > 0x10000)
            throw new ArgumentOutOfRangeException(nameof(width), "Dimensões de tela inválidas.");

        var cdb = new byte[16];
        cdb[0] = 0xCD;
        cdb[5] = 0x06;
        cdb[6] = 0x30;
        // bytes 7..10: x0 e y0 = 0
        BinaryPrimitives.WriteUInt16LittleEndian(cdb.AsSpan(11), (ushort)(width - 1));
        BinaryPrimitives.WriteUInt16LittleEndian(cdb.AsSpan(13), (ushort)(height - 1));
        return cdb;
    }

    /// <summary>
    /// Valida o CSW. Assinatura ou tag errados significam que o fluxo dessincronizou: a única
    /// saída segura é fechar e reconectar, nunca continuar mandando dados.
    /// </summary>
    public static byte ParseCsw(ReadOnlySpan<byte> csw, uint expectedTag)
    {
        if (csw.Length != CswLength)
            throw new LcdProtocolException($"Resposta de status com {csw.Length} bytes (esperado {CswLength}).");
        if (BinaryPrimitives.ReadUInt32LittleEndian(csw) != CswSignature)
            throw new LcdProtocolException("Resposta de status sem a assinatura USBS: fluxo dessincronizado.");
        var tag = BinaryPrimitives.ReadUInt32LittleEndian(csw[4..]);
        if (tag != expectedTag)
            throw new LcdProtocolException($"Resposta de status do comando {tag}, esperado {expectedTag}.");
        return csw[12];
    }

    public static ScreenSize ParseScreenInfo(ReadOnlySpan<byte> info)
    {
        if (info.Length != ScreenInfoLength)
            throw new LcdProtocolException($"Informação de tela com {info.Length} bytes (esperado {ScreenInfoLength}).");
        int w = BinaryPrimitives.ReadUInt16LittleEndian(info);
        int h = BinaryPrimitives.ReadUInt16LittleEndian(info[2..]);
        if (w is 0 or > 4096 || h is 0 or > 4096)
            throw new LcdProtocolException($"Tamanho de tela implausível: {w}x{h}.");
        return new ScreenSize(w, h);
    }
}

public readonly record struct ScreenSize(int Width, int Height)
{
    public override string ToString() => $"{Width}x{Height}";
}

public sealed class LcdProtocolException(string message) : IOException(message);
