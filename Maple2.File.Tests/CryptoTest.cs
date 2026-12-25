using System.IO.Compression;
using System.Security.Cryptography;
using Maple2.File.IO;
using Maple2.File.IO.Crypto;
using Maple2.File.IO.Crypto.Common;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class CryptoTest {
    [TestMethod]
    [DataRow(1)]
    [DataRow(15)]
    [DataRow(16)]
    [DataRow(127)]
    [DataRow(128)]
    [DataRow(5000)]
    public void CipherMatchesCounterModeAndCarriesTheCounter(int length) {
        var random = new Random(length);
        byte[] key = new byte[32];
        byte[] data = new byte[length];
        random.NextBytes(key);
        random.NextBytes(data);
        // Four blocks before the low half of the counter overflows.
        byte[] iv = [1, 2, 3, 4, 5, 6, 7, 8, 255, 255, 255, 255, 255, 255, 255, 252];

        byte[] expected = data.ToArray();
        byte[] counter = iv.ToArray();
        using (var aes = Aes.Create()) {
            aes.Key = key;
            for (int i = 0; i < length; i += 16) {
                byte[] block = aes.EncryptEcb(counter, PaddingMode.None);
                for (int j = i; j < Math.Min(i + 16, length); j++) {
                    expected[j] ^= block[j - i];
                }
                for (int j = 15; j >= 0 && ++counter[j] == 0; j--) { }
            }
        }

        var cipher = new AESCipher(key, iv);
        Assert.AreEqual((uint) length, cipher.TransformBlock(data, 0, (uint) length, data, 0));
        CollectionAssert.AreEqual(expected, data);
        CollectionAssert.AreEqual(counter, iv);
    }

    [TestMethod]
    [DataRow(Encryption.Aes)]
    [DataRow(Encryption.Aes | Encryption.Zlib)]
    public void EntriesRoundTrip(Encryption flag) {
        foreach (PackVersion version in Enum.GetValues<PackVersion>()) {
            foreach (int length in new[] { 1, 2, 3, 100, 2049, 70000 }) {
                byte[] data = Sample(length);
                byte[] encoded = CryptoManager.Encrypt(version, data, flag, out uint size, out uint compressed, out _);
                using var archive = new TestArchive(version, flag, encoded, compressed, size);
                CollectionAssert.AreEqual(data, archive.Read());
                archive.Check();
            }
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2051)]
    [DataRow(70000)]
    public void XorEntriesAreDecoded(int length) {
        const Encryption xorZlib = Encryption.Xor | Encryption.Zlib;
        byte[] data = Sample(length);
        using var buffer = new MemoryStream();
        using (var zlib = new ZLibStream(buffer, CompressionLevel.Optimal, true)) {
            zlib.Write(data);
        }

        foreach (PackVersion version in Enum.GetValues<PackVersion>()) {
            // Encrypt writes AES for this flag, but reading an entry applies the same XOR as writing one.
            byte[] encoded = Decode(version, Encryption.Xor, buffer.ToArray());
            CollectionAssert.AreNotEqual(buffer.ToArray(), encoded);
            CollectionAssert.AreEqual(buffer.ToArray(), Decode(version, Encryption.Xor, encoded));
            CollectionAssert.AreEqual(data, Decode(version, xorZlib, encoded));
        }

        byte[] Decode(PackVersion version, Encryption flag, byte[] encoded) {
            using var archive = new TestArchive(version, flag, encoded, (uint) encoded.Length, (ulong) (flag == Encryption.Xor ? encoded.Length : length));
            archive.Check();
            return archive.Read();
        }
    }

    [TestMethod]
    public void UrlSafeAndWrappedBase64AreAccepted() {
        byte[] data = Sample(40000);
        byte[] encoded = CryptoManager.Encrypt(PackVersion.MS2F, data, Encryption.Aes | Encryption.Zlib, out uint size, out uint compressed, out _);
        string text = System.Text.Encoding.ASCII.GetString(encoded);
        string urlSafe = text.Replace('+', '-').Replace('/', '_');
        Assert.AreNotEqual(text, urlSafe);

        foreach (string variant in new[] { urlSafe, text.Insert(10, "\r\n"), urlSafe.Insert(text.Length / 2, " \t") }) {
            using var archive = new TestArchive(PackVersion.MS2F, Encryption.Aes | Encryption.Zlib, System.Text.Encoding.ASCII.GetBytes(variant), compressed, size);
            CollectionAssert.AreEqual(data, archive.Read());
            archive.Check();
        }
    }

    [TestMethod]
    public void OnlyCheckingFindsAWrongRawSize() {
        byte[] data = Sample(5000);
        byte[] encoded = CryptoManager.Encrypt(PackVersion.MS2F, data, Encryption.Aes | Encryption.Zlib, out _, out uint compressed, out _);
        foreach (ulong size in new ulong[] { 1, 4999, 5001, uint.MaxValue, ulong.MaxValue }) {
            using var archive = new TestArchive(PackVersion.MS2F, Encryption.Aes | Encryption.Zlib, encoded, compressed, size);
            CollectionAssert.AreEqual(data, archive.Read());
            Assert.ThrowsException<InvalidDataException>(archive.Check);
        }
    }

    [TestMethod]
    public void OnlyCheckingFindsAWrongCompressedSize() {
        byte[] data = Sample(5000);
        byte[] encoded = CryptoManager.Encrypt(PackVersion.MS2F, data, Encryption.Aes | Encryption.Zlib, out uint size, out uint compressed, out _);
        // The key depends on the compressed size modulo 128, so this one still decrypts.
        using var archive = new TestArchive(PackVersion.MS2F, Encryption.Aes | Encryption.Zlib, encoded, compressed + 128, size);
        CollectionAssert.AreEqual(data, archive.Read());
        Assert.ThrowsException<InvalidDataException>(archive.Check);
    }

    [TestMethod]
    public void OnlyCheckingFindsAWrongChecksum() {
        byte[] data = Sample(5000);
        using var buffer = new MemoryStream();
        using (var stream = new ZLibStream(buffer, CompressionLevel.Optimal, true)) {
            stream.Write(data);
        }
        byte[] zlib = buffer.ToArray();
        zlib[^1] ^= 1;
        byte[] encoded = CryptoManager.Encrypt(PackVersion.MS2F, zlib, Encryption.Aes, out _, out uint compressed, out _);
        using var archive = new TestArchive(PackVersion.MS2F, Encryption.Aes | Encryption.Zlib, encoded, compressed, (ulong) data.Length);
        CollectionAssert.AreEqual(data, archive.Read());
        Assert.ThrowsException<InvalidDataException>(archive.Check);
    }

    [TestMethod]
    public void CheckingFailsWhenReadingFails() {
        byte[] data = Sample(3000);
        byte[] encoded = CryptoManager.Encrypt(PackVersion.MS2F, data, Encryption.Aes | Encryption.Zlib, out uint size, out uint compressed, out _);
        int failures = 0;
        for (int i = 0; i < encoded.Length; i += 7) {
            foreach (char replacement in "A/!") {
                byte[] corrupted = encoded.ToArray();
                corrupted[i] = (byte) replacement;
                using var archive = new TestArchive(PackVersion.MS2F, Encryption.Aes | Encryption.Zlib, corrupted, compressed, size);
                if (MessageOf(() => archive.Read()) != null) {
                    Assert.IsNotNull(MessageOf(archive.Check));
                    failures++;
                }
            }
        }
        Assert.IsTrue(failures > 0);
    }

    private static byte[] Sample(int length) {
        var random = new Random(1);
        byte[] data = new byte[length];
        for (int i = 0; i < length;) {
            if (i > 0 && random.Next(3) != 0) {
                int distance = random.Next(1, Math.Min(i, 40000) + 1);
                for (int count = random.Next(3, 300); count > 0 && i < length; count--, i++) {
                    data[i] = data[i - distance];
                }
            } else {
                data[i++] = (byte) random.Next(256);
            }
        }
        return data;
    }

    private static string? MessageOf(Action action) {
        try {
            action();
            return null;
        } catch (InvalidDataException ex) {
            return ex.Message;
        }
    }

    /// <summary>An archive of one entry in a temporary directory.</summary>
    private sealed class TestArchive : IDisposable {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();
        private readonly M2dReader reader;

        public TestArchive(PackVersion version, Encryption flag, byte[] encoded, uint compressed, ulong size) {
            string path = Path.Combine(directory.FullName, "Test.m2d");
            System.IO.File.WriteAllBytes(path, encoded);

            byte[] table;
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer)) {
                if (version == PackVersion.MS2F) {
                    writer.Write(0);
                    writer.Write(1);
                    writer.Write((uint) flag);
                    writer.Write(0);
                    writer.Write(0UL);
                    writer.Write(encoded.Length);
                    writer.Write(0);
                    writer.Write((ulong) compressed);
                    writer.Write(size);
                } else {
                    writer.Write((uint) flag);
                    writer.Write(1);
                    writer.Write(encoded.Length);
                    if (version != PackVersion.NS2F) {
                        writer.Write(0);
                    }
                    writer.Write((ulong) compressed);
                    writer.Write(size);
                    writer.Write(0UL);
                }
                table = buffer.ToArray();
            }

            const Encryption headerFlag = Encryption.Aes | Encryption.Zlib;
            byte[] encodedList = CryptoManager.Encrypt(version, "1,test.bin\r\n"u8.ToArray(), headerFlag, out uint listSize, out uint listCompressed, out uint listEncoded);
            byte[] encodedTable = CryptoManager.Encrypt(version, table, headerFlag, out uint tableSize, out uint tableCompressed, out uint tableEncoded);
            using (var writer = new BinaryWriter(System.IO.File.Create(Path.ChangeExtension(path, ".m2h")))) {
                writer.Write((uint) version);
                if (version == PackVersion.MS2F) {
                    writer.Write(0);
                    WriteSizes(tableCompressed, tableEncoded, listSize, listCompressed, listEncoded, 1, tableSize);
                } else {
                    writer.Write(1);
                    if (version == PackVersion.NS2F) {
                        WriteSizes(tableCompressed, tableEncoded, listSize, listCompressed, listEncoded, tableSize);
                    } else {
                        writer.Write(0);
                        WriteSizes(tableCompressed, tableEncoded, listCompressed, listEncoded, tableSize, listSize);
                    }
                }
                writer.Write(encodedList);
                writer.Write(encodedTable);

                void WriteSizes(params ulong[] sizes) {
                    foreach (ulong value in sizes) {
                        writer.Write(value);
                    }
                }
            }
            reader = new M2dReader(path);
        }

        public byte[] Read() => reader.GetBytes(reader.Files[0]);

        public void Check() => reader.CheckEntry(reader.Files[0]);

        public void Dispose() {
            reader.Dispose();
            directory.Delete(recursive: true);
        }
    }
}
