using System.Diagnostics;
using Maple2.File.IO;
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

        string errorOutput = await errors;
        Assert.AreEqual(1, verifier.ExitCode, errorOutput);
        return (output, errorOutput);
    }
}
