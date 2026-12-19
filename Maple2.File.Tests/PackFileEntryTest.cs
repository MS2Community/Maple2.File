using Maple2.File.IO.Crypto.Common;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class PackFileEntryTest {
    [TestMethod]
    public void CreateFileListPreservesRowOrderAndEmptyFields() {
        List<PackFileEntry> files = PackFileEntry.CreateFileList(
            "\r\n3,first\r\n\r\n  +2 ,hash,second\r\n-1,,\r\n0,");

        Assert.AreEqual(4, files.Count);
        Assert.AreEqual(3, files[0].Index);
        Assert.IsNull(files[0].Hash);
        Assert.AreEqual("first", files[0].Name);
        Assert.AreEqual(2, files[1].Index);
        Assert.AreEqual("hash", files[1].Hash);
        Assert.AreEqual("second", files[1].Name);
        Assert.AreEqual(-1, files[2].Index);
        Assert.AreEqual("", files[2].Hash);
        Assert.AreEqual("", files[2].Name);
        Assert.AreEqual(0, files[3].Index);
        Assert.IsNull(files[3].Hash);
        Assert.AreEqual("", files[3].Name);
    }

    [TestMethod]
    public void CreateFileListSkipsUnsupportedRowsBeforeParsingIndices() {
        List<PackFileEntry> files = PackFileEntry.CreateFileList(
            "invalid\r\ninvalid,a,b,c\r\n4,kept\r\n5,a,b,c,d\r\n");

        Assert.AreEqual(1, files.Count);
        Assert.AreEqual("kept", files[0].Name);
    }

    [TestMethod]
    [DataRow(",name")]
    [DataRow("invalid,hash,name")]
    public void CreateFileListRejectsMalformedIndices(string row) {
        Assert.ThrowsException<FormatException>(() => PackFileEntry.CreateFileList(row));
    }

    [TestMethod]
    [DataRow("2147483648,name")]
    [DataRow("-2147483649,hash,name")]
    public void CreateFileListRejectsOverflowingIndices(string row) {
        Assert.ThrowsException<OverflowException>(() => PackFileEntry.CreateFileList(row));
    }
}
