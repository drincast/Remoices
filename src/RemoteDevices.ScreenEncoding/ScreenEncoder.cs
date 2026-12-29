using System.Runtime.InteropServices;
using RemoteDevices.ScreenEncoding.Native;

namespace RemoteDevices.ScreenEncoding;

/// <summary>Una imagen comprimida.</summary>
/// <param name="Data">H.264 con cabeceras de inicio. Solo es válido hasta la siguiente imagen.</param>
/// <param name="IsKeyFrame">Se puede mostrar sin conocer las anteriores.</param>
public readonly record struct EncodedPicture(ReadOnlyMemory<byte> Data, bool IsKeyFrame);

/// <summary>
/// Comprime la pantalla en H.264 con OpenH264. Se fija la calidad y no el tamaño: en una pantalla casi todo se queda quieto,
/// y así lo quieto no cuesta nada y el texto sale nítido desde la primera imagen.
/// </summary>
/// <remarks>No sirve desde varios hilos a la vez.</remarks>
public sealed unsafe class ScreenEncoder : IDisposable
{
    /// <summary>Más grande no cabe en ningún nivel de H.264 que sepa hacer OpenH264: 36 864 cuadros de 16 por 16.</summary>
    public const int MaximumBlocks = 36_864;

    /// <summary>Número más alto, imagen más pequeña y peor.</summary>
    public const int WorstQp = 42;

    private readonly int _width;
    private readonly int _height;
    private readonly FrameOutput* _output;
    private EncoderParameters _parameters;
    private byte[] _data = [];
    private nint* _encoder;

    /// <param name="width">Ancho. Debe ser par.</param>
    /// <param name="height">Alto. Debe ser par.</param>
    /// <param name="qp">Calidad inicial.</param>
    /// <param name="threads">Hilos entre los que se reparte cada imagen.</param>
    public ScreenEncoder(int width, int height, int qp, int threads)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual((width | height) & 1, 0, nameof(width));
        (_width, _height, Qp) = (width, height, qp);
        _encoder = OpenH264.Create();
        _output = (FrameOutput*)NativeMemory.AllocZeroed((nuint)sizeof(FrameOutput));
        try
        {
            int quiet = 0;
            ((delegate* unmanaged[Cdecl]<nint*, int, void*, int>)Function(OpenH264.SetOption))(_encoder, OpenH264.OptionTraceLevel, &quiet);
            _parameters = Describe(threads);
            fixed (EncoderParameters* parameters = &_parameters)
            {
                Check(((delegate* unmanaged[Cdecl]<nint*, EncoderParameters*, int>)Function(OpenH264.InitializeExt))(_encoder, parameters));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Qp { get; private set; }

    public static bool Fits(int width, int height) => (long)((width + 15) / 16) * ((height + 15) / 16) <= MaximumBlocks;

    /// <summary>Cambia la calidad desde la siguiente imagen, sin empezar de nuevo.</summary>
    public void SetQp(int qp)
    {
        if (qp == Qp)
        {
            return;
        }

        Qp = qp;
        _parameters.Layers[0].Qp = qp;
        fixed (EncoderParameters* parameters = &_parameters)
        {
            Check(((delegate* unmanaged[Cdecl]<nint*, int, void*, int>)Function(OpenH264.SetOption))(
                _encoder, OpenH264.OptionParametersExt, parameters));
        }
    }

    public EncodedPicture Encode(I420Buffer picture, bool keyFrame)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ObjectDisposedException.ThrowIf(_encoder is null, this);
        if (picture.Width != _width || picture.Height != _height)
        {
            throw new ArgumentException("La imagen tiene otro tamaño.", nameof(picture));
        }

        if (keyFrame)
        {
            Check(((delegate* unmanaged[Cdecl]<nint*, byte, int>)Function(OpenH264.ForceIntraFrame))(_encoder, 1));
        }

        var source = new SourcePicture
        {
            ColorFormat = OpenH264.I420,
            Y = picture.Y,
            U = picture.U,
            V = picture.V,
            Width = _width,
            Height = _height,
        };
        source.Strides[0] = picture.YStride;
        source.Strides[1] = source.Strides[2] = picture.ChromaStride;
        Check(((delegate* unmanaged[Cdecl]<nint*, SourcePicture*, FrameOutput*, int>)Function(OpenH264.EncodeFrame))(_encoder, &source, _output));
        return Collect();
    }

    public void Dispose()
    {
        if (_encoder is not null)
        {
            _ = ((delegate* unmanaged[Cdecl]<nint*, int>)Function(OpenH264.Uninitialize))(_encoder);
            OpenH264.Destroy(_encoder);
            _encoder = null;
            NativeMemory.Free(_output);
        }
    }

    private static void Check(int result)
    {
        if (result != 0)
        {
            throw new ScreenEncodingException($"OpenH264 falló con el código {result}.");
        }
    }

    private EncodedPicture Collect()
    {
        if (_output->FrameType == OpenH264.SkippedFrame)
        {
            return default;
        }

        int size = 0;
        for (int index = 0; index < _output->LayerCount; index++)
        {
            size += LengthOf(_output->Layers[index]);
        }

        if (_data.Length < size)
        {
            _data = GC.AllocateUninitializedArray<byte>(size + (size / 2));
        }

        int written = 0;
        for (int index = 0; index < _output->LayerCount; index++)
        {
            LayerOutput layer = _output->Layers[index];
            int length = LengthOf(layer);
            new ReadOnlySpan<byte>(layer.Data, length).CopyTo(_data.AsSpan(written));
            written += length;
        }

        return new EncodedPicture(_data.AsMemory(0, written), _output->FrameType == OpenH264.KeyFrame);
    }

    private static int LengthOf(in LayerOutput layer)
    {
        int length = 0;
        for (int nal = 0; nal < layer.NalCount; nal++)
        {
            length += layer.NalLengths[nal];
        }

        return length;
    }

    private EncoderParameters Describe(int threads)
    {
        EncoderParameters parameters;
        Check(((delegate* unmanaged[Cdecl]<nint*, EncoderParameters*, int>)Function(OpenH264.GetDefaultParams))(_encoder, &parameters));

        // Tiene un modo para pantallas que ocupa algo menos, pero tarda entre tres y cinco veces más: aquí manda el PC ajeno.
        parameters.Usage = OpenH264.CameraRealTime;
        parameters.Width = _width;
        parameters.Height = _height;
        parameters.FrameRate = 30;
        parameters.RateControl = OpenH264.RateControlOff;
        parameters.SpatialLayerCount = 1;
        parameters.TemporalLayers = 1;
        parameters.IntraPeriod = 0; // las pide el visor cuando le hacen falta
        parameters.FrameSkip = 0;
        parameters.Complexity = 0;
        parameters.Threads = (ushort)threads;
        parameters.AdaptiveQuant = 0;
        parameters.BackgroundDetection = 0;
        parameters.SceneChangeDetect = 0;
        parameters.Denoise = 0;

        ref SpatialLayer layer = ref parameters.Layers[0];
        layer.Width = _width;
        layer.Height = _height;
        layer.FrameRate = parameters.FrameRate;
        layer.Qp = Qp;
        layer.Slices.Mode = threads > 1 ? OpenH264.FixedSliceCount : 0;
        layer.Slices.Count = (uint)threads;
        layer.DescribesSignal = 1;
        layer.VideoFormat = 5; // sin especificar
        layer.DescribesColor = 1;
        layer.Primaries = layer.Transfer = layer.Matrix = OpenH264.Bt709;
        return parameters;
    }

    private nint Function(int index) => ((nint*)*_encoder)[index];
}
