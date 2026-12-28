namespace RemoteDevices.Simulation;

/// <summary>
/// Imagen de prueba: un color distinto en cada cuarto de la pantalla. Así una prueba nota si la
/// imagen llega girada, reflejada o con los colores cambiados.
/// </summary>
public static class TestPattern
{
    public const int TopLeft = 0xE53935;
    public const int TopRight = 0x43A047;
    public const int BottomLeft = 0x1E88E5;
    public const int BottomRight = 0xFDD835;

    public static byte[] Png(int width, int height) =>
        PngWriter.Write(width, height, (x, y) => (x < width / 2, y < height / 2) switch
        {
            (true, true) => TopLeft,
            (false, true) => TopRight,
            (true, false) => BottomLeft,
            (false, false) => BottomRight,
        });
}
