using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using RemoteDevices.Agent.Core.Screen;
using RemoteDevices.Agent.Linux.Native;
using RemoteDevices.Link.Messages.Screen;

namespace RemoteDevices.Agent.Linux.PipeWire;

/// <summary>
/// Una pantalla que llega por PipeWire. La biblioteca avisa desde su propio hilo; todo lo que toca los dos lados se hace con su
/// candado.
/// </summary>
internal sealed unsafe class ScreenStream : IDisposable
{
    private const uint MediaType = 1;
    private const uint MediaSubtype = 2;
    private const uint VideoFormat = 0x20001;
    private const uint VideoSize = 0x20003;
    private const uint VideoRate = 0x20004;
    private const uint VideoMaximumRate = 0x20005;
    private const uint Video = 2;
    private const uint Raw = 1;
    private const uint Bgrx = 8;
    private const uint Bgra = 12;

    private const uint BufferCount = 1;
    private const uint BufferData = 6;
    private const int SharedMemory = (1 << 1) | (1 << 2);

    private const uint MetaType = 1;
    private const uint MetaSize = 2;
    private const uint CursorMeta = 5;

    private const uint Corrupted = 1;
    private const int Failed = -1;
    private const int Unconnected = 0;

    // Al cambiar de tamaño también se queda un momento sin formato.
    private static readonly TimeSpan FormatLimit = TimeSpan.FromSeconds(1);

    private readonly AutoResetEvent _arrived = new(false);
    private readonly ManualResetEventSlim _agreed = new();
    private GCHandle _self;
    private nint _loop;
    private nint _context;
    private nint _core;
    private nint _stream;
    private PipeWireLibrary.Hook* _hook;
    private PipeWireLibrary.StreamEvents* _events;

    private PipeWireLibrary.StreamBuffer* _taken;
    private PipeWireLibrary.StreamBuffer* _next;
    private volatile string? _problem;
    private volatile bool _resized;
    private long _formatLostAt;
    private (int X, int Y)? _pointer;
    private CursorShape? _shape;

