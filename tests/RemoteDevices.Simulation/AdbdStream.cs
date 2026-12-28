using System.IO.Pipelines;

namespace RemoteDevices.Simulation;

/// <summary>Un canal de adbd visto como un flujo normal de lectura y escritura.</summary>
internal sealed class AdbdStream(AdbdLink link, uint localId, uint remoteId) : Stream
{
    private readonly Pipe _incoming = new();
    private readonly SemaphoreSlim _acknowledged = new(1);
    private volatile bool _closed;

    public override bool CanRead => true;

    public override bool CanWrite => true;

    public override bool CanSeek => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public async Task ReceiveAsync(byte[] payload, CancellationToken cancellation)
    {
        try
        {
            await _incoming.Writer.WriteAsync(payload, cancellation).ConfigureAwait(false);
            await link.SendAsync(FakeAdbd.Okay, localId, remoteId, default, cancellation).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or OperationCanceledException or InvalidOperationException)
        {
            // El canal se cerró mientras llegaban datos.
        }
    }

    public void Acknowledge() => _acknowledged.Release();

    public void CloseFromPeer()
    {
        _closed = true;
        _incoming.Writer.Complete();
        _acknowledged.Release();
    }

    public async Task CloseAsync(CancellationToken cancellation)
    {
        // Espera a que el PC confirme lo último antes de cerrar.
        await _acknowledged.WaitAsync(cancellation).ConfigureAwait(false);
        if (!_closed)
        {
            await link.SendAsync(FakeAdbd.Close, localId, remoteId, default, cancellation).ConfigureAwait(false);
        }
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (!buffer.IsEmpty)
        {
            await _acknowledged.WaitAsync(cancellationToken).ConfigureAwait(false);
            if (_closed)
            {
                throw new IOException("El PC cerró el canal.");
            }

            ReadOnlyMemory<byte> block = buffer[..Math.Min(buffer.Length, FakeAdbd.PayloadLimit)];
            await link.SendAsync(FakeAdbd.Write, localId, remoteId, block, cancellationToken).ConfigureAwait(false);
            buffer = buffer[block.Length..];
        }
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ReadResult result = await _incoming.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        int count = (int)Math.Min(buffer.Length, result.Buffer.Length);
        System.Buffers.ReadOnlySequence<byte> taken = result.Buffer.Slice(0, count);
        System.Buffers.BuffersExtensions.CopyTo(taken, buffer.Span);
        _incoming.Reader.AdvanceTo(taken.End);
        return count;
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
