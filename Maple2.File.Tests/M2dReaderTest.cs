using Maple2.File.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class M2dReaderTest {
    [TestMethod]
    [DataRow("test.m2d", null)]
    [DataRow("test.m2d", ".m2h")]
    [DataRow("Pack.M2D", null)]
    [DataRow("Pack.M2D", ".m2h")]
    [DataRow("Pack.M2D", ".M2H")]
    [DataRow("Pack.m2D", ".m2h")]
    [DataRow("Pack.m2d.v1.m2d", ".m2h")]
    [DataRow("Pack.m2d", ".m2h", "Parent.m2d")]
    public void FailedHeaderLoadReleasesDataFile(string fileName, string? headerExtension, string? prefix = null) {
        DirectoryInfo directory = Directory.CreateTempSubdirectory(prefix);
        try {
            string path = Path.Combine(directory.FullName, fileName);
            // Four zero bytes trigger an invalid pack version if the reader opens the data as the header.
            System.IO.File.WriteAllBytes(path, [0, 0, 0, 0]);
            if (headerExtension != null) {
                System.IO.File.WriteAllBytes(Path.ChangeExtension(path, headerExtension), [1]);
                Assert.ThrowsException<EndOfStreamException>(() => new M2dReader(path));
            } else {
                var error = Assert.ThrowsException<FileNotFoundException>(() => new M2dReader(path));
                Assert.AreEqual(Path.ChangeExtension(path, ".m2h"), error.FileName);
            }

            using FileStream reopened = System.IO.File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
        } finally {
            directory.Delete(recursive: true);
        }
    }
}
