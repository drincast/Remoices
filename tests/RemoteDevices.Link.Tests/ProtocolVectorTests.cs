using RemoteDevices.Link.Identity;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Messages.Input;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Link.Tests;

/// <summary>
/// Los mismos mensajes, byte a byte, que comprueba el código de Android en Kotlin. Si esto falla, el protocolo cambió y hay
/// que cambiarlo en los dos lados. El archivo se rehace con REMOTEDEVICES_WRITE_VECTORS=1.
/// </summary>
public sealed class ProtocolVectorTests
{
    private static string FilePath => Path.Combine(AppContext.BaseDirectory, "vectors.txt");

    private static string SourcePath([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "protocol", "vectors.txt");

    [Fact]
    public void Everything_is_written_as_agreed()
    {
        string written = string.Concat(Samples().Select(sample => $"{sample.Name} {Convert.ToHexStringLower(sample.Bytes.Span)}\n"));
        if (Environment.GetEnvironmentVariable("REMOTEDEVICES_WRITE_VECTORS") == "1")
        {
            File.WriteAllText(SourcePath(), written);
            return;
        }

        Assert.Equal(File.ReadAllText(FilePath).ReplaceLineEndings("\n"), written);
    }

    private static IEnumerable<(string Name, ReadOnlyMemory<byte> Bytes)> Samples()
    {
        MachineIdentity identity = MachineIdentity.FromSecret([.. Enumerable.Range(1, 32).Select(value => (byte)value)]);
        yield return ("Identity.Id", Convert.FromHexString(identity.Id.Value));
        yield return ("Identity.Certificate", identity.Certificate);

        yield return ("Hello", new Hello(HelloIntent.Pair, "Móvil de Ñandú").Write());
        yield return ("Welcome", new Welcome("PC 1").Write());
        foreach (LinkProblem problem in Enum.GetValues<LinkProblem>())
        {
            yield return ($"Refused.{(int)problem}", new Refused(problem).Write());
        }

        yield return ("DeviceKind", new DeviceKindTold(DeviceKind.Phone).Write());
        yield return ("ScreenList", new ScreenList([new("a", "Pantalla ñ", 1920, 1080, true), new("b", "", 0, 0, false)]).Write());
        yield return ("StartScreen", new StartScreen("a", true, 60).Write());
        foreach (ScreenState state in Enum.GetValues<ScreenState>())
        {
            yield return ($"ScreenState.{(int)state}", new ScreenStateChanged(state).Write());
        }

        yield return ("ScreenFrame.Header", new ScreenFrame(true, 1280, 720, 0x0102030405060708).WriteHeader());
        yield return ("ScreenFrameShown", new ScreenFrameShown(-2).Write());
        yield return ("CursorShape", new CursorShape(1, 2, 0, 1, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }).Write());
        yield return ("CursorPosition", new CursorPosition(true, -3, 700, 1920, 1080).Write());

        var place = new PointerPlace("a", 0, ushort.MaxValue);
        yield return ("PointerMove", new PointerMove(place, HeldKeys.Shift | HeldKeys.Meta).Write());
        yield return ("PointerButton", new PointerButtonChange(place, PointerButton.Right, true, HeldKeys.None).Write());
        yield return ("PointerWheel", new PointerWheel(place, -30, 240, HeldKeys.Control).Write());
        yield return ("Text", new TypedText("¿Qué año? 😀").Write());
        yield return ("Key.Character", new KeyChange(RemoteKey.Character, 'ñ', true, HeldKeys.Control).Write());
        foreach (RemoteKey key in Enum.GetValues<RemoteKey>().Where(key => key != RemoteKey.Character))
        {
            yield return ($"Key.{(int)key}", new KeyChange(key, default, false, HeldKeys.All).Write());
        }

        foreach (InputState state in Enum.GetValues<InputState>())
        {
            yield return ($"InputState.{(int)state}", new InputStateChanged(state).Write());
        }
    }
}
