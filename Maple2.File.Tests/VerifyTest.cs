using System.Diagnostics;
using System.IO.Compression;
using Maple2.File.IO;
using Maple2.File.IO.Crypto;
using Maple2.File.IO.Crypto.Common;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class VerifyTest {
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task EmptyArchiveFailsVerification(bool includeValidArchive) {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try {
            string empty = Path.Combine(directory.FullName, "Empty.m2d");
            // Synthetic MS2F header with zero records, a blank CRLF file list and one table padding byte.
            System.IO.File.WriteAllBytes(empty, []);
            System.IO.File.WriteAllBytes(Path.ChangeExtension(empty, ".m2h"), Convert.FromBase64String(
                "TVMyRgAAAAAJAAAAAAAAAAwAAAAAAAAAAgAAAAAAAAAKAAAAAAAAABAAAAAAAAAAAAAAAAAAAAABAAAAAAAAAHJ3NTdCUVJ4MCtqejdBPT10K2hFbEJjWTdWY0E="));
            using (var reader = new M2dReader(empty)) {
                Assert.AreEqual(0, reader.Files.Count);
            }

            string valid = Path.Combine(directory.FullName, "Valid.m2d");
            if (includeValidArchive) {
                // MS2Create MS2F output for example.txt containing "test\n".
                System.IO.File.WriteAllBytes(valid, Convert.FromBase64String("dlprcmJsbjRyTjZzNG9COEFBPT0="));
                System.IO.File.WriteAllBytes(Path.ChangeExtension(valid, ".m2h"), Convert.FromBase64String(
                    "TVMyRgAAAAAdAAAAAAAAACgAAAAAAAAADwAAAAAAAAAXAAAAAAAAACAAAAAAAAAAAQAAAAAAAAAwAAAAAAAAAG85Vkx3ZlpHK3I0UktQOE14cWFua3ZaQ2JjY2l6NTQ9TnlBVkpjMGRNMnJvRkc3ZkxHclNCY3dPNE5jZnF2TFZ0OFUzLzJFPQ=="));
            }

            (string output, string errors) = await VerifyFailure(directory.FullName);
            StringAssert.Contains(output, $"[FAIL] {empty}  (0/0 entries,");
            Assert.IsFalse(output.Contains("All entries verified successfully."), output);
            StringAssert.Contains(errors, $"{empty} :: Archive contains no entries.");
            Assert.IsFalse(errors.Contains("could not be decrypted"), errors);
            if (includeValidArchive) {
                StringAssert.Contains(output, $"[OK] {valid}  (1/1 entries,");
            }
        } finally {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("checksum cut off", "3.txt -> ")]
    [DataRow("wrong checksum", "3.txt -> ")]
    [DataRow("wrong size", "The uncompressed size is 300 instead of 301.")]
    [DataRow("wrong list size", "<archive open> -> The uncompressed size is")]
    [DataRow("wrong table size", "<archive open> -> The uncompressed size is")]
    [DataRow("two rows for one file", "<archive open> -> The file list has 3 files, but the file table has 4.")]
    [DataRow("row beyond the count", "<archive open> -> The file table goes on after its 3 rows.")]
    [DataRow("gap in the numbers", "<archive open> -> File 3 of the file list has the number 4.")]
    public async Task DamagedArchiveFailsVerification(string damage, string? error = null) {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try {
            string path = Path.Combine(directory.FullName, "Test.m2d");
            WriteArchive(path, damage);
            // Reading goes on without an error in all of these cases, so only MS2Verify can tell.
            using (var reader = new M2dReader(path)) {
                Assert.AreEqual(3, reader.Files.Count(file => reader.GetBytes(file).Length > 0));
            }

            (int exitCode, string output, string errors) = await Verify(path);
            Assert.AreEqual(error == null ? 0 : 1, exitCode, errors);
            StringAssert.Contains(errors, error ?? string.Empty);
            if (error?.StartsWith("<archive open>") != true) {
                StringAssert.Contains(output, error == null ? "(3/3 entries," : "(2/3 entries,");
            }
        } finally {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public async Task EveryEntryOfABigArchiveIsChecked() {
        // Enough for several threads. Big files are checked on their own and small ones in batches, and some of both are damaged.
        int[] lengths = Enumerable.Range(0, 100).Select(i => i % 20 == 6 ? 1_500_000 : 5_000).ToArray();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try {
            string path = Path.Combine(directory.FullName, "Test.m2d");
            WriteArchive(path, "wrong checksum", lengths, i => i % 9 == 0);
            using var reader = new M2dReader(path);

            (int exitCode, string output, string errors) = await Verify(path);
            Assert.AreEqual(1, exitCode, errors);
            StringAssert.Contains(output, "(89/100 entries,");
            string[] failed = errors.Split('\n').Where(line => line.Contains(".txt -> ")).ToArray();
            Assert.AreEqual(11, failed.Length, errors);
            for (int i = 0; i < failed.Length; i++) {
                StringAssert.Contains(failed[i], $":: {(i + 1) * 9}.txt -> ");
            }
        } finally {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>Writes an MS2F archive of three files, of which the last or the header has the given damage.</summary>
    private static void WriteArchive(string path, string damage) => WriteArchive(path, damage, [100, 200, 300], i => i == 3);

    private static void WriteArchive(string path, string damage, int[] lengths, Predicate<int> isDamaged) {
        using var data = new MemoryStream();
        using var table = new MemoryStream();
        var row = new BinaryWriter(table);
        int rows = 0;
        for (int i = 1; i <= lengths.Length; i++) {
            AddFile(i, isDamaged(i) ? damage : string.Empty);
        }
        if (damage is "two rows for one file" or "row beyond the count") {
            AddFile(lengths.Length, string.Empty);
        }
        if (damage == "row beyond the count") {
            rows--;
        }
        System.IO.File.WriteAllBytes(path, data.ToArray());

        const Encryption flag = Encryption.Aes | Encryption.Zlib;
        byte[] names = System.Text.Encoding.ASCII.GetBytes(string.Concat(lengths.Select((_, i) =>
            $"{(damage == "gap in the numbers" && i == lengths.Length - 1 ? i + 2 : i + 1)},{i + 1}.txt\r\n")));
        byte[] list = CryptoManager.Encrypt(PackVersion.MS2F, names, flag, out uint listSize, out uint listCompressed, out uint listEncoded);
        byte[] encodedTable = CryptoManager.Encrypt(PackVersion.MS2F, table.ToArray(), flag, out uint tableSize, out uint tableCompressed, out uint tableEncoded);
        using var writer = new BinaryWriter(System.IO.File.Create(Path.ChangeExtension(path, ".m2h")));
        writer.Write((uint) PackVersion.MS2F);
        writer.Write(0);
        foreach (long value in new long[] {
                     tableCompressed, tableEncoded, damage == "wrong list size" ? listSize + 1 : listSize, listCompressed, listEncoded, rows,
                     damage == "wrong table size" ? tableSize + 1 : tableSize,
                 }) {
            writer.Write(value);
        }
        writer.Write(list);
        writer.Write(encodedTable);

        void AddFile(int index, string fileDamage) {
            byte[] content = new byte[lengths[index - 1]];
            new Random(index).NextBytes(content);
            using var buffer = new MemoryStream();
            using (var zlib = new ZLibStream(buffer, CompressionLevel.Optimal, true)) {
                zlib.Write(content);
            }
            byte[] compressed = buffer.ToArray();
            if (fileDamage == "checksum cut off") {
                compressed = compressed[..^4];
            } else if (fileDamage == "wrong checksum") {
                compressed[^1] ^= 1;
            }

            byte[] encoded = CryptoManager.Encrypt(PackVersion.MS2F, compressed, Encryption.Aes, out _, out uint compressedSize, out _);
            row.Write(0);
            row.Write(index);
            row.Write((uint) flag);
            row.Write(0);
            row.Write(data.Length);
            row.Write((long) encoded.Length);
            row.Write((long) compressedSize);
            row.Write((long) content.Length + (fileDamage == "wrong size" ? 1 : 0));
            data.Write(encoded);
            rows++;
        }
    }

    [TestMethod]
    public async Task DirectoryScanFindsOnlyM2dArchivesRegardlessOfCase() {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try {
            DirectoryInfo nested = directory.CreateSubdirectory("nested");
            System.IO.File.WriteAllBytes(Path.Combine(directory.FullName, "Lower.m2d"), []);
            System.IO.File.WriteAllBytes(Path.Combine(nested.FullName, "Upper.M2D"), []);
            System.IO.File.WriteAllBytes(Path.Combine(nested.FullName, "Mixed.m2D"), []);
            System.IO.File.WriteAllBytes(Path.Combine(nested.FullName, "Backup.m2d.bak"), []);

            (string output, _) = await VerifyFailure(directory.FullName);
            StringAssert.Contains(output, "Verified 3 archive(s)");
            StringAssert.Contains(output, "Lower.m2d");
            StringAssert.Contains(output, Path.Combine("nested", "Upper.M2D"));
            StringAssert.Contains(output, Path.Combine("nested", "Mixed.m2D"));
        } finally {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task OverlappingInputsCountEachArchiveOnce(bool includeDirectory) {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try {
            string first = Path.Combine(directory.FullName, "A.m2d");
            string second = Path.Combine(directory.FullName, "B.m2d");
            System.IO.File.WriteAllBytes(first, []);
            System.IO.File.WriteAllBytes(second, []);

            (string output, _) = includeDirectory
                ? await VerifyFailure(directory.FullName, second)
                : await VerifyFailure(second, second, first);

            string[] attempts = output.Split('\n').Where(line => line.StartsWith('[')).ToArray();
            Assert.AreEqual(2, attempts.Length, output);
            StringAssert.StartsWith(attempts[0], $"[FAIL] {first} ");
            StringAssert.StartsWith(attempts[1], $"[FAIL] {second} ");
            StringAssert.Contains(output, "Verified 2 archive(s)");
        } finally {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task DirectoryScanStopsOnAccessDenied(bool includeArchive) {
        if (OperatingSystem.IsWindows()) {
            Assert.Inconclusive("This test uses Unix directory permissions.");
            return;
        }

        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        DirectoryInfo blocked = directory.CreateSubdirectory("private");
        UnixFileMode originalMode = blocked.UnixFileMode;
        try {
            blocked.UnixFileMode = UnixFileMode.None;
            string reason;
            try {
                blocked.GetFiles();
                Assert.Inconclusive("This process can still read the restricted directory.");
                return;
            } catch (UnauthorizedAccessException ex) {
                reason = ex.Message;
            }

            string[] paths = [directory.FullName];
            if (includeArchive) {
                string archive = Path.Combine(directory.FullName, "Known.m2d");
                System.IO.File.WriteAllBytes(archive, []);
                paths = [archive, directory.FullName];
            }

            (string output, string errors) = await VerifyFailure(paths);
            Assert.AreEqual(string.Empty, output);
            Assert.AreEqual($"Failed to scan '{directory.FullName}': {reason}", errors.TrimEnd());
        } finally {
            blocked.UnixFileMode = originalMode;
            directory.Delete(recursive: true);
        }
    }

    private static async Task<(string Output, string Errors)> VerifyFailure(params string[] paths) {
        (int exitCode, string output, string errors) = await Verify(paths);
        Assert.AreEqual(1, exitCode, errors);
        return (output, errors);
    }

    private static async Task<(int ExitCode, string Output, string Errors)> Verify(params string[] paths) {
        var startInfo = new ProcessStartInfo("dotnet") {
            ArgumentList = { Path.Combine(AppContext.BaseDirectory, "MS2Verify.dll") },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string path in paths) {
            startInfo.ArgumentList.Add(path);
        }

        using Process verifier = Process.Start(startInfo)!;
        Task<string> errors = verifier.StandardError.ReadToEndAsync();
        string output = await verifier.StandardOutput.ReadToEndAsync();
        await verifier.WaitForExitAsync();

        return (verifier.ExitCode, output, await errors);
    }
}
