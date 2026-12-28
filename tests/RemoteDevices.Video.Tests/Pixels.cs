namespace RemoteDevices.Video.Tests;

/// <summary>Copia en colores normales de una imagen decodificada.</summary>
internal sealed record Pixels(int Width, int Height, int[] Values)
{
    public static unsafe Pixels From(in YuvPicture picture)
    {
        int[] values = new int[picture.Width * picture.Height];
        fixed (int* target = values)
        {
            BgraConverter.Convert(picture, (byte*)target, picture.Width * 4);
        }

        return new Pixels(picture.Width, picture.Height, values);
    }

    public int At(double x, double y) => Values[((int)(y * Height) * Width) + (int)(x * Width)] & 0xFFFFFF;
}
