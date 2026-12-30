using System.IO.Compression;
using System.Text;
using Maple2.File.IO.Crypto;
using Maple2.File.IO.Crypto.Common;
using Maple2.File.IO.Nif;
using Maple2.File.Parser;
using Maple2.File.Parser.Tools;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

// NifParser reads files on other threads, ahead of the caller, who should not be able to tell. These tests need no
// game data, so they run without MS2_DATA_FOLDER.
[TestClass]
public class NifReadAheadTest {
    private const int FileCount = 500;
    private const int BrokenFile = 40;
    private const int WrongSizeFile = 41;

    private static readonly string[] ExpectedPaths = Enumerable.Range(1, FileCount)
        .Where(i => i % 3 != 0 && i != BrokenFile)
        .Select(i => $"/model/{i}.nif")
        .ToArray();

    private DirectoryInfo directory = null!;
    private string archive = null!;

    [TestInitialize]
    public void WriteArchive() {
        directory = Directory.CreateTempSubdirectory();
        archive = Path.Combine(directory.FullName, "Test.m2d");
        const Encryption flag = Encryption.Aes | Encryption.Zlib;

        using var data = new MemoryStream();
        using var table = new MemoryStream();
        var row = new BinaryWriter(table);
        var names = new StringBuilder();
        for (int i = 1; i <= FileCount; i++) {
            names.Append($"{i},{i}.{(i % 3 == 0 ? "txt" : "nif")}\r\n");
            byte[] encoded = CryptoManager.Encrypt(PackVersion.MS2F, Compress(Content(i)), Encryption.Aes, out _, out uint compressed, out _);
            if (i == BrokenFile) {
                encoded.AsSpan().Fill((byte) '!');
            }
            row.Write(0);
            row.Write(i);
            row.Write((uint) flag);
            row.Write(0);
            row.Write(data.Length);
            row.Write((long) encoded.Length);
            row.Write((long) compressed);
            row.Write(i == WrongSizeFile ? ulong.MaxValue : (ulong) Content(i).Length);
            data.Write(encoded);
        }
        System.IO.File.WriteAllBytes(archive, data.ToArray());

        byte[] list = CryptoManager.Encrypt(PackVersion.MS2F, Encoding.ASCII.GetBytes(names.ToString()), flag, out uint listSize, out uint listCompressed, out uint listEncoded);
        byte[] rows = CryptoManager.Encrypt(PackVersion.MS2F, table.ToArray(), flag, out uint tableSize, out uint tableCompressed, out uint tableEncoded);
        using var writer = new BinaryWriter(System.IO.File.Create(Path.ChangeExtension(archive, ".m2h")));
        writer.Write((uint) PackVersion.MS2F);
        writer.Write(0);
        foreach (long value in new long[] { tableCompressed, tableEncoded, listSize, listCompressed, listEncoded, FileCount, tableSize }) {
            writer.Write(value);
        }
        writer.Write(list);
        writer.Write(rows);
    }

    [TestCleanup]
    public void DeleteArchive() => directory.Delete(recursive: true);

    private static byte[] Content(int file) {
        byte[] content = new byte[100 + file * 37 % 5000];
        new Random(file).NextBytes(content);
        return content;
    }

    private static byte[] Compress(byte[] content) {
        using var buffer = new MemoryStream();
        using (var zlib = new ZLibStream(buffer, CompressionLevel.Optimal, true)) {
            zlib.Write(content);
        }
        return buffer.ToArray();
    }

    [TestMethod]
    public void FilesComeInOrderWithoutTheBrokenOne() {
        using var reader = new PrefixedM2dReader("/model/", archive);
        TextWriter previous = Console.Error;
        using var errors = new StringWriter();
        Console.SetError(errors);
        try {
            var parser = new NifParser([reader]);
            for (int pass = 0; pass < 2; pass++) {
                (uint llid, string relpath, NifDocument document)[] files = parser.Parse().ToArray();
                CollectionAssert.AreEqual(ExpectedPaths, files.Select(file => file.relpath).ToArray());
                Assert.IsTrue(files.All(file => file.llid == LlidHash.Hash(file.relpath) && file.document.RelPath == file.relpath));
            }
        } finally {
            Console.SetError(previous);
        }
        string[] lines = errors.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.AreEqual(2, lines.Length, errors.ToString());
        StringAssert.StartsWith(lines[0], $"[NifParser] Failed to decrypt: /model/{BrokenFile}.nif from /model/ (FileIndex={BrokenFile}): ");
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ParallelForEachGetsEveryFile() {
        using var reader = new PrefixedM2dReader("/model/", archive);
        var paths = new System.Collections.Concurrent.ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.ForEach(new NifParser([reader]).Parse(), file => paths.Add(file.relpath));
        CollectionAssert.AreEquivalent(ExpectedPaths, paths);
    }

    [TestMethod]
    public void NothingReadsTheArchiveAfterLeavingEarly() {
        for (int i = 0; i < 20; i++) {
            using (var reader = new PrefixedM2dReader("/model/", archive)) {
                Assert.AreEqual(ExpectedPaths[0], new NifParser([reader]).Parse().First().relpath);
            }
            using FileStream reopened = System.IO.File.Open(archive, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
    }
}
