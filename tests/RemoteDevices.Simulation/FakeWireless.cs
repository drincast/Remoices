namespace RemoteDevices.Simulation;

/// <summary>
/// La depuración inalámbrica de un móvil simulado. Como en Android, se empareja en un puerto y se conecta en
/// otro, y se anuncia en la red con un nombre.
/// </summary>
public sealed class FakeWireless(FakePhone phone)
{
    public FakePhone Phone { get; } = phone;

    public string Name { get; init; } = $"adb-{phone.Serial}-abc123";

    public string PairingAddress { get; init; } = "192.0.2.10:37001";

    public string ConnectAddress { get; init; } = "192.0.2.10:41001";

    /// <summary>El código que muestra la pantalla del móvil. Nulo si esa ventana está cerrada.</summary>
    public string? Code { get; set; } = "123456";

    public bool IsPaired { get; set; }

    /// <summary>Hay redes, y versiones de adb, en las que los anuncios no llegan.</summary>
    public bool IsAnnounced { get; set; } = true;

    internal string ServiceSerial => Name + "._adb-tls-connect._tcp";

    internal string Describe()
    {
        if (!IsAnnounced)
        {
            return string.Empty;
        }

        string pairing = Code is null ? string.Empty : $"{Name}\t_adb-tls-pairing._tcp\t{PairingAddress}\n";
        return $"{pairing}{Name}\t_adb-tls-connect._tcp\t{ConnectAddress}\n";
    }
}
