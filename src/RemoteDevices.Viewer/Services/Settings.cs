using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace RemoteDevices.Viewer.Services;

/// <summary>Guarda un grupo de ajustes entre una sesión y otra.</summary>
public interface ISettingsStore<T>
{
    T Load();

    void Save(T settings);
}

/// <summary>Los guarda en un archivo JSON. Si el archivo falla, la app sigue con los ajustes normales.</summary>
public sealed class SettingsFile<T>(string path, JsonTypeInfo<T> type) : ISettingsStore<T>
    where T : new()
{
    public T Load()
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), type) ?? new T();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new T();
        }
    }

    public void Save(T settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(settings, type));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Solo se pierde la comodidad de no volver a elegir.
        }
    }
}

[JsonSerializable(typeof(VideoQuality))]
[JsonSerializable(typeof(Preferences))]
internal sealed partial class SettingsJson : JsonSerializerContext;
