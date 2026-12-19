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

            using Process verifier = Process.Start(new ProcessStartInfo("dotnet") {
                ArgumentList = { Path.Combine(AppContext.BaseDirectory, "MS2Verify.dll"), directory.FullName },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            Task<string> errors = verifier.StandardError.ReadToEndAsync();
            string output = await verifier.StandardOutput.ReadToEndAsync();
            await verifier.WaitForExitAsync();

            // Missing headers make each discovered archive fail to open.
            Assert.AreEqual(1, verifier.ExitCode, await errors);
            StringAssert.Contains(output, "Verified 3 archive(s)");
            StringAssert.Contains(output, "Lower.m2d");
            StringAssert.Contains(output, Path.Combine("nested", "Upper.M2D"));
            StringAssert.Contains(output, Path.Combine("nested", "Mixed.m2D"));
        } finally {
            directory.Delete(recursive: true);
        }
    }
}
