using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace RemoteDevices.ScreenEncoding;

/// <summary>
/// Pasa la pantalla (BGRA) a brillo y color (BT.709, rango limitado), entera o a la mitad de tamaño. Cada punto de color es
/// el promedio de cuatro píxeles.
/// </summary>
public static unsafe class BgraToI420
{
    private const int Shift = 15;

    // BT.709 en rango limitado, en coma fija de 15 bits.
    private const short Yr = 5983;
    private const short Yg = 20127;
    private const short Yb = 2032;
    private const short Ur = -3298;
    private const short Ug = -11094;
    private const short Ub = 14392;
    private const short Vr = 14392;
    private const short Vg = -13073;
    private const short Vb = -1319;

    private const int YOffset = (16 << Shift) + (1 << (Shift - 1));

    // El color se calcula con la suma de cuatro píxeles, así que lleva dos bits más.
    private const int ChromaShift = Shift + 2;
    private const int ChromaOffset = (128 << ChromaShift) + (1 << (ChromaShift - 1));

    /// <param name="source">Primer píxel.</param>
    /// <param name="stride">Bytes de una fila a la siguiente.</param>
    /// <param name="target">Recibe la imagen. Su tamaño dice qué parte de la pantalla se lee.</param>
    /// <param name="half">La pantalla mide el doble que la imagen.</param>
    public static void Convert(byte* source, nint stride, I420Buffer target, bool half)
    {
        ArgumentNullException.ThrowIfNull(target);
        int width = target.Width;
        byte* rows = half ? (byte*)NativeMemory.AlignedAlloc((nuint)width * 8, 64) : null;
        try
        {
            for (int y = 0; y < target.Height; y += 2)
            {
                byte* first = source + (stride * (half ? y * 2 : y));
                byte* second = first + (half ? stride * 2 : stride);
                if (half)
                {
                    Halve(first, first + stride, rows, width);
                    Halve(second, second + stride, rows + (width * 4), width);
                    first = rows;
                    second = rows + (width * 4);
                }

                byte* luma = target.Y + ((nint)target.YStride * y);
                Luma(first, luma, width);
                Luma(second, luma + target.YStride, width);
                nint chroma = (nint)target.ChromaStride * (y / 2);
                Chroma(first, second, target.U + chroma, target.V + chroma, width / 2);
            }
        }
        finally
        {
            NativeMemory.AlignedFree(rows);
        }
    }

    internal static void Luma(byte* pixels, byte* luma, int width, bool simd = true)
    {
        int x = 0;
        if (simd && Avx2.IsSupported)
        {
            Vector256<int> low = Vector256.Create(0x00FF00FF);
            Vector256<short> blueRed = Vector256.Create((Yr << 16) | (ushort)Yb).AsInt16();
            Vector256<short> green = Vector256.Create((int)Yg).AsInt16();
            Vector256<int> offset = Vector256.Create(YOffset);
            Vector256<int> order = Vector256.Create(0, 4, 1, 5, 2, 6, 3, 7);
            for (; x + 32 <= width; x += 32)
            {
                byte* at = pixels + (x * 4);
                Vector256<short> ab = Avx2.PackSignedSaturate(Eight(at), Eight(at + 32));
                Vector256<short> cd = Avx2.PackSignedSaturate(Eight(at + 64), Eight(at + 96));
                Vector256<int> packed = Avx2.PackUnsignedSaturate(ab, cd).AsInt32();
                Avx2.PermuteVar8x32(packed, order).AsByte().Store(luma + x);
            }

            Vector256<int> Eight(byte* at)
            {
                Vector256<int> bgra = Vector256.Load((int*)at);
                Vector256<int> sum = Avx2.Add(
                    Avx2.MultiplyAddAdjacent(Avx2.And(bgra, low).AsInt16(), blueRed),
                    Avx2.MultiplyAddAdjacent(Avx2.And(Avx2.ShiftRightLogical(bgra, 8), low).AsInt16(), green));
                return Avx2.ShiftRightLogical(Avx2.Add(sum, offset), Shift);
            }
        }

        for (; x < width; x++)
        {
            byte* p = pixels + (x * 4);
            luma[x] = (byte)(((p[2] * Yr) + (p[1] * Yg) + (p[0] * Yb) + YOffset) >> Shift);
        }
    }

