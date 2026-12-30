using System.Buffers;
using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using Maple2.File.IO.Crypto.Common;
using Maple2.File.IO.Crypto.Keys;
using Maple2.File.IO.Crypto.Stream;

namespace Maple2.File.IO.Crypto;

public static class CryptoManager {
    // Scratch space for checking compressed data without keeping it. Stays in the L2 cache.
    private const int CheckWindow = 131072;
    // The pool rounds sizes up to a power of two and holds on to the buffers. That is too much memory for the
    // few entries that are bigger than this.
    private const int MaxPooledBuffer = 1 << 23;
    // The longest an array of bytes can be.
    private const long MaxContents = 0x7FFFFFC7;
    // The most that is allocated on the word of a header, which can be wrong. Anything larger grows as it is read.
    private const ulong MaxTrustedSize = 1 << 28;
    // Deflate cannot compress better than about 1032:1, so a size far above that is wrong.
    private const ulong MaxDeflateRatio = 1100;

    public static byte[] DecryptFileString(IPackStream stream, System.IO.Stream buffer) {
        return DecryptFileString(stream, buffer, false);
    }

    /// <summary>With strict it also fails if a size or the checksum does not match.</summary>
    internal static byte[] DecryptFileString(IPackStream stream, System.IO.Stream buffer, bool strict) {
        if (stream.CompressedHeaderSize > 0 && stream.EncodedHeaderSize > 0 && stream.HeaderSize > 0) {
            byte[] src = new byte[stream.EncodedHeaderSize];

            if ((ulong) buffer.Read(src, 0, (int) stream.EncodedHeaderSize) == stream.EncodedHeaderSize) {
                return Decrypt(stream.Version, src, src.Length, stream.CompressedHeaderSize, stream.HeaderSize, Encryption.Aes | Encryption.Zlib, strict, false);
            }
        }

        throw new Exception("ERROR decrypting file list: the size of the list is invalid.");
    }

    public static byte[] DecryptFileTable(IPackStream stream, System.IO.Stream buffer) {
        return DecryptFileTable(stream, buffer, false);
    }

    /// <summary>With strict it also fails if a size or the checksum does not match.</summary>
    internal static byte[] DecryptFileTable(IPackStream stream, System.IO.Stream buffer, bool strict) {
        if (stream.CompressedDataSize > 0 && stream.EncodedDataSize > 0 && stream.DataSize > 0) {
            byte[] src = new byte[stream.EncodedDataSize];

            if ((ulong) buffer.Read(src, 0, (int) stream.EncodedDataSize) == stream.EncodedDataSize) {
                return Decrypt(stream.Version, src, src.Length, stream.CompressedDataSize, stream.DataSize, Encryption.Aes | Encryption.Zlib, strict, false);
            }
        }

        throw new Exception("ERROR decrypting file table: the size of the table is invalid.");
    }

    public static byte[] DecryptData(IPackFileHeader pHeader, FileStream data, object readLock) {
        return DecryptData(pHeader, new EntrySource(data, readLock), false);
    }

    /// <summary>
    /// Decrypts one file. With checkOnly it also fails if a size or the checksum does not match, does not
    /// keep the contents and returns an empty array.
    /// </summary>
    internal static byte[] DecryptData(IPackFileHeader pHeader, EntrySource data, bool checkOnly) {
        if (pHeader.CompressedFileSize > 0 && pHeader.EncodedFileSize > 0 && pHeader.FileSize > 0) {
            if (data.CanReadAt((long) pHeader.Offset, pHeader.EncodedFileSize)) {
                int size = (int) pHeader.EncodedFileSize;
                byte[] rented = RentBuffer(size);
                try {
                    if (data.ReadAt(rented.AsSpan(0, size), (long) pHeader.Offset)) {
                        return Decrypt(pHeader.Version, rented, size, pHeader.CompressedFileSize, pHeader.FileSize, pHeader.BufferFlag, checkOnly, checkOnly);
                    }
                } finally {
                    ReturnBuffer(rented);
                }
            }

            byte[] src = new byte[pHeader.EncodedFileSize];
            if (data.ReadLocked(src, (long) pHeader.Offset)) {
                return Decrypt(pHeader.Version, src, src.Length, pHeader.CompressedFileSize, pHeader.FileSize, pHeader.BufferFlag, checkOnly, checkOnly);
            }
        }

        throw new Exception("ERROR decrypting data file segment: the size of the block is invalid.");
    }

    private static byte[] RentBuffer(int size) {
        return size <= MaxPooledBuffer ? ArrayPool<byte>.Shared.Rent(size) : new byte[size];
    }

