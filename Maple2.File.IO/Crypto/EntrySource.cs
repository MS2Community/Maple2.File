#if NET8_0_OR_GREATER
using Microsoft.Win32.SafeHandles;
#endif

namespace Maple2.File.IO.Crypto;

/// <summary>
/// The data file of an archive. Reads at a position without a lock where the platform allows it, so that
/// several threads can read at once.
/// </summary>
internal sealed class EntrySource {
    private readonly FileStream stream;
    private readonly object readLock;
#if NET8_0_OR_GREATER
    private readonly SafeFileHandle? handle;
    private readonly long length;
#endif

    /// <summary>Reads through the stream only, holding the lock.</summary>
    public EntrySource(FileStream stream, object readLock) {
        this.stream = stream;
        this.readLock = readLock;
    }

    /// <summary>Reads without a lock if the file is seekable.</summary>
    public EntrySource(FileStream stream) : this(stream, new object()) {
#if NET8_0_OR_GREATER
        if (stream.CanSeek) {
            handle = stream.SafeFileHandle;
            length = stream.Length;
        }
#endif
    }

    /// <summary>
    /// Whether the range is inside the file as it was when it was opened. If not, <see cref="ReadLocked"/>
    /// gives the final answer.
    /// </summary>
    public bool CanReadAt(long offset, uint size) {
#if NET8_0_OR_GREATER
        return handle is { IsClosed: false } && offset >= 0 && size <= int.MaxValue / 2 && size <= length - offset;
#else
        return false;
#endif
    }

    /// <summary>Fills the buffer, or returns false if the file ends first.</summary>
    public bool ReadAt(Span<byte> buffer, long offset) {
#if NET8_0_OR_GREATER
        while (buffer.Length > 0) {
            int read = RandomAccess.Read(handle!, buffer, offset);
            if (read == 0) {
                return false;
            }
            buffer = buffer.Slice(read);
            offset += read;
        }
        return true;
#else
        throw new NotSupportedException();
#endif
    }

    /// <summary>Fills the buffer, or returns false if the file ends first.</summary>
    public bool ReadLocked(byte[] buffer, long offset) {
        lock (readLock) {
            stream.Seek(offset, SeekOrigin.Begin);
            int total = 0;
            while (total < buffer.Length) {
                int read = stream.Read(buffer, total, buffer.Length - total);
                if (read == 0) {
                    return false;
                }
                total += read;
            }
        }
        return true;
    }
}
