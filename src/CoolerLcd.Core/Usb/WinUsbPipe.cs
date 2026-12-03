using System.ComponentModel;
using System.Runtime.InteropServices;
using CoolerLcd.Core.Protocol;
using Microsoft.Win32.SafeHandles;

namespace CoolerLcd.Core.Usb;

/// <summary>
/// Fala com a tela pelo driver WinUSB (o instalado pelo Zadig), sem libusb.
/// </summary>
public sealed partial class WinUsbPipe : IUsbPipe
{
    private const byte EndpointOut = 0x01;
    private const byte EndpointIn = 0x81;
    private const uint WriteTimeoutMs = 2000; // mesmos valores do programa original
    private const uint ReadTimeoutMs = 1000;

    private readonly SafeFileHandle _file;
    private IntPtr _winUsb;

    private WinUsbPipe(SafeFileHandle file, IntPtr winUsb)
    {
        _file = file;
        _winUsb = winUsb;
    }

    /// <summary>Abre a tela. Retorna null se ela não estiver conectada.</summary>
    /// <exception cref="IOException">Tela presente mas não foi possível abrir (ex.: outro programa usando).</exception>
    public static WinUsbPipe? TryOpen()
    {
        var path = FindDevicePath();
        if (path is null)
            return null;

        var file = CreateFileW(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite,
            IntPtr.Zero, OpenExisting, FileAttributeNormal | FileFlagOverlapped, IntPtr.Zero);
        if (file.IsInvalid)
        {
            var err = Marshal.GetLastPInvokeError();
            file.Dispose();
            throw new IOException(err == ErrorAccessDenied
                ? "A tela está em uso por outro programa (feche o WebBrowserV22Port2020)."
                : $"Não foi possível abrir a tela: {new Win32Exception(err).Message}");
        }

        if (!WinUsb_Initialize(file, out var winUsb))
        {
            var err = Marshal.GetLastPInvokeError();
            file.Dispose();
            throw new IOException($"Falha ao iniciar o WinUSB (o driver está instalado?): {new Win32Exception(err).Message}");
        }

        var pipe = new WinUsbPipe(file, winUsb);
        pipe.SetTimeout(EndpointOut, WriteTimeoutMs);
        pipe.SetTimeout(EndpointIn, ReadTimeoutMs);
        return pipe;
    }

    public void Write(ReadOnlySpan<byte> data)
    {
        unsafe
        {
            fixed (byte* p = data)
            {
                var address = (nint)p;
                var length = (uint)data.Length;
                var written = StallRecovery.Run(
                    (out uint n, out int error) =>
                    {
                        var ok = WinUsb_WritePipe(_winUsb, EndpointOut, (byte*)address, length, out n, IntPtr.Zero);
                        error = ok ? 0 : Marshal.GetLastPInvokeError();
                        return ok;
                    },
                    () => WinUsb_ResetPipe(_winUsb, EndpointOut),
                    "Falha ao enviar para a tela");
                if (written != length)
                    throw new IOException($"Envio incompleto: {written} de {length} bytes.");
            }
        }
    }

    public int Read(Span<byte> buffer)
    {
        unsafe
        {
            fixed (byte* p = buffer)
            {
                var address = (nint)p;
                var length = (uint)buffer.Length;
                return (int)StallRecovery.Run(
                    (out uint n, out int error) =>
                    {
                        var ok = WinUsb_ReadPipe(_winUsb, EndpointIn, (byte*)address, length, out n, IntPtr.Zero);
                        error = ok ? 0 : Marshal.GetLastPInvokeError();
                        return ok;
                    },
                    () => WinUsb_ResetPipe(_winUsb, EndpointIn),
                    "Falha ao ler da tela");
            }
        }
    }

    public void Dispose()
    {
        if (_winUsb != IntPtr.Zero)
        {
            WinUsb_Free(_winUsb);
            _winUsb = IntPtr.Zero;
        }
        _file.Dispose();
    }

