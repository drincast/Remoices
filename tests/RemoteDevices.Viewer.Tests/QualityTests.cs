using RemoteDevices.Viewer.Services;
using RemoteDevices.Viewer.ViewModels;

namespace RemoteDevices.Viewer.Tests;

public sealed class QualityTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("remote-devices-");

    private string File => Path.Combine(_folder.FullName, "nueva", "video.json");

    public void Dispose() => _folder.Delete(recursive: true);

    [Fact]
    public void Remembers_the_chosen_quality()
    {
        var chosen = new VideoQuality(960, 15, 2);

        new QualityFile(File).Save(chosen);

        Assert.Equal(chosen, new QualityFile(File).Load());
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

        Assert.Equal(new VideoQuality(), new QualityFile(File).Load());
    }

    [Fact]
    public void Survives_a_folder_that_cannot_be_written()
    {
        System.IO.File.WriteAllText(Path.Combine(_folder.FullName, "nueva"), "un archivo donde iría la carpeta");

        new QualityFile(File).Save(new VideoQuality());
    }

    [Fact]
    public void Replaces_values_that_are_not_in_the_lists()
    {
        var store = new StubQuality { Quality = new VideoQuality(1280, 999, -4) };

        var model = new QualityViewModel(store);

        Assert.Equal(new VideoQuality(1280, 60, 8), model.Quality);
        Assert.Equal(0, store.Saves);
    }
}
