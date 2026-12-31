using System.Globalization;
using Remoices.Adb;

namespace Remoices.Android.Devices;

/// <summary>Un móvil conectado, con los datos que se muestran al usuario.</summary>
public sealed record AndroidDevice(string Serial, AdbDeviceState State)
{
    private const string EmulatorPrefix = "emulator-";

    public string? Manufacturer { get; init; }

    public string? Model { get; init; }

    /// <summary>Versión visible de Android, por ejemplo "13".</summary>
    public string? AndroidVersion { get; init; }

    /// <summary>Nivel de API, por ejemplo 33.</summary>
    public int? ApiLevel { get; init; }

    /// <summary>Conectado por la red. adb usa como serie la dirección o el nombre del anuncio.</summary>
    public bool IsWireless => Serial.Contains(':', StringComparison.Ordinal) || Serial.EndsWith("._tcp", StringComparison.Ordinal);

    /// <summary>
    /// Puerto de este PC por el que adb habla con un emulador, o nulo si no lo es. adb los nombra por el puerto de su consola,
    /// que es el anterior: "emulator-5562" es el 5563.
    /// </summary>
    public int? EmulatorPort =>
        Serial.StartsWith(EmulatorPrefix, StringComparison.Ordinal)
        && int.TryParse(Serial.AsSpan(EmulatorPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int console)
            ? console + 1
            : null;

    /// <summary>
    /// adb da por emulador a cualquier programa que escuche en uno de los puertos que revisa, y si no le contesta lo deja en
    /// la lista sin conexión.
    /// </summary>
    public bool IsSilentEmulator => State == AdbDeviceState.Offline && EmulatorPort is not null;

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
