using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class QualityTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("remote-devices-");

    private string File => Path.Combine(_folder.FullName, "nueva", "video.json");

    private SettingsFile<VideoQuality> Store => new(File, SettingsJson.Default.VideoQuality);

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void Remembers_the_chosen_quality()
    {
        var chosen = new VideoQuality(960, 15, 2);

        Store.Save(chosen);

        Assert.Equal(chosen, Store.Load());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ esto no es json")]
    public void Uses_the_normal_quality_when_the_file_is_no_good(string? content)
    {
        if (content is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File)!);
            System.IO.File.WriteAllText(File, content);
        }

        Assert.Equal(new VideoQuality(), Store.Load());
    }

    [Fact]
    public void Survives_a_folder_that_cannot_be_written()
    {
        System.IO.File.WriteAllText(Path.Combine(_folder.FullName, "nueva"), "un archivo donde iría la carpeta");

        Store.Save(new VideoQuality());
    }

    [Fact]
    public void Replaces_values_that_are_not_in_the_lists()
    {
        var store = new StubStore<VideoQuality>(new VideoQuality(1280, 999, -4));

        var model = new QualityViewModel(store);

        Assert.Equal(new VideoQuality(1280, 60, 8), model.Quality);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public void Keeps_what_an_older_version_saved()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, """{"MaxSize":1280}""");

        Assert.Equal(new VideoQuality(1280), Store.Load());
    }

    [Fact]
    public void Remembers_that_the_clipboard_is_not_shared()
    {
        var file = new SettingsFile<Preferences>(File, SettingsJson.Default.Preferences);
        Assert.True(new PreferencesViewModel(file).ShareClipboard);

        new PreferencesViewModel(file).ShareClipboard = false;

        Assert.False(new PreferencesViewModel(file).ShareClipboard);
        Assert.True(new PreferencesViewModel(file).Sound);
    }

    [Fact]
    public void Turns_the_sound_on_for_who_comes_from_an_older_version()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, """{"ShareClipboard":false}""");

        Assert.Equal(new Preferences { ShareClipboard = false, Sound = true }, new SettingsFile<Preferences>(File, SettingsJson.Default.Preferences).Load());
    }
}
