using System.Text;
using Maple2.File.IO;
using Maple2.File.Parser;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

// Needs no game data: every expected value comes from the fixture files written below.
[TestClass]
public class XmlDirectorySourceTest {
    private const string ConstantsXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <ms2>
        	<v key="NPCColorScale" value="2.0" />
        	<v key="MaxChatLength" value="1000" />
        </ms2>
        """;

    private string root = string.Empty;

    [TestInitialize]
    public void Setup() {
        root = Path.Combine(Path.GetTempPath(), "XmlDirectorySourceTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "table", "Server"));
        // Written with a byte order mark, as the game's XML often is.
        System.IO.File.WriteAllText(Path.Combine(root, "table", "Server", "constants.xml"), ConstantsXml,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    [TestCleanup]
    public void Cleanup() {
        Directory.Delete(root, recursive: true);
    }

    [TestMethod]
    public void TestServerTableParserReadsFromDirectory() {
        var parser = new ServerTableParser(new XmlDirectorySource(root));

        Dictionary<string, string> constants = parser.ParseConstants()
            .ToDictionary(entry => entry.Key, entry => entry.key.value);

        CollectionAssert.AreEquivalent(new[] { "NPCColorScale", "MaxChatLength" }, constants.Keys);
        Assert.AreEqual("2.0", constants["NPCColorScale"]);
        Assert.AreEqual("1000", constants["MaxChatLength"]);
    }

    [TestMethod]
    public void TestGetStringStripsByteOrderMark() {
        string text = new XmlDirectorySource(root).GetString("table/Server/constants.xml");

        Assert.IsTrue(text.StartsWith("<?xml", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TestMissingFileThrows() {
        var source = new XmlDirectorySource(root);

        Assert.ThrowsException<FileNotFoundException>(() => source.GetString("table/Server/missing.xml"));
        Assert.ThrowsException<FileNotFoundException>(() => source.GetXmlReader("table/Server/missing.xml"));
    }

    [TestMethod]
    public void TestPathOutsideRootThrows() {
        System.IO.File.WriteAllText(Path.Combine(Path.GetDirectoryName(root)!, Path.GetFileName(root) + "-outside.xml"), "<ms2 />");
        var source = new XmlDirectorySource(Path.Combine(root, "table"));

        try {
            Assert.ThrowsException<ArgumentException>(() => source.GetString("../../" + Path.GetFileName(root) + "-outside.xml"));
            // A sibling folder whose name starts with the root's must not count as inside it.
            Assert.ThrowsException<ArgumentException>(() => source.GetString("../table-other/constants.xml"));
        } finally {
            System.IO.File.Delete(Path.Combine(Path.GetDirectoryName(root)!, Path.GetFileName(root) + "-outside.xml"));
        }
    }

    [TestMethod]
    public void TestMissingRootThrows() {
        Assert.ThrowsException<DirectoryNotFoundException>(() => new XmlDirectorySource(Path.Combine(root, "nope")));
    }
}
