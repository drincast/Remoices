namespace RemoteDevices.Android.Diagnostics;

/// <summary>
/// Cuánto hay que sumarle al reloj del móvil para tener la hora de este PC. Se acota entre dos valores:
/// el móvil dijo su hora en algún momento entre la pregunta y la respuesta.
/// </summary>
public readonly record struct ClockOffset(TimeSpan Lowest, TimeSpan Highest)
{
    public TimeSpan Middle => (Lowest + Highest) / 2;

    /// <summary>Lo que puede estar equivocado <see cref="Middle"/>, hacia arriba o hacia abajo.</summary>
    public TimeSpan Error => (Highest - Lowest) / 2;

    public static ClockOffset From(TimeSpan asked, TimeSpan answered, TimeSpan phoneTime) =>
        new(asked - phoneTime, answered - phoneTime);

    /// <summary>Junta dos medidas y se queda con lo que ambas permiten.</summary>
    public ClockOffset Combine(ClockOffset other)
    {
        var both = new ClockOffset(
            Lowest > other.Lowest ? Lowest : other.Lowest,
            Highest < other.Highest ? Highest : other.Highest);

        // Si se contradicen, el móvil se durmió o alguna medida salió mal: vale la más precisa.
        return both.Lowest <= both.Highest ? both : Error <= other.Error ? this : other;
    }
}