    /// <summary>Un punto de color por cada cuadro de dos por dos.</summary>
    internal static void Chroma(byte* first, byte* second, byte* u, byte* v, int count, bool simd = true)
    {
        int x = 0;
        if (simd && Avx2.IsSupported)
        {
            Vector256<int> low = Vector256.Create(0x00FF00FF);
            Vector256<int> offset = Vector256.Create(ChromaOffset);
            Vector256<short> ubr = Vector256.Create((Ur << 16) | (ushort)Ub).AsInt16();
            Vector256<short> ug = Vector256.Create((int)unchecked((ushort)Ug)).AsInt16();
            Vector256<short> vbr = Vector256.Create((Vr << 16) | unchecked((ushort)Vb)).AsInt16();
            Vector256<short> vg = Vector256.Create((int)unchecked((ushort)Vg)).AsInt16();
            for (; x + 8 <= count; x += 8)
            {
                byte* a = first + (x * 8);
                byte* b = second + (x * 8);
                Vector256<int> br1 = Avx2.Add(Even(Vector256.Load((int*)a)), Even(Vector256.Load((int*)b)));
                Vector256<int> br2 = Avx2.Add(Even(Vector256.Load((int*)(a + 32))), Even(Vector256.Load((int*)(b + 32))));
                Vector256<int> ga1 = Avx2.Add(Odd(Vector256.Load((int*)a)), Odd(Vector256.Load((int*)b)));
                Vector256<int> ga2 = Avx2.Add(Odd(Vector256.Load((int*)(a + 32))), Odd(Vector256.Load((int*)(b + 32))));

                // Suma de vecinos; el orden 0,1,4,5 de las mitades se arregla al final.
                Vector256<short> br = Avx2.HorizontalAdd(br1, br2).AsInt16();
                Vector256<short> ga = Avx2.HorizontalAdd(ga1, ga2).AsInt16();
                Store(ubr, ug, br, ga, u + x);
                Store(vbr, vg, br, ga, v + x);
            }

            Vector256<int> Even(Vector256<int> pixels) => Avx2.And(pixels, low);

            Vector256<int> Odd(Vector256<int> pixels) => Avx2.And(Avx2.ShiftRightLogical(pixels, 8), low);

            void Store(Vector256<short> blueRed, Vector256<short> green, Vector256<short> br, Vector256<short> ga, byte* target)
            {
                Vector256<int> sum = Avx2.Add(Avx2.MultiplyAddAdjacent(br, blueRed), Avx2.MultiplyAddAdjacent(ga, green));
                Vector256<int> eight = Avx2.Permute4x64(
                    Avx2.ShiftRightArithmetic(Avx2.Add(sum, offset), ChromaShift).AsInt64(), 0b11_01_10_00).AsInt32();
                Vector128<short> words = Sse2.PackSignedSaturate(eight.GetLower(), eight.GetUpper());
                Sse2.PackUnsignedSaturate(words, words).GetLower().Store(target);
            }
        }

        for (; x < count; x++)
        {
            byte* a = first + (x * 8);
            byte* b = second + (x * 8);
            int blue = a[0] + a[4] + b[0] + b[4];
            int green = a[1] + a[5] + b[1] + b[5];
            int red = a[2] + a[6] + b[2] + b[6];
            u[x] = (byte)(((blue * Ub) + (green * Ug) + (red * Ur) + ChromaOffset) >> ChromaShift);
            v[x] = (byte)(((blue * Vb) + (green * Vg) + (red * Vr) + ChromaOffset) >> ChromaShift);
        }
    }

    /// <summary>Junta dos filas en una con la mitad de píxeles.</summary>
    internal static void Halve(byte* first, byte* second, byte* target, int count, bool simd = true)
    {
        int x = 0;
        if (simd && Avx2.IsSupported)
        {
            Vector256<short> two = Vector256.Create((short)2);
            for (; x + 8 <= count; x += 8)
            {
                byte* a = first + (x * 8);
                byte* b = second + (x * 8);
                Vector256<short> left = Four(a, b);
                Vector256<short> right = Four(a + 32, b + 32);
                Avx2.Permute4x64(Avx2.PackUnsignedSaturate(left, right).AsInt64(), 0b11_01_10_00).AsByte().Store(target + (x * 4));
            }

            // Ocho píxeles de dos filas: cuatro píxeles de 16 bits por canal.
            Vector256<short> Four(byte* a, byte* b)
            {
                Vector256<short> low = Avx2.Add(Avx2.ConvertToVector256Int16(a), Avx2.ConvertToVector256Int16(b));
                Vector256<short> high = Avx2.Add(Avx2.ConvertToVector256Int16(a + 16), Avx2.ConvertToVector256Int16(b + 16));
                Vector256<short> sum = Avx2.Add(
                    Avx2.UnpackLow(low.AsInt64(), high.AsInt64()).AsInt16(), Avx2.UnpackHigh(low.AsInt64(), high.AsInt64()).AsInt16());
                Vector256<short> ordered = Avx2.Permute4x64(sum.AsInt64(), 0b11_01_10_00).AsInt16();
                return Avx2.ShiftRightLogical(Avx2.Add(ordered, two), 2);
            }
        }

        for (; x < count; x++)
        {
            byte* a = first + (x * 8);
            byte* b = second + (x * 8);
            for (int channel = 0; channel < 4; channel++)
            {
                target[(x * 4) + channel] = (byte)((a[channel] + a[channel + 4] + b[channel] + b[channel + 4] + 2) >> 2);
            }
        }
    }
}
