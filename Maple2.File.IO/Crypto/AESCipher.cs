using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Maple2.File.IO.Crypto {
    public class AESCipher {
        private const int BlockBytes = 16;
        // Keystream blocks made per call when the platform cipher does the work. Large enough that the
        // call overhead disappears, small enough to stay in the L1 cache.
        private const int BatchBlocks = 128;

        private readonly byte[] iv;
#if NET8_0_OR_GREATER
        // Set when the CPU encrypts blocks itself. Creating the platform cipher costs more than
        // decrypting a small file, so it is only created when this is null.
        private readonly byte[]? roundKeys;
#endif
        private readonly ICryptoTransform? encryptor;

        public int BlockSize => BlockBytes;

        /*
         * Constructs a new AES-CTR cipher.
         *
         * @param userKey A 32-byte User Key
         * @param iv A 16-byte IV Chain
         *
        */
        public AESCipher(byte[] userKey, byte[] iv) {
            this.iv = iv;

#if NET8_0_OR_GREATER
            if (AesNiCtr.IsSupported && userKey?.Length == AesNiCtr.KeyBytes && iv?.Length == BlockBytes) {
                roundKeys = new byte[AesNiCtr.RoundKeyBytes];
                AesNiCtr.ExpandKey(userKey, roundKeys);
                return;
            }
#endif
            encryptor = CreateEncryptor(userKey);
        }

        /*
         * Transforms a block, encrypting/decrypting the specified data.
         *
         * @param src The raw buffer (of either encrypted or decrypted data)
         * @param offset The initial offset of the source buffer
         * @param size The length of the block (in bytes) to be transformed
         * @param dst The destination buffer (of now-decrypted or now-encrypted data)
         * @param initialOffset The initial offset of the destination buffer
         *
         * @return The length of the block that was transformed
         *
        */
        public uint TransformBlock(byte[] src, int offset, uint size, byte[] dst, int initialOffset) {
            if (size == 0) {
                return size;
            }

            // A trailing partial block is transformed whole when the destination has room for it, and
            // blocks past the end of the destination only advance the counter.
            long blocks = ((long) size + BlockBytes - 1) / BlockBytes;
            long count = Math.Min(blocks * BlockBytes, dst.Length);

            // Buffers too short for the request must still fail where they always did, and overlapping
            // ones still feed on their own output, so both keep the one block at a time loop.
            bool bulk = iv.Length == BlockBytes && offset >= 0 && initialOffset >= 0 &&
                        offset + count <= src.Length && initialOffset + count <= dst.Length &&
                        (src != dst || offset == initialOffset);
            if (!bulk) {
                TransformBlockwise(src, offset, size, dst, initialOffset);
                return size;
            }

            Transform(src.AsSpan(offset, (int) count), dst.AsSpan(initialOffset, (int) count));

            // Transform stopped at the end of the destination.
            ulong high = BinaryPrimitives.ReadUInt64BigEndian(iv);
            ulong low = BinaryPrimitives.ReadUInt64BigEndian(iv.AsSpan(8));
            AdvanceCounter(ref high, ref low, (ulong) (blocks - (count + BlockBytes - 1) / BlockBytes));
            BinaryPrimitives.WriteUInt64BigEndian(iv, high);
            BinaryPrimitives.WriteUInt64BigEndian(iv.AsSpan(8), low);
            return size;
        }

        /// <summary>
        /// Encrypts or decrypts the next part of the data. The buffers must be the same length, and either the
        /// same memory or not overlapping. A length that is not a whole number of blocks ends the data.
        /// </summary>
        internal void Transform(ReadOnlySpan<byte> source, Span<byte> destination) {
            ulong high = BinaryPrimitives.ReadUInt64BigEndian(iv);
            ulong low = BinaryPrimitives.ReadUInt64BigEndian(iv.AsSpan(8));
#if NET8_0_OR_GREATER
            if (roundKeys != null) {
                AesNiCtr.Transform(roundKeys, high, low, source, destination);
            } else {
                Transform(encryptor!, high, low, source, destination);
            }
#else
            Transform(encryptor!, high, low, source, destination);
#endif
            AdvanceCounter(ref high, ref low, ((ulong) source.Length + BlockBytes - 1) / BlockBytes);
            BinaryPrimitives.WriteUInt64BigEndian(iv, high);
            BinaryPrimitives.WriteUInt64BigEndian(iv.AsSpan(8), low);
        }

        private static void AdvanceCounter(ref ulong high, ref ulong low, ulong blocks) {
            ulong next = low + blocks;
            if (next < low) {
                high++;
            }
            low = next;
        }

        private static ICryptoTransform CreateEncryptor(byte[]? userKey) {
            using var algorithm = Aes.Create();
            algorithm.Mode = CipherMode.ECB;
            algorithm.Padding = PaddingMode.None;
            return algorithm.CreateEncryptor(userKey!, new byte[BlockBytes]);
        }

        private static void Transform(ICryptoTransform encryptor, ulong high, ulong low, ReadOnlySpan<byte> source, Span<byte> destination) {
            byte[] counters = new byte[Math.Min(BatchBlocks, (source.Length + BlockBytes - 1) / BlockBytes) * BlockBytes];
            byte[] keystream = new byte[counters.Length];
            for (int done = 0, length; done < source.Length; done += length) {
                length = Math.Min(counters.Length, source.Length - done);
                int batch = (length + BlockBytes - 1) / BlockBytes * BlockBytes;
                for (int i = 0; i < batch; i += BlockBytes) {
                    BinaryPrimitives.WriteUInt64BigEndian(counters.AsSpan(i), high);
                    BinaryPrimitives.WriteUInt64BigEndian(counters.AsSpan(i + 8), low);
                    AdvanceCounter(ref high, ref low, 1);
                }
                encryptor.TransformBlock(counters, 0, batch, keystream, 0);
                Xor(source.Slice(done, length), keystream, destination.Slice(done, length));
            }
        }

        /// <summary>XORs source with a key at least as long as it.</summary>
        private static void Xor(ReadOnlySpan<byte> source, ReadOnlySpan<byte> key, Span<byte> destination) {
            int i = 0;
            for (; i + sizeof(ulong) <= source.Length; i += sizeof(ulong)) {
                // The byte order used does not matter for an XOR, as long as it is the same throughout.
                ulong value = BinaryPrimitives.ReadUInt64LittleEndian(source.Slice(i)) ^ BinaryPrimitives.ReadUInt64LittleEndian(key.Slice(i));
                BinaryPrimitives.WriteUInt64LittleEndian(destination.Slice(i), value);
            }
            for (; i < source.Length; i++) {
                destination[i] = (byte) (source[i] ^ key[i]);
            }
        }

        private void TransformBlockwise(byte[] src, int offset, uint size, byte[] dst, int initialOffset) {
            byte[] xorBlock = new byte[BlockBytes];
            for (int i = 0; i < size; i += BlockBytes) {
#if NET8_0_OR_GREATER
                if (roundKeys != null) {
                    ulong high = BinaryPrimitives.ReadUInt64BigEndian(iv);
                    ulong low = BinaryPrimitives.ReadUInt64BigEndian(iv.AsSpan(8));
                    xorBlock.AsSpan().Clear();
                    AesNiCtr.Transform(roundKeys, high, low, xorBlock, xorBlock);
                } else {
                    encryptor!.TransformBlock(iv, 0, iv.Length, xorBlock, 0);
                }
#else
                encryptor!.TransformBlock(iv, 0, iv.Length, xorBlock, 0);
#endif
                IncrementCounter();

                for (int j = 0; j < xorBlock.Length; j++) {
                    if ((i + j) >= dst.Length) {
                        break;
                    }

                    dst[initialOffset + i + j] = (byte) (src[offset + i + j] ^ xorBlock[j]);
                }
            }
        }

        // Increments the XOR block counter.
        private void IncrementCounter() {
            for (int i = iv.Length - 1; i >= 0; i--) {
                if (++iv[i] != 0)
                    break;
            }
        }
    }
}
