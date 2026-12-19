using Maple2.File.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class M2dReaderTest {
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FailedHeaderLoadReleasesDataFile(bool truncatedHeader) {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try {
            string path = Path.Combine(directory.FullName, "test.m2d");
            string header = Path.ChangeExtension(path, ".m2h");
            System.IO.File.WriteAllBytes(path, []);
            if (truncatedHeader) {
                System.IO.File.WriteAllBytes(header, [1]);
                Assert.ThrowsException<EndOfStreamException>(() => new M2dReader(path));
            } else {
                var error = Assert.ThrowsException<FileNotFoundException>(() => new M2dReader(path));
                Assert.AreEqual(header, error.FileName);
            }

            using FileStream reopened = System.IO.File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
        } finally {
            directory.Delete(recursive: true);
        }
    }
}
