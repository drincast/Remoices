using System.Runtime.InteropServices;

namespace RemoteDevices.Agent.Windows.Native;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct OutputDescription
{
    public fixed char Device[32];
    public Rect Area;
    public int IsAttached;
    public int Rotation;
    public nint Monitor;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DuplicationDescription
{
    public const int NotRotated = 1;

    public int Width;
    public int Height;
    public uint RefreshNumerator;
    public uint RefreshDenominator;
    public int Format;
    public int ScanlineOrdering;
    public int Scaling;
    public int Rotation;
    public int IsInSystemMemory;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DuplicatedFrame
{
    public long LastPresentTime;
    public long LastMouseUpdateTime;
    public uint AccumulatedFrames;
    public int RectsCoalesced;
    public int ProtectedContentMaskedOut;
    public int PointerX;
    public int PointerY;
    public int PointerVisible;
    public uint TotalMetadataBufferSize;
    public uint PointerShapeBufferSize;
}

[StructLayout(LayoutKind.Sequential)]
internal struct TextureDescription
{
    public const int FormatBgra = 87;
    public const int UsageStaging = 3;
    public const uint CpuRead = 0x20000;

    public int Width;
    public int Height;
    public uint MipLevels;
    public uint ArraySize;
    public int Format;
    public uint SampleCount;
    public uint SampleQuality;
    public int Usage;
    public uint BindFlags;
    public uint CpuAccess;
    public uint MiscFlags;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MappedTexture
{
    public nint Data;
    public int RowPitch;
    public int DepthPitch;
}

/// <summary>
/// Las pocas funciones de Direct3D y DXGI que hacen falta para copiar la pantalla. Son objetos COM: cada función se llama por su
/// puesto en la tabla del objeto, y los puestos salen de las cabeceras de Windows.
/// </summary>
internal static unsafe partial class Direct3D
{
    public const int NotFound = unchecked((int)0x887A0002);
    public const int WaitTimeout = unchecked((int)0x887A0027);
    public const int AccessLost = unchecked((int)0x887A0026);
    public const int AccessDenied = unchecked((int)0x80070005);

    private static readonly Guid _factoryId = new("770aae78-f26f-4dba-a829-253c83d1b387");
    private static readonly Guid _output1Id = new("00cddea8-939b-4b83-a340-a685226666cc");
    private static readonly Guid _textureId = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    public static int CreateFactory(out nint factory) => CreateDXGIFactory1(_factoryId, out factory);

    public static int CreateDevice(nint adapter, out nint device, out nint context)
    {
        const int DriverUnknown = 0; // obligatorio cuando se dice el adaptador
        const uint SdkVersion = 7;
        return D3D11CreateDevice(adapter, DriverUnknown, 0, 0, 0, 0, SdkVersion, out device, 0, out context);
    }

    public static int EnumAdapters(nint factory, uint index, out nint adapter) => Next(factory, 12, index, out adapter);

    public static int EnumOutputs(nint adapter, uint index, out nint output) => Next(adapter, 7, index, out output);

    public static int GetDescription(nint output, out OutputDescription description)
    {
        fixed (OutputDescription* target = &description)
        {
            return ((delegate* unmanaged<nint, void*, int>)Method(output, 7))(output, target);
        }
    }

    public static int DuplicateOutput(nint output, nint device, out nint duplication)
    {
        duplication = 0;
        int result = QueryInterface(output, _output1Id, out nint output1);
        if (result < 0)
        {
            return result;
        }

        fixed (nint* target = &duplication)
        {
            result = ((delegate* unmanaged<nint, nint, nint*, int>)Method(output1, 22))(output1, device, target);
        }

        Release(output1);
        return result;
    }

    public static DuplicationDescription GetDuplicationDescription(nint duplication)
    {
        DuplicationDescription description;
        ((delegate* unmanaged<nint, void*, void>)Method(duplication, 7))(duplication, &description);
        return description;
    }

    public static int AcquireNextFrame(nint duplication, uint milliseconds, out DuplicatedFrame frame, out nint resource)
    {
        fixed (DuplicatedFrame* info = &frame)
        fixed (nint* target = &resource)
        {
            return ((delegate* unmanaged<nint, uint, void*, nint*, int>)Method(duplication, 8))(duplication, milliseconds, info, target);
        }
    }

    public static int ReleaseFrame(nint duplication) => ((delegate* unmanaged<nint, int>)Method(duplication, 14))(duplication);

    public static int CreateTexture(nint device, in TextureDescription description, out nint texture)
    {
        fixed (TextureDescription* source = &description)
        fixed (nint* target = &texture)
        {
            return ((delegate* unmanaged<nint, void*, void*, nint*, int>)Method(device, 5))(device, source, null, target);
        }
    }

    public static int AsTexture(nint resource, out nint texture) => QueryInterface(resource, _textureId, out texture);

    public static void Copy(nint context, nint target, nint source) =>
        ((delegate* unmanaged<nint, nint, nint, void>)Method(context, 47))(context, target, source);

    public static int MapForReading(nint context, nint texture, out MappedTexture mapped)
    {
        const int Read = 1;
        fixed (MappedTexture* target = &mapped)
        {
            return ((delegate* unmanaged<nint, nint, uint, int, uint, void*, int>)Method(context, 14))(context, texture, 0, Read, 0, target);
        }
    }

    public static void Unmap(nint context, nint texture) =>
        ((delegate* unmanaged<nint, nint, uint, void>)Method(context, 15))(context, texture, 0);

    public static void Release(nint instance)
    {
        if (instance != 0)
        {
            ((delegate* unmanaged<nint, uint>)Method(instance, 2))(instance);
        }
    }

    private static int QueryInterface(nint instance, Guid id, out nint result)
    {
        fixed (nint* target = &result)
        {
            return ((delegate* unmanaged<nint, Guid*, nint*, int>)Method(instance, 0))(instance, &id, target);
        }
    }

    private static int Next(nint instance, int method, uint index, out nint result)
    {
        fixed (nint* target = &result)
        {
            return ((delegate* unmanaged<nint, uint, nint*, int>)Method(instance, method))(instance, index, target);
        }
    }

    private static void* Method(nint instance, int index) => (*(void***)instance)[index];

    [LibraryImport("dxgi")]
    private static partial int CreateDXGIFactory1(in Guid id, out nint factory);

    [LibraryImport("d3d11")]
    private static partial int D3D11CreateDevice(
        nint adapter, int driver, nint software, uint flags, nint levels, uint levelCount, uint sdkVersion,
        out nint device, nint level, out nint context);
}
