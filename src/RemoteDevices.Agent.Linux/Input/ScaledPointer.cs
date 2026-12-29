namespace RemoteDevices.Agent.Linux.Input;

/// <summary>Un lugar o un avance, en las medidas de la pantalla.</summary>
internal readonly record struct PointerPoint(double X, double Y);

/// <summary>Cómo llevar el ratón: primero a un lugar, si hace falta, y después un avance desde ahí.</summary>
internal readonly record struct PointerMove(PointerPoint? Place, PointerPoint? Advance);

/// <summary>
/// Lleva el ratón en un GNOME con la pantalla ampliada, por ejemplo al 150 %. Ahí GNOME divide el lugar que se le pide entre la
/// ampliación, y el portal no deja pedir más allá del borde, así que solo se llega directo a la parte de arriba a la izquierda. Al
/// resto se va avanzando desde donde está el ratón.
/// </summary>
/// <param name="width">Ancho de la pantalla, sin ampliar.</param>
/// <param name="height">Alto, igual.</param>
/// <param name="scale">Cuántos píxeles de la imagen hay en cada punto.</param>
internal sealed class ScaledPointer(double width, double height, double scale)
{
    // Lo que tarda de sobra en volver, con la imagen, el lugar del último movimiento.
    private static readonly TimeSpan Settled = TimeSpan.FromMilliseconds(300);

    private PointerPoint? _at;
    private TimeSpan _movedAt;

    /// <param name="target">Adónde.</param>
    /// <param name="seen">Dónde se vio por última vez, o null si no está en esta pantalla.</param>
    /// <param name="now">Hora de un reloj que no retrocede.</param>
    public PointerMove To(PointerPoint target, PointerPoint? seen, TimeSpan now)
    {
        // Puede haberlo movido alguien que está delante de ese PC.
        if (_at is null || now - _movedAt > Settled)
        {
            _at = seen;
        }

        PointerPoint? from = _at;
        (_at, _movedAt) = (target, now);
        var asked = new PointerPoint(target.X * scale, target.Y * scale);
        if (asked.X < width && asked.Y < height)
        {
            return new PointerMove(asked, null);
        }

        if (from is { } start)
        {
            return new PointerMove(null, new PointerPoint(target.X - start.X, target.Y - start.Y));
        }

        var corner = new PointerPoint(Math.Min(asked.X, width - 1), Math.Min(asked.Y, height - 1));
        return new PointerMove(corner, new PointerPoint(target.X - (corner.X / scale), target.Y - (corner.Y / scale)));
    }
}
