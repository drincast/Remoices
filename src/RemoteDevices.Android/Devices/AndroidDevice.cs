using RemoteDevices.Adb;

namespace RemoteDevices.Android.Devices;

/// <summary>Un móvil conectado, con los datos que se muestran al usuario.</summary>
public sealed record AndroidDevice(string Serial, AdbDeviceState State)
{
    public string? Manufacturer { get; init; }

    public string? Model { get; init; }

    /// <summary>Versión visible de Android, por ejemplo "13".</summary>
    public string? AndroidVersion { get; init; }

    /// <summary>Nivel de API, por ejemplo 33.</summary>
    public int? ApiLevel { get; init; }

    /// <summary>Conectado por la red. adb usa como serie la dirección o el nombre del anuncio.</summary>
    public bool IsWireless => Serial.Contains(':', StringComparison.Ordinal) || Serial.EndsWith("._tcp", StringComparison.Ordinal);

    public string DisplayName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Model))
            {
                return Serial;
            }

            // Algunos modelos ya empiezan por la marca ("HUAWEI P30").
            return string.IsNullOrWhiteSpace(Manufacturer) || Model.StartsWith(Manufacturer, StringComparison.OrdinalIgnoreCase)
                ? Model
                : $"{Manufacturer} {Model}";
        }
    }
}