    private static void ReturnBuffer(byte[] buffer) {
        if (buffer.Length <= MaxPooledBuffer) {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    // Decryption Routine: Base64 -> AES -> Zlib
    // Only the first length bytes of src are data, and they may be overwritten.
    private static byte[] Decrypt(PackVersion version, byte[] src, int length, ulong sizeCompressed, ulong sizeRaw, Encryption flag, bool strict, bool checkOnly) {
        byte[]? rented = null;
        try {
            if (flag.HasFlag(Encryption.Xor)) {
                // Decrypt the XOR encrypted block (check Xor before Aes because 0xFF is a superset of 0xEE in bits)
                EncryptXor(version, src, (uint) length, (uint) sizeCompressed);
            } else if (flag.HasFlag(Encryption.Aes)) {
                // Get the AES Key/IV for transformation
                CipherKeys.GetKeyAndIV(version, (uint) sizeCompressed, out byte[] key, out byte[] iv);

                rented = RentBuffer(Base64.GetMaxDecodedFromUtf8Length(length));
                length = DecodeBase64(src.AsSpan(0, length), rented);
                src = rented;

                // Decrypt the AES encrypted block
                Span<byte> data = src.AsSpan(0, length);
                new AESCipher(key, iv).Transform(data, data);
            }

            if (strict) {
                CheckSize("compressed", length, sizeCompressed);
            }
            if (flag.HasFlag(Encryption.Zlib)) {
                return UncompressBuffer(src, length, sizeRaw, strict, checkOnly);
            }
            if (strict) {
                CheckSize("uncompressed", length, sizeRaw);
            }
            return checkOnly ? Array.Empty<byte>() : src.AsSpan(0, length).ToArray();
        } finally {
            if (rented != null) {
                ReturnBuffer(rented);
            }
        }
    }

    private static void CheckSize(string name, long actual, ulong expected) {
        if ((ulong) actual != expected) {
            throw new InvalidDataException($"The {name} size is {actual} instead of {expected}.");
        }
    }

    /// <summary>Decodes src to dst, which must have room for it, and returns the decoded length.</summary>
    private static int DecodeBase64(ReadOnlySpan<byte> src, Span<byte> dst) {
        // Base64 without line breaks or other whitespace, which the decoder may skip, always decodes to this length.
        int padding = src.EndsWith("=="u8) ? 2 : src.EndsWith("="u8) ? 1 : 0;
        int expected = src.Length / 4 * 3 - padding;
        if (Base64.DecodeFromUtf8(src, dst, out _, out int written) == OperationStatus.Done && written == expected) {
            return written;
        }

        // Decode the base64 encoded string (handle both standard and URL-safe Base64)
        string b64 = Encoding.UTF8.GetString(src).Replace('-', '+').Replace('_', '/');
        byte[] decoded = Convert.FromBase64String(b64);
        decoded.CopyTo(dst);
        return decoded.Length;
    }

    // Encryption Routine: Zlib -> AES -> Base64
    public static byte[] Encrypt(PackVersion version, byte[] src, Encryption flag, out uint size, out uint sizeCompressed, out uint sizeEncoded) {
        byte[] pEncrypted;
        if (flag.HasFlag(Encryption.Zlib)) {
            pEncrypted = CompressBuffer(src);
        } else {
            pEncrypted = new byte[src.Length];
            Buffer.BlockCopy(src, 0, pEncrypted, 0, src.Length);
        }

        size = (uint) src.Length;
        sizeCompressed = (uint) pEncrypted.Length;

        if (flag.HasFlag(Encryption.Aes)) {
            // Get the AES Key/IV for transformation
            CipherKeys.GetKeyAndIV(version, sizeCompressed, out byte[] key, out byte[] iv);

            // Perform AES block encryption
            var pCipher = new AESCipher(key, iv);
            pCipher.TransformBlock(pEncrypted, 0, size, pEncrypted, 0);

            // Encode the encrypted data into a base64 encoded string
            pEncrypted = Encoding.UTF8.GetBytes(Convert.ToBase64String(pEncrypted));
        } else if (flag.HasFlag(Encryption.Xor)) {
            // Perform XOR block encryption
            pEncrypted = EncryptXor(version, pEncrypted, size, sizeCompressed);
        }

        sizeEncoded = (uint) pEncrypted.Length;

        return pEncrypted;
    }

    private static byte[] EncryptXor(PackVersion version, byte[] src, uint size, uint sizeCompressed) {
        CipherKeys.GetXorKey(version, out byte[] key);

        uint uBlock = size >> 2;
        uint uBlockOffset = 0;
        int nKeyOffset = 0;

        if (uBlock != 0) {
            while (uBlockOffset < uBlock) {
                uint pBlockData = BitConverter.ToUInt32(src, (int) (4 * uBlockOffset)) ^
                                  BitConverter.ToUInt32(key, 4 * nKeyOffset);
                Buffer.BlockCopy(BitConverter.GetBytes(pBlockData), 0, src, (int) (4 * uBlockOffset),
                    sizeof(uint));

                nKeyOffset = ((ushort) nKeyOffset + 1) & 0x1FF;
                uBlockOffset++;
            }
        }

        uBlock = (size & 3);
        if (uBlock != 0) {
            int nStart = (int) (4 * uBlockOffset);

            uBlockOffset = 0;
            nKeyOffset = 0;

            while (uBlockOffset < uBlock) {
                src[nStart + uBlockOffset++] ^= (byte) (key[nKeyOffset]);

                nKeyOffset = ((ushort) nKeyOffset + 1) & 0x7FF;
            }
        }

        return src;
    }

    private static byte[] UncompressBuffer(byte[] src, int length, ulong sizeRaw, bool strict, bool checkOnly) {
        if (checkOnly) {
            long size = MeasureContents(src, length, strict);
            if (strict) {
                CheckSize("uncompressed", size, sizeRaw);
            }
            return Array.Empty<byte>();
        }

        using System.IO.Stream decompressStream = OpenZlib(src, length, strict);
        using var resultStream = new MemoryStream();

        // The header has the size, so this normally fits without a copy. The data decides if the two differ.
        if (sizeRaw <= MaxTrustedSize && sizeRaw / MaxDeflateRatio <= (ulong) length) {
            byte[] contents = AllocateContents((int) sizeRaw);
            int total = 0;
            int read;
            while (total < contents.Length && (read = decompressStream.Read(contents, total, contents.Length - total)) > 0) {
                total += read;
            }
            int next = total == contents.Length ? decompressStream.ReadByte() : -1;
            if (next < 0) {
                if (strict) {
                    CheckSize("uncompressed", total, sizeRaw);
                }
                return total == contents.Length ? contents : contents.AsSpan(0, total).ToArray();
            }
            resultStream.Write(contents, 0, total);
            resultStream.WriteByte((byte) next);
        }

        decompressStream.CopyTo(resultStream);
        if (strict) {
            CheckSize("uncompressed", resultStream.Length, sizeRaw);
        }
        return resultStream.ToArray();
    }

    private static byte[] AllocateContents(int size) {
#if NET8_0_OR_GREATER
        return GC.AllocateUninitializedArray<byte>(size);
#else
        return new byte[size];
#endif
    }

    /// <summary>Decompresses everything without keeping it and returns the uncompressed length.</summary>
    private static long MeasureContents(byte[] src, int length, bool strict) {
        using System.IO.Stream decompressStream = OpenZlib(src, length, strict);
        byte[] window = ArrayPool<byte>.Shared.Rent(CheckWindow);
        try {
            long total = 0;
            int read;
            while ((read = decompressStream.Read(window, 0, window.Length)) > 0) {
                total += read;
                if (total > MaxContents) {
                    throw new IOException("Stream was too long.");
                }
            }
            return total;
        } finally {
            ArrayPool<byte>.Shared.Return(window);
        }
    }

    // Only strict looks at the two header bytes and the four checksum bytes that zlib puts around the deflate data.
    private static System.IO.Stream OpenZlib(byte[] src, int length, bool strict) {
        if (strict) {
#if NET8_0_OR_GREATER
            return new ZLibStream(new MemoryStream(src, 0, length), CompressionMode.Decompress);
#else
            throw new PlatformNotSupportedException();
#endif
        }
        return new DeflateStream(new MemoryStream(src, 2, length - 6), CompressionMode.Decompress);
    }

    private static byte[] CompressBuffer(byte[] src) {
        using var outputStream = new MemoryStream();

        // Add Zlib header bytes
        outputStream.WriteByte(0x78); // CMF byte (compression method and flags)
        outputStream.WriteByte(0x9C); // Additional flags byte (default compression)

        using (var compressionStream = new DeflateStream(outputStream, CompressionMode.Compress, true)) {
            compressionStream.Write(src, 0, src.Length);
        }

        // Calculate and append Adler-32 checksum
        uint adler32 = CalculateAdler32(src);
        byte[] checksumBytes = [
            (byte) ((adler32 >> 24) & 0xFF),
            (byte) ((adler32 >> 16) & 0xFF),
            (byte) ((adler32 >> 8) & 0xFF),
            (byte) (adler32 & 0xFF),
        ];
        outputStream.Write(checksumBytes, 0, 4);

        return outputStream.ToArray();
    }

    // Adler-32 checksum calculation (needed for Zlib format)
    private static uint CalculateAdler32(byte[] data) {
        // ReSharper disable once InconsistentNaming
        const uint BASE = 65521;
        uint a = 1, b = 0;

        foreach (byte byteData in data) {
            a = (a + byteData) % BASE;
            b = (b + a) % BASE;
        }

        return (b << 16) | a;
    }
}
