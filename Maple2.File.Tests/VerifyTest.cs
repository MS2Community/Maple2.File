using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class VerifyTest {
    [TestMethod]
    public async Task DirectoryScanFindsOnlyM2dArchivesRegardlessOfCase() {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try {
            DirectoryInfo nested = directory.CreateSubdirectory("nested");
            System.IO.File.WriteAllBytes(Path.Combine(directory.FullName, "Lower.m2d"), []);
            System.IO.File.WriteAllBytes(Path.Combine(nested.FullName, "Upper.M2D"), []);
            System.IO.File.WriteAllBytes(Path.Combine(nested.FullName, "Mixed.m2D"), []);
            System.IO.File.WriteAllBytes(Path.Combine(nested.FullName, "Backup.m2d.bak"), []);

            string output = await VerifyWithoutHeaders(directory.FullName);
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

            string output = includeDirectory
                ? await VerifyWithoutHeaders(directory.FullName, second)
                : await VerifyWithoutHeaders(second, second, first);

            string[] attempts = output.Split('\n').Where(line => line.StartsWith('[')).ToArray();
            Assert.AreEqual(2, attempts.Length, output);
            StringAssert.StartsWith(attempts[0], $"[FAIL] {first} ");
            StringAssert.StartsWith(attempts[1], $"[FAIL] {second} ");
            StringAssert.Contains(output, "Verified 2 archive(s)");
        } finally {
            directory.Delete(recursive: true);
        }
    }

    private static async Task<string> VerifyWithoutHeaders(params string[] paths) {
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

        // Missing headers make each discovered archive fail to open.
        Assert.AreEqual(1, verifier.ExitCode, await errors);
        return output;
    }
}
