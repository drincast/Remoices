using RemoteDevices.Link.Identity;

namespace RemoteDevices.Link.Tests;

public sealed class IdentityTests : IDisposable
{
    private readonly TempFolder _folder = new();

    [Fact]
    public void Keeps_the_same_identity_between_runs()
    {
        string file = _folder.File("identity");

        PeerId first = MachineIdentity.LoadOrCreate(file).Id;

        Assert.Equal(first, MachineIdentity.LoadOrCreate(file).Id);
        Assert.NotEqual(first, MachineIdentity.Create().Id);
        Assert.Equal(64, first.Value.Length);
    }

    [Fact]
    public void Only_the_owner_can_read_the_key()
    {
        string file = _folder.File("identity");

        MachineIdentity.LoadOrCreate(file);

        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        }

        Assert.Single(Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void A_damaged_identity_is_an_error_and_not_a_new_one()
    {
        string file = _folder.File("identity");
        File.WriteAllText(file, "nada que ver");

        Assert.Throws<InvalidDataException>(() => MachineIdentity.LoadOrCreate(file));
        Assert.Equal("nada que ver", File.ReadAllText(file));
    }

    [Fact]
    public void Remembers_and_forgets_peers()
    {
        string file = _folder.File("peers.json");
        PeerId id = MachineIdentity.Create().Id;
        var store = new PeerStore(file);
        store.Trust(new TrustedPeer(id.Value, "Sala", "192.168.1.20", DateTimeOffset.UnixEpoch));
        store.Trust(new TrustedPeer(id.Value, "Sala nueva", "192.168.1.21", DateTimeOffset.UnixEpoch));

        Assert.Equal("Sala nueva", new PeerStore(file).Find(id)?.Name);
        Assert.Single(new PeerStore(file).All);

        store.Forget(id);

        Assert.Null(new PeerStore(file).Find(id));
    }

    [Theory]
    [InlineData("no es json")]
    [InlineData("""{"Id":"x"}""")]
    public void A_damaged_list_trusts_nobody(string content)
    {
        string file = _folder.File("peers.json");
        File.WriteAllText(file, content);

        var store = new PeerStore(file);

        Assert.True(store.IsDamaged);
        Assert.Empty(store.All);
    }

    [Fact]
    public void Entries_without_a_valid_fingerprint_are_ignored()
    {
        string file = _folder.File("peers.json");
        File.WriteAllText(file, """[null, {"Id":"","Name":"a"}, {"Id":"zz","Name":"b"}, {"Name":"c"}]""");

        Assert.Empty(new PeerStore(file).All);
        Assert.Null(new PeerStore(file).Find(default));
    }

    [Theory]
    [InlineData("  Portátil  ", "Portátil")]
    [InlineData("A\r\nB\u202Ec", "ABc")]
    [InlineData("\u200B\n", "PC sin nombre")]
    public void Names_from_outside_are_cleaned(string name, string expected) => Assert.Equal(expected, PeerName.Clean(name));

    [Fact]
    public void Long_names_are_cut() => Assert.Equal(48, PeerName.Clean(new string('x', 200)).Length);

    public void Dispose() => _folder.Dispose();
}
