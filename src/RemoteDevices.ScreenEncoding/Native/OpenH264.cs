using System.Runtime.InteropServices;

namespace RemoteDevices.ScreenEncoding.Native;

/// <summary>Las dos funciones que exporta OpenH264 para comprimir. Lo demás se llama por la tabla de funciones del objeto.</summary>
internal static unsafe class OpenH264
{
    public const int CameraRealTime = 0;
    public const int RateControlOff = -1;
    public const int FixedSliceCount = 1;
    public const int I420 = 23;
    public const int Bt709 = 1;
    public const int OptionParametersExt = 3;
    public const int OptionTraceLevel = 25;
    public const int KeyFrame = 1;
    public const int SkippedFrame = 4;

    // Orden de ISVCEncoderVtbl, en codec_api.h.
    public const int InitializeExt = 1;
    public const int GetDefaultParams = 2;
    public const int Uninitialize = 3;
    public const int EncodeFrame = 4;
    public const int ForceIntraFrame = 6;
    public const int SetOption = 7;

    private static readonly nint _library = Load();

    private static readonly delegate* unmanaged[Cdecl]<nint**, int> _create =
        (delegate* unmanaged[Cdecl]<nint**, int>)NativeLibrary.GetExport(_library, "WelsCreateSVCEncoder");

    private static readonly delegate* unmanaged[Cdecl]<nint*, void> _destroy =
        (delegate* unmanaged[Cdecl]<nint*, void>)NativeLibrary.GetExport(_library, "WelsDestroySVCEncoder");

    public static nint* Create()
    {
        nint* encoder;
        return _create(&encoder) == 0 && encoder is not null ? encoder : throw new ScreenEncodingException("OpenH264 no pudo empezar.");
    }

    public static void Destroy(nint* encoder) => _destroy(encoder);

    private static nint Load()
    {
        // Siempre la que viene con el programa, nunca otra del sistema.
        string path = Path.Combine(
            AppContext.BaseDirectory, "native", OperatingSystem.IsWindows() ? "openh264.dll" : "libopenh264.so.8");
        try
        {
            return NativeLibrary.Load(path);
        }
        catch (Exception error) when (error is DllNotFoundException or BadImageFormatException)
        {
            throw new ScreenEncodingException($"No se pudo cargar {path}.", error);
        }
    }
}
