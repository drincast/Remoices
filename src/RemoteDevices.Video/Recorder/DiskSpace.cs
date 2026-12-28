namespace RemoteDevices.Video.Recorder;

internal static class DiskSpace
{
    /// <summary>Bytes libres en el disco de esa carpeta. Si no se puede saber, por ejemplo en una carpeta de red, no pone límite.</summary>
    public static long Free(string folder)
    {
        try
        {
            string full = Path.GetFullPath(folder);
            return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(full)! : full).AvailableFreeSpace;
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return long.MaxValue;
        }
    }
}
