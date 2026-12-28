using System.Runtime.Intrinsics;

namespace RemoteDevices.Video;

/// <summary>
/// Pasa una imagen YUV a los píxeles BGRA que dibuja la ventana. Hace 16 píxeles a la vez con las
/// instrucciones vectoriales del procesador, porque recorre todos los píxeles de cada fotograma.
/// </summary>
public static unsafe class BgraConverter
{
    private const int Step = 16;

    /// <summary>Convierte la imagen entera.</summary>
    /// <param name="picture">Imagen de origen.</param>
    /// <param name="target">Primer píxel de destino, con sitio para ancho × alto.</param>
    /// <param name="targetStride">Bytes entre una fila de destino y la siguiente.</param>
    public static void Convert(in YuvPicture picture, byte* target, int targetStride)
    {
        Coefficients scale = Coefficients.For(picture.Matrix, picture.FullRange);
        YuvPlanes planes = picture.Planes;
        for (int row = 0; row < picture.Height; row++)
        {
            ConvertRow(
                planes.Y + ((nint)row * planes.YStride),
                planes.U + ((nint)(row / 2) * planes.UStride),
                planes.V + ((nint)(row / 2) * planes.VStride),
                (uint*)(target + ((nint)row * targetStride)),
                picture.Width,
                scale);
        }
    }

    private static void ConvertRow(byte* y, byte* u, byte* v, uint* target, int width, in Coefficients scale)
    {
        int x = 0;
        for (; x <= width - Step; x += Step)
        {
            ConvertStep(y + x, u + (x / 2), v + (x / 2), target + x, scale);
        }

        int rest = width - x;
        if (rest > 0)
        {
            // Los últimos píxeles pasan por una copia, para no leer ni escribir fuera de la fila.
            byte* source = stackalloc byte[Step * 2];
            uint* pixels = stackalloc uint[Step];
            Buffer.MemoryCopy(y + x, source, Step, rest);
            Buffer.MemoryCopy(u + (x / 2), source + Step, Step / 2, (rest + 1) / 2);
            Buffer.MemoryCopy(v + (x / 2), source + Step + (Step / 2), Step / 2, (rest + 1) / 2);
            ConvertStep(source, source + Step, source + Step + (Step / 2), pixels, scale);
            Buffer.MemoryCopy(pixels, target + x, rest * sizeof(uint), rest * sizeof(uint));
        }
    }

    // Cuentas con enteros de 16 bits y 6 bits de decimales. Las sumas se topan en vez de desbordarse.
    private static void ConvertStep(byte* y, byte* u, byte* v, uint* target, in Coefficients scale)
    {
        Vector256<ushort> brightness = Vector256.WidenLower(Vector128.Load(y).ToVector256Unsafe());
        brightness = Vector256.SubtractSaturate(brightness, Vector256.Create(scale.Black));
        Vector256<short> luma = ((brightness * Vector256.Create(scale.Luma)) >>> 1).AsInt16() + Vector256.Create((short)32);
        Vector256<short> blueness = Chroma(u);
        Vector256<short> redness = Chroma(v);

        Vector256<short> blue = Vector256.AddSaturate(luma, blueness * Vector256.Create(scale.BlueFromU));
        Vector256<short> green = Vector256.SubtractSaturate(
            luma, (blueness * Vector256.Create(scale.GreenFromU)) + (redness * Vector256.Create(scale.GreenFromV)));
        Vector256<short> red = Vector256.AddSaturate(luma, redness * Vector256.Create(scale.RedFromV));

        Vector256<ushort> blueGreen = ToByte(blue) | (ToByte(green) << 8);
        Vector256<ushort> redAlpha = ToByte(red) | Vector256.Create((ushort)0xFF00);
        (Vector256.WidenLower(blueGreen) | (Vector256.WidenLower(redAlpha) << 16)).Store(target);
        (Vector256.WidenUpper(blueGreen) | (Vector256.WidenUpper(redAlpha) << 16)).Store(target + (Step / 2));
    }

    /// <summary>Lee 8 valores de color, los centra en cero y repite cada uno para sus dos píxeles.</summary>
    private static Vector256<short> Chroma(byte* source)
    {
        Vector128<ushort> narrow = Vector128.WidenLower(Vector64.Load(source).ToVector128Unsafe());
        Vector256<uint> wide = Vector256.WidenLower(narrow.ToVector256Unsafe());
        return (wide | (wide << 16)).AsInt16() - Vector256.Create((short)128);
    }

    private static Vector256<ushort> ToByte(Vector256<short> value) =>
        Vector256.Min(Vector256.Max(value >> 6, Vector256<short>.Zero), Vector256.Create((short)255)).AsUInt16();

    /// <param name="Luma">Con 7 bits de decimales; los demás, con 6.</param>
    private readonly record struct Coefficients(
        ushort Black, ushort Luma, short BlueFromU, short GreenFromU, short GreenFromV, short RedFromV)
    {
        public static Coefficients For(YuvMatrix matrix, bool fullRange)
        {
            // Peso del rojo y del azul en el brillo, según cada norma.
            (double red, double blue) = matrix == YuvMatrix.Bt601 ? (0.299, 0.114) : (0.2126, 0.0722);
            double green = 1 - red - blue;
            double luma = fullRange ? 1 : 255.0 / 219;
            double chroma = fullRange ? 1 : 255.0 / 224;
            return new Coefficients(
                fullRange ? (ushort)0 : (ushort)16,
                (ushort)Math.Round(luma * 128),
                Fixed(2 * (1 - blue) * chroma),
                Fixed(2 * (1 - blue) * blue / green * chroma),
                Fixed(2 * (1 - red) * red / green * chroma),
                Fixed(2 * (1 - red) * chroma));
        }

        private static short Fixed(double value) => (short)Math.Round(value * 64);
    }
}