    /// <param name="remote">Lo que dio el escritorio para conectarse. Se cierra aquí.</param>
    /// <param name="node">Qué pantalla es, dentro de PipeWire.</param>
    /// <param name="limit">Cuánto esperar a que diga su tamaño.</param>
    /// <exception cref="ScreenUnavailableException">No llegó a empezar.</exception>
    public ScreenStream(SafeFileHandle remote, uint node, TimeSpan limit)
    {
        try
        {
            Connect(remote, node);
            if (!_agreed.Wait(limit) || _problem is not null)
            {
                throw new ScreenUnavailableException(_problem ?? "PipeWire no dijo cómo es la pantalla.");
            }
        }
        catch (DllNotFoundException error)
        {
            Dispose();
            throw new ScreenUnavailableException("Falta la biblioteca de PipeWire.", error);
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            remote.Dispose();
        }
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>El escritorio se llevó esta pantalla sin avisar. GNOME lo hace al cambiar la ampliación.</summary>
    public bool IsLost => Volatile.Read(ref _formatLostAt) is var lost && lost != 0 && Stopwatch.GetElapsedTime(lost) > FormatLimit;

    /// <summary>
    /// La última imagen, si llegó una después de la anterior. Hasta <see cref="Release"/> se frena a PipeWire, que si no podría
    /// llevarse esa memoria mientras se lee.
    /// </summary>
    public bool TryTake(TimeSpan wait, out ScreenPixels pixels)
    {
        Release();
        return TryTake(out pixels) || (_arrived.WaitOne(wait) && TryTake(out pixels));
    }

    public void Release()
    {
        if (_taken is not null)
        {
            GiveBack(ref _taken);
            PipeWireLibrary.LoopUnlock(_loop);
        }
    }

    /// <param name="position">Dónde está el puntero.</param>
    /// <param name="shape">Su dibujo, si cambió desde la última vez.</param>
    public void ReadCursor(out CursorPosition position, out CursorShape? shape)
    {
        PipeWireLibrary.LoopLock(_loop);
        (int X, int Y)? pointer = _pointer;
        (shape, _shape) = (_shape, null);
        PipeWireLibrary.LoopUnlock(_loop);
        position = pointer is { } at && at.X >= 0 && at.Y >= 0 && at.X < Width && at.Y < Height
            ? new CursorPosition(true, at.X, at.Y, Width, Height)
            : new CursorPosition(false, 0, 0, Width, Height);
    }

    public void Dispose()
    {
        Release();
        if (_loop != 0)
        {
            // Con el hilo parado ya no puede llegar ningún aviso.
            PipeWireLibrary.LoopStop(_loop);
        }

        if (_stream != 0)
        {
            PipeWireLibrary.StreamDestroy(_stream);
        }

        if (_core != 0)
        {
            PipeWireLibrary.CoreDisconnect(_core);
        }

        if (_context != 0)
        {
            PipeWireLibrary.ContextDestroy(_context);
        }

        if (_loop != 0)
        {
            PipeWireLibrary.LoopDestroy(_loop);
        }

        (_loop, _stream, _core, _context) = (0, 0, 0, 0);
        NativeMemory.Free(_hook);
        NativeMemory.Free(_events);
        _hook = null;
        _events = null;
        if (_self.IsAllocated)
        {
            _self.Free();
        }

        _arrived.Dispose();
        _agreed.Dispose();
    }

    private void Connect(SafeFileHandle remote, uint node)
    {
        PipeWireLibrary.Init(0, 0);
        _loop = Check(PipeWireLibrary.LoopNew("Agent PipeWire", 0));
        _context = Check(PipeWireLibrary.ContextNew(PipeWireLibrary.LoopGet(_loop), 0, 0));
        int file = remote.DangerousGetHandle().ToInt32();
        remote.SetHandleAsInvalid();
        _core = Check(PipeWireLibrary.ContextConnect(_context, file, 0, 0));
        _stream = Check(PipeWireLibrary.StreamNew(_core, "RemoteDevices", 0));

        _self = GCHandle.Alloc(this);
        _hook = (PipeWireLibrary.Hook*)NativeMemory.AllocZeroed((nuint)sizeof(PipeWireLibrary.Hook));
        _events = (PipeWireLibrary.StreamEvents*)NativeMemory.AllocZeroed((nuint)sizeof(PipeWireLibrary.StreamEvents));
        _events->Version = 0;
        _events->StateChanged = &OnState;
        _events->ParameterChanged = &OnParameter;
        _events->BufferRemoved = &OnBufferRemoved;
        _events->Process = &OnProcess;
        PipeWireLibrary.StreamAddListener(_stream, _hook, _events, GCHandle.ToIntPtr(_self));

        // Sin decir nada de memoria de la tarjeta gráfica, el escritorio la entrega en memoria normal.
        byte[] format = Pod.Object(
            Pod.FormatObject,
            Pod.EnumFormat,
            (MediaType, Pod.Id(Video)),
            (MediaSubtype, Pod.Id(Raw)),
            (VideoFormat, Pod.AnyId(Bgrx, Bgra)),
            (VideoSize, Pod.SizeRange((1920, 1080), (1, 1), (16384, 16384))),
            (VideoRate, Pod.FractionRange((0, 1), (0, 1), (60, 1))),
            (VideoMaximumRate, Pod.FractionRange((60, 1), (1, 1), (60, 1))));
        fixed (byte* pointer = format)
        {
            nint parameter = (nint)pointer;
            if (PipeWireLibrary.StreamConnect(_stream, 0, node, PipeWireLibrary.AutoConnectAndMap, &parameter, 1) < 0)
            {
                throw new ScreenUnavailableException("PipeWire no aceptó la conexión.");
            }
        }

        if (PipeWireLibrary.LoopStart(_loop) < 0)
        {
            throw new ScreenUnavailableException("PipeWire no pudo empezar.");
        }
    }

    private static nint Check(nint created) =>
        created != 0 ? created : throw new ScreenUnavailableException("No se pudo usar PipeWire.");

    private bool TryTake(out ScreenPixels pixels)
    {
        if (_problem is { } problem)
        {
            throw new ScreenUnavailableException(ScreenState.Showing, problem);
        }

        if (IsLost)
        {
            throw new ScreenUnavailableException(ScreenState.Showing, "El escritorio se llevó la pantalla.");
        }

        if (_resized)
        {
            throw new ScreenUnavailableException(ScreenState.Showing, "Cambió el tamaño de la pantalla.");
        }

        pixels = default;
        PipeWireLibrary.LoopLock(_loop);
        if (_next is null)
        {
            PipeWireLibrary.LoopUnlock(_loop);
            return false;
        }

        _taken = _next;
        _next = null;
        PipeWireLibrary.Data* data = _taken->Content->Datas;
        pixels = new ScreenPixels((nint)(data->Address + data->Chunk->Offset), data->Chunk->Stride);
        return true;
    }

    private void GiveBack(ref PipeWireLibrary.StreamBuffer* buffer)
    {
        if (buffer is not null)
        {
            PipeWireLibrary.StreamQueue(_stream, buffer);
            buffer = null;
        }
    }

    private static ScreenStream From(nint data) => (ScreenStream)GCHandle.FromIntPtr(data).Target!;

    [UnmanagedCallersOnly]
    private static void OnState(nint data, int previous, int state, byte* error)
    {
        ScreenStream stream = From(data);
        if (state == Failed || (state == Unconnected && stream._agreed.IsSet))
        {
            stream._problem = Marshal.PtrToStringUTF8((nint)error) ?? "La pantalla dejó de llegar.";
            stream._agreed.Set();
            stream._arrived.Set();
        }
    }

    [UnmanagedCallersOnly]
    private static void OnParameter(nint data, uint id, byte* pod)
    {
        if (id != Pod.Format)
        {
            return;
        }

        ScreenStream stream = From(data);
        if (pod is null)
        {
            Volatile.Write(ref stream._formatLostAt, Stopwatch.GetTimestamp());
            return;
        }

        Volatile.Write(ref stream._formatLostAt, 0);
        ReadOnlySpan<byte> size = Pod.Find(new ReadOnlySpan<byte>(pod, Pod.Length(new ReadOnlySpan<byte>(pod, 8))), VideoSize);
        if (size.Length < 8)
        {
            return;
        }

        (int width, int height) = ((int)Pod.ReadU32(size, 0), (int)Pod.ReadU32(size, 4));
        if (stream._agreed.IsSet && (width, height) != (stream.Width, stream.Height))
        {
            stream._resized = true;
            stream._arrived.Set();
        }
        else
        {
            (stream.Width, stream.Height) = (width, height);
        }

        byte[] buffers = Pod.Object(
            Pod.BuffersObject, Pod.Buffers, (BufferCount, Pod.IntRange(4, 3, 16)), (BufferData, Pod.IntFlags(SharedMemory)));
        // Cada escritorio reserva un sitio de tamaño fijo para el dibujo, y GNOME uno mayor que cualquier puntero.
        byte[] cursor = Pod.Object(
            Pod.MetaObject,
            Pod.Meta,
            (MetaType, Pod.Id(CursorMeta)),
            (MetaSize, Pod.IntRange(CursorSize(64), CursorSize(1), CursorSize(1024))));
        fixed (byte* first = buffers, second = cursor)
        {
            nint* parameters = stackalloc nint[2] { (nint)first, (nint)second };
            PipeWireLibrary.StreamUpdateParameters(stream._stream, parameters, 2);
        }

        stream._agreed.Set();
    }

    private static int CursorSize(int side) =>
        sizeof(PipeWireLibrary.CursorMeta) + sizeof(PipeWireLibrary.BitmapMeta) + (side * side * 4);

    /// <summary>Al cambiar de tamaño se llevan la memoria.</summary>
    [UnmanagedCallersOnly]
    private static void OnBufferRemoved(nint data, PipeWireLibrary.StreamBuffer* buffer)
    {
        ScreenStream stream = From(data);
        if (stream._next == buffer)
        {
            stream._next = null;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnProcess(nint data)
    {
        ScreenStream stream = From(data);
        while (true)
        {
            PipeWireLibrary.StreamBuffer* buffer = PipeWireLibrary.StreamDequeue(stream._stream);
            if (buffer is null)
            {
                return;
            }

            stream.ReadPointer(buffer->Content);
            if (stream.HasPicture(buffer->Content))
            {
                stream.GiveBack(ref stream._next);
                stream._next = buffer;
                stream._arrived.Set();
            }
            else
            {
                PipeWireLibrary.StreamQueue(stream._stream, buffer);
            }
        }
    }

    private void ReadPointer(PipeWireLibrary.Buffer* buffer)
    {
        for (uint index = 0; index < buffer->MetaCount; index++)
        {
            ref PipeWireLibrary.Meta meta = ref buffer->Metas[index];
            if (meta.Type == CursorMeta && meta.Content is not null)
            {
                _pointer = CursorReading.Read(meta.Content, meta.Size, out CursorShape? shape);
                _shape = shape ?? _shape;
            }
        }
    }

    /// <summary>Si solo se movió el puntero, la imagen llega vacía.</summary>
    private bool HasPicture(PipeWireLibrary.Buffer* buffer)
    {
        if (_resized || buffer->DataCount == 0 || buffer->Datas->Address is null || buffer->Datas->Chunk is null)
        {
            return false;
        }

        PipeWireLibrary.Chunk* chunk = buffer->Datas->Chunk;
        return (chunk->Flags & Corrupted) == 0
            && chunk->Stride >= Width * 4
            && chunk->Size > 0
            && chunk->Offset + ((ulong)chunk->Stride * (ulong)Height) <= buffer->Datas->MaximumSize;
    }
}
