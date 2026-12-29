using RemoteDevices.Agent.Windows.Native;

namespace RemoteDevices.Agent.Windows.Ui;

/// <summary>Letras de la ventana, del tamaño que pide la pantalla.</summary>
internal sealed class Fonts : IDisposable
{
    private const string Face = "Segoe UI";

    public Fonts(uint dpi)
    {
        Normal = Create(9.5, 400, dpi);
        Bold = Create(9.5, 600, dpi);
        Code = Create(26, 600, dpi);
    }

    public nint Normal { get; }

    public nint Bold { get; }

    public nint Code { get; }

    public void Dispose()
    {
        Gdi32.DeleteObject(Normal);
        Gdi32.DeleteObject(Bold);
        Gdi32.DeleteObject(Code);
    }

    private static nint Create(double points, int weight, uint dpi) =>
        Gdi32.CreateFont(-(int)Math.Round(points * dpi / 72), 0, 0, 0, weight, 0, 0, 0, charSet: 1, 0, 0, quality: 5, 0, Face);
}
