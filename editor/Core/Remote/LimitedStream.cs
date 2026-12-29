using System.Security.Cryptography;
using TerrainEditor.App;

namespace TerrainEditor.Save;

/// <summary>
/// Takes a file's bytes from a server, hashing them as they come: into a file, or nowhere (to know its contents'
/// hash). One longer than the server said is refused as it comes, before it fills the disk.
/// </summary>
/// <param name="to">Where the bytes go (null: nowhere).</param>
/// <param name="size">The size the server gave.</param>
internal sealed class LimitedStream(Stream? to, long size) : Stream
{
    /// <summary>The hash so far.</summary>
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    /// <summary>How many bytes came.</summary>
    private long _taken;

    /// <summary>The whole file's hash.</summary>
    /// <exception cref="RemoteException">Fewer bytes came than the server said.</exception>
    internal string Hash() => _taken == size ? Convert.ToHexString(_hash.GetHashAndReset()) : throw new RemoteException(Said.Of("remote.error.size"));

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _taken += buffer.Length;
        if (_taken > size)
        {
            throw new RemoteException(Said.Of("remote.error.size"));
        }
        _hash.AppendData(buffer);
        to?.Write(buffer);
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    /// <inheritdoc/>
    public override void Flush() => to?.Flush();

    /// <inheritdoc/>
    public override bool CanRead => false;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => true;

    /// <inheritdoc/>
    public override long Length => _taken;

    /// <inheritdoc/>
    public override long Position { get => _taken; set => throw new NotSupportedException(); }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hash.Dispose();
        }
        base.Dispose(disposing);
    }
}