    private void SetTimeout(byte endpoint, uint ms)
    {
        if (!WinUsb_SetPipePolicy(_winUsb, endpoint, PipeTransferTimeout, sizeof(uint), ref ms))
            throw LastError("Falha ao configurar o timeout USB");
    }

    private static IOException LastError(string what)
    {
        var err = Marshal.GetLastPInvokeError();
        return new IOException($"{what}: {new Win32Exception(err).Message}");
    }

    /// <summary>Procura a tela entre as interfaces de dispositivo USB presentes.</summary>
    private static string? FindDevicePath()
    {
        var match = $"vid_{LcdProtocol.VendorId:x4}&pid_{LcdProtocol.ProductId:x4}";
        var usbDeviceClass = GuidDevInterfaceUsbDevice;
        var set = SetupDiGetClassDevsW(ref usbDeviceClass, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (set == InvalidHandle)
            return null;
        try
        {
            var data = new SpDeviceInterfaceData { CbSize = Marshal.SizeOf<SpDeviceInterfaceData>() };
            for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref usbDeviceClass, i, ref data); i++)
            {
                SetupDiGetDeviceInterfaceDetailW(set, ref data, IntPtr.Zero, 0, out var needed, IntPtr.Zero);
                if (needed == 0)
                    continue;
                var buffer = Marshal.AllocHGlobal((int)needed);
                try
                {
                    // cbSize da struct SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 em 64 bits, 6 em 32 bits.
                    Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetailW(set, ref data, buffer, needed, out _, IntPtr.Zero))
                        continue;
                    var path = Marshal.PtrToStringUni(buffer + 4);
                    if (path is not null && path.Contains(match, StringComparison.OrdinalIgnoreCase))
                        return path;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            return null;
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }

    // ---- Win32 ----

    private static readonly Guid GuidDevInterfaceUsbDevice = new("A5DCBF10-6530-11D2-901F-00C04FB951ED");
    private static readonly IntPtr InvalidHandle = new(-1);
    private const uint DigcfPresent = 0x02;
    private const uint DigcfDeviceInterface = 0x10;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x1;
    private const uint FileShareWrite = 0x2;
    private const uint OpenExisting = 3;
    private const uint FileAttributeNormal = 0x80;
    private const uint FileFlagOverlapped = 0x40000000;
    private const uint PipeTransferTimeout = 0x03;
    private const int ErrorAccessDenied = 5;

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public int CbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [LibraryImport("setupapi.dll", SetLastError = true)]
    private static partial IntPtr SetupDiGetClassDevsW(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData,
        ref Guid interfaceClassGuid, uint memberIndex, ref SpDeviceInterfaceData deviceInterfaceData);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiGetDeviceInterfaceDetailW(IntPtr deviceInfoSet,
        ref SpDeviceInterfaceData deviceInterfaceData, IntPtr detailData, uint detailDataSize,
        out uint requiredSize, IntPtr deviceInfoData);

    [LibraryImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(string fileName, uint access, uint share,
        IntPtr security, uint creation, uint flags, IntPtr template);

    [LibraryImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinUsb_Initialize(SafeFileHandle deviceHandle, out IntPtr interfaceHandle);

    [LibraryImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinUsb_Free(IntPtr interfaceHandle);

    [LibraryImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool WinUsb_WritePipe(IntPtr interfaceHandle, byte pipeId, byte* buffer,
        uint length, out uint transferred, IntPtr overlapped);

    [LibraryImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool WinUsb_ReadPipe(IntPtr interfaceHandle, byte pipeId, byte* buffer,
        uint length, out uint transferred, IntPtr overlapped);

    /// <summary>Limpa o STALL do endpoint (CLEAR_FEATURE ENDPOINT_HALT) e zera o toggle de dados.</summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinUsb_ResetPipe(IntPtr interfaceHandle, byte pipeId);

    [LibraryImport("winusb.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool WinUsb_SetPipePolicy(IntPtr interfaceHandle, byte pipeId, uint policyType,
        uint valueLength, ref uint value);
}
