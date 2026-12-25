#if NET8_0_OR_GREATER
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using AesNi = System.Runtime.Intrinsics.X86.Aes;

namespace Maple2.File.IO.Crypto;

/// <summary>
/// AES-256 in counter mode on the x86 AES instructions. Other CPUs use the platform cipher, see
/// <see cref="AESCipher"/>.
/// </summary>
internal static class AesNiCtr {
    public const int KeyBytes = 32;
    public const int RoundKeyBytes = 15 * 16;

    public static bool IsSupported => AesNi.IsSupported;

    public static void ExpandKey(ReadOnlySpan<byte> key, Span<byte> roundKeys) {
        key.Slice(0, KeyBytes).CopyTo(roundKeys);
        Span<uint> words = MemoryMarshal.Cast<byte, uint>(roundKeys.Slice(0, RoundKeyBytes));
        uint roundConstant = 1;
        for (int i = KeyBytes / 4; i < words.Length; i++) {
            uint word = words[i - 1];
            if (i % 8 == 0) {
                word = SubstituteWord(BitOperations.RotateRight(word, 8)) ^ roundConstant;
                roundConstant <<= 1;
            } else if (i % 8 == 4) {
                word = SubstituteWord(word);
            }
            words[i] = words[i - 8] ^ word;
        }
    }

    // The last encryption round also shifts rows, which does nothing when all four columns are equal.
    private static uint SubstituteWord(uint word) {
        return AesNi.EncryptLast(Vector128.Create(word).AsByte(), Vector128<byte>.Zero).AsUInt32().ToScalar();
    }

    /// <summary>
    /// XORs source with the keystream that starts at the given big-endian counter. The buffers must be the
    /// same length, and either the same memory or not overlapping.
    /// </summary>
    public static void Transform(ReadOnlySpan<byte> roundKeys, ulong high, ulong low, ReadOnlySpan<byte> source, Span<byte> destination) {
        ReadOnlySpan<Vector128<byte>> keys = MemoryMarshal.Cast<byte, Vector128<byte>>(roundKeys.Slice(0, RoundKeyBytes));
        destination = destination.Slice(0, source.Length);
        ref byte src = ref MemoryMarshal.GetReference(source);
        ref byte dst = ref MemoryMarshal.GetReference(destination);
        nuint offset = 0;
        nuint length = (nuint) source.Length;

        // Eight blocks at a time keeps the AES units busy, since each round takes several cycles but a new
        // one can start every cycle.
        while (length - offset >= 128) {
            Vector128<byte> key = keys[0];
            Vector128<byte> b0 = NextCounter(ref high, ref low) ^ key;
            Vector128<byte> b1 = NextCounter(ref high, ref low) ^ key;
            Vector128<byte> b2 = NextCounter(ref high, ref low) ^ key;
            Vector128<byte> b3 = NextCounter(ref high, ref low) ^ key;
            Vector128<byte> b4 = NextCounter(ref high, ref low) ^ key;
            Vector128<byte> b5 = NextCounter(ref high, ref low) ^ key;
            Vector128<byte> b6 = NextCounter(ref high, ref low) ^ key;
            Vector128<byte> b7 = NextCounter(ref high, ref low) ^ key;
            for (int round = 1; round < 14; round++) {
                key = keys[round];
                b0 = AesNi.Encrypt(b0, key);
                b1 = AesNi.Encrypt(b1, key);
                b2 = AesNi.Encrypt(b2, key);
                b3 = AesNi.Encrypt(b3, key);
                b4 = AesNi.Encrypt(b4, key);
                b5 = AesNi.Encrypt(b5, key);
                b6 = AesNi.Encrypt(b6, key);
                b7 = AesNi.Encrypt(b7, key);
            }
            key = keys[14];
            (AesNi.EncryptLast(b0, key) ^ Vector128.LoadUnsafe(ref src, offset)).StoreUnsafe(ref dst, offset);
            (AesNi.EncryptLast(b1, key) ^ Vector128.LoadUnsafe(ref src, offset + 16)).StoreUnsafe(ref dst, offset + 16);
            (AesNi.EncryptLast(b2, key) ^ Vector128.LoadUnsafe(ref src, offset + 32)).StoreUnsafe(ref dst, offset + 32);
            (AesNi.EncryptLast(b3, key) ^ Vector128.LoadUnsafe(ref src, offset + 48)).StoreUnsafe(ref dst, offset + 48);
            (AesNi.EncryptLast(b4, key) ^ Vector128.LoadUnsafe(ref src, offset + 64)).StoreUnsafe(ref dst, offset + 64);
            (AesNi.EncryptLast(b5, key) ^ Vector128.LoadUnsafe(ref src, offset + 80)).StoreUnsafe(ref dst, offset + 80);
            (AesNi.EncryptLast(b6, key) ^ Vector128.LoadUnsafe(ref src, offset + 96)).StoreUnsafe(ref dst, offset + 96);
            (AesNi.EncryptLast(b7, key) ^ Vector128.LoadUnsafe(ref src, offset + 112)).StoreUnsafe(ref dst, offset + 112);
            offset += 128;
        }

        while (offset < length) {
            Vector128<byte> block = NextCounter(ref high, ref low) ^ keys[0];
            for (int round = 1; round < 14; round++) {
                block = AesNi.Encrypt(block, keys[round]);
            }
            block = AesNi.EncryptLast(block, keys[14]);
            if (length - offset >= 16) {
                (block ^ Vector128.LoadUnsafe(ref src, offset)).StoreUnsafe(ref dst, offset);
                offset += 16;
                continue;
            }

            for (int i = 0; offset < length; i++, offset++) {
                Unsafe.Add(ref dst, offset) = (byte) (Unsafe.Add(ref src, offset) ^ block.GetElement(i));
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<byte> NextCounter(ref ulong high, ref ulong low) {
        Vector128<byte> counter = Vector128.Create(BinaryPrimitives.ReverseEndianness(high), BinaryPrimitives.ReverseEndianness(low)).AsByte();
        if (++low == 0) {
            high++;
        }
        return counter;
    }
}
#endif
