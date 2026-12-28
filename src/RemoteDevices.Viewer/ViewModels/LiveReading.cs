using RemoteDevices.Android.Diagnostics;
using RemoteDevices.Core.Diagnostics;
using RemoteDevices.Video;

namespace RemoteDevices.Viewer.ViewModels;

/// <summary>Retraso estimado y cuánto puede estar equivocado.</summary>
public readonly record struct Delay(TimeSpan Middle, TimeSpan Error)
{
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Resta la diferencia entre los dos relojes. Devuelve null si el resultado no tiene sentido:
    /// algunos móviles marcan el video con otro reloj, y es mejor no mostrar nada que mostrar un número falso.
    /// </summary>
    public static Delay? From(TimeSpan? age, ClockOffset? clock)
    {
        if (age is not { } measured || clock is not { } offset)
        {
            return null;
        }

        TimeSpan delay = measured - offset.Middle;
        return delay >= -offset.Error && delay < Longest
            ? new Delay(delay < TimeSpan.Zero ? TimeSpan.Zero : delay, offset.Error)
            : null;
    }
}

/// <summary>Lo que se midió en el último segundo. Null es "el móvil no lo dijo".</summary>
public sealed record LiveReading(
    PlaybackStats Video, Delay? Delay, ProcessLoad Pc, double? PhoneCpuPercent, double? PhoneTemperature);
