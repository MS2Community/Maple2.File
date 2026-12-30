using Maple2.File.Parser.Tools;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

[TestClass]
public class HierarchyMapTest {
    [TestMethod]
    public void TestListRecursive() {
        var map = new HierarchyMap<int>();
        map.Add("root", 1);
        map.Add("a/one", 2);
        map.Add("a/b/two", 3);
        map.Add("a/b/c/three", 4);
        map.Add("a/d/four", 5);
        map.Add("other/five", 6);

        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, map.List("", true).ToArray());
        CollectionAssert.AreEqual(new[] { 2, 3, 4, 5 }, map.List("a/", true).ToArray());
        CollectionAssert.AreEqual(new[] { 3, 4 }, map.List("a/b", true).ToArray());
        CollectionAssert.AreEqual(new[] { 4 }, map.List("a/b/c", true).ToArray());
        CollectionAssert.AreEqual(new[] { 3 }, map.List("a/b").ToArray());
        Assert.ThrowsException<DirectoryNotFoundException>(() => map.List("a/x", true));
    }
}
