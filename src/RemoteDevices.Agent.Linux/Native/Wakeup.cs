namespace RemoteDevices.Agent.Linux.Native;

/// <summary>Despierta a un hilo que espera avisos del sistema.</summary>
internal sealed unsafe class Wakeup : IDisposable
{
    public Wakeup()
    {
        File = LibC.EventFile(0, LibC.EventNonBlocking);
        if (File < 0)
        {
            throw new InvalidOperationException("El sistema no dejó crear un aviso.");
        }
    }

    public int File { get; }

    public void Set()
    {
        ulong one = 1;
        LibC.Write(File, &one, sizeof(ulong));
    }

    public void Clear()
    {
        ulong count;
        LibC.Read(File, &count, sizeof(ulong));
    }

    public void Dispose() => LibC.Close(File);
}
