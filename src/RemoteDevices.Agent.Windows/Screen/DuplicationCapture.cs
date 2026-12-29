using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Windows.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Windows.Screen;

/// <summary>
/// Copia la pantalla con Desktop Duplication: la tarjeta de video avisa cuándo cambió algo, así que una pantalla quieta no gasta nada.
/// </summary>
internal sealed class DuplicationCapture : IScreenCapture
{
    private readonly nint _device;
    private readonly nint _context;
    private readonly nint _duplication;
    private readonly nint _copy;
    private bool _isMapped;
    private bool _hasPicture;

    public DuplicationCapture(Monitor monitor)
    {
        (nint adapter, nint output) = Find(monitor.Device);
        try
        {
            Check(Direct3D.CreateDevice(adapter, out _device, out _context), "crear el dispositivo");
            Check(Direct3D.DuplicateOutput(output, _device, out _duplication), "abrir la pantalla");
            DuplicationDescription description = Direct3D.GetDuplicationDescription(_duplication);
            if (description.Rotation > DuplicationDescription.NotRotated)
            {
                throw new ScreenUnavailableException("La pantalla está girada.");
            }

            (Width, Height) = (description.Width, description.Height);
            var copy = new TextureDescription
            {
                Width = Width,
                Height = Height,
                MipLevels = 1,
                ArraySize = 1,
                Format = TextureDescription.FormatBgra,
                SampleCount = 1,
                Usage = TextureDescription.UsageStaging,
                CpuAccess = TextureDescription.CpuRead,
            };
            Check(Direct3D.CreateTexture(_device, copy, out _copy), "crear la copia");
            Cursor = new WindowsCursor(monitor);
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            Direct3D.Release(output);
            Direct3D.Release(adapter);
        }
    }

    public int Width { get; }

    public int Height { get; }

    public ICursorReader? Cursor { get; }

    public bool TryCapture(TimeSpan wait, out ScreenPixels pixels)
    {
        pixels = default;
        long deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        do
        {
            uint left = (uint)Math.Max(0, deadline - Environment.TickCount64);
            int result = Direct3D.AcquireNextFrame(_duplication, left, out DuplicatedFrame frame, out nint resource);
            if (result == Direct3D.WaitTimeout)
            {
                return false;
            }

            Check(result, "esperar un cambio");

            // También avisa cuando solo se movió el puntero, que aquí va aparte.
            bool changed = frame.LastPresentTime != 0 || !_hasPicture;
            try
            {
                if (changed)
                {
                    Copy(resource);
                }
            }
            finally
            {
                Direct3D.Release(resource);
                Direct3D.ReleaseFrame(_duplication);
            }

            if (changed)
            {
                Check(Direct3D.MapForReading(_context, _copy, out MappedTexture mapped), "leer la copia");
                (_isMapped, _hasPicture) = (true, true);
                pixels = new ScreenPixels(mapped.Data, mapped.RowPitch);
                return true;
            }
        }
        while (Environment.TickCount64 < deadline);
        return false;
    }

    public void Dispose()
    {
        if (_isMapped)
        {
            Direct3D.Unmap(_context, _copy);
        }

        Direct3D.Release(_copy);
        Direct3D.Release(_duplication);
        Direct3D.Release(_context);
        Direct3D.Release(_device);
    }

    private static (nint Adapter, nint Output) Find(string device)
    {
        Check(Direct3D.CreateFactory(out nint factory), "abrir DXGI");
        try
        {
            for (uint a = 0; Direct3D.EnumAdapters(factory, a, out nint adapter) >= 0; a++)
            {
                for (uint o = 0; Direct3D.EnumOutputs(adapter, o, out nint output) >= 0; o++)
                {
                    if (NameOf(output) == device)
                    {
                        return (adapter, output);
                    }

                    Direct3D.Release(output);
                }

                Direct3D.Release(adapter);
            }
        }
        finally
        {
            Direct3D.Release(factory);
        }

        throw new ScreenUnavailableException("Ninguna tarjeta de video dice tener esa pantalla.");
    }

    private static unsafe string NameOf(nint output) =>
        Direct3D.GetDescription(output, out OutputDescription description) >= 0 ? new string(description.Device) : "";

    private void Copy(nint resource)
    {
        if (_isMapped)
        {
            Direct3D.Unmap(_context, _copy);
            _isMapped = false;
        }

        Check(Direct3D.AsTexture(resource, out nint texture), "leer la pantalla");
        Direct3D.Copy(_context, _copy, texture);
        Direct3D.Release(texture);
    }

    private static void Check(int result, string action)
    {
        if (result < 0)
        {
            throw new ScreenUnavailableException(
                result switch
                {
                    // Cambió la resolución, entró un juego a pantalla completa o salió la pantalla protegida.
                    Direct3D.AccessLost => ScreenState.Showing,
                    Direct3D.AccessDenied => ScreenState.Protected,
                    _ => ScreenState.Failed,
                },
                $"DXGI no pudo {action}: 0x{result:X8}.");
        }
    }
}
