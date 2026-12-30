using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using Maple2.File.Parser.Flat;
using Maple2.File.Parser.MapXBlock;
using Maple2.File.Parser.Tools;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Maple2.File.Tests;

// The fast readers have to agree with XmlSerializer, XmlDocument and FlatProperty.ParseType, or leave the file to
// them. These tests need no game data, so they run without MS2_DATA_FOLDER.
[TestClass]
public class XBlockReadingTest {
    private const string Declaration = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n";

    private const string XBlock = Declaration + """
        <game>
          <entitySet>
            <entity
              id="024b84d986574b1d8ff467b224605078"
              modelName="MS2Bounding"
              name="MS2Bounding0"
              iterations="74">
              <property
                name="Position">
                <set
                  value="-6273.914, 2923.77783, -608.1801" />
              </property>
              <property
                name="NpcList">
                <set
                  index="11000119"
                  value="1" />
                <set index="11000120" value="2"></set>
              </property>
              <property
                name="IsVisible" />
            </entity>
            <entity id="b" modelName="Portal" name="b [-5, 4, 1]" iterations="1" />
            <entity>
            </entity>
          </entitySet>
        </game>
        """;

    private const string Flat = Declaration + """
        <model name="Test" id="214493526">
        	<trait value="Active" />
        	<mixin name="Proxy" id="1" type="Active" />
        	<property type="Point3" name="Dimension" id="2">
        		<trait value="ReadOnly" />
        		<set value="450, 450.5, -1" />
        	</property>
        	<property type="AssocString" name="Assets" id="3" source="Proxy">
        		<set index="a" value="x" />
        	</property>
        	<property type="AssocString" name="None" id="4" />
        	<behavior name="Act" id="5" type="Script" source="Proxy" />
        </model>
        """;

    private static string Dump(XBlockDocument document) {
        var text = new StringBuilder();
        string Read(Utf8Range range) => FlatValue.ToText(range.Of(document.Data));
        for (int i = 0; i < document.EntityCount; i++) {
            XBlockDocument.Entity entity = document.GetEntity(i);
            text.Append($"entity {Read(entity.Id)}|{document.Models[entity.Model]}|{Read(entity.Name)}\n");
            (int start, int end) = document.GetProperties(i);
            for (int property = start; property < end; property++) {
                text.Append($" property {document.PropertyNames[document.GetPropertyName(property)]}\n");
                foreach (XBlockDocument.Set set in document.GetSets(property)) {
                    text.Append($"  set {Read(set.Index)}|{Read(set.Value)}\n");
                }
            }
        }
        return text.ToString();
    }

    private static string Dump(GameXBlock block) {
        var text = new StringBuilder();
        foreach (Entity entity in block.entitySet.entity) {
            text.Append($"entity {entity.id}|{entity.modelName}|{entity.name}\n");
            foreach (Entity.Property property in entity.property) {
                text.Append($" property {property.name}\n");
                foreach (Entity.Set set in property.set) {
                    text.Append($"  set {set.index}|{set.value}\n");
                }
            }
        }
        return text.ToString();
    }

    private static GameXBlock Deserialize(byte[] data) {
        return (GameXBlock) new XmlSerializer(typeof(GameXBlock)).Deserialize(XmlReader.Create(new MemoryStream(data)))!;
    }

    [TestMethod]
    public void TestXBlockMatchesSerializer() {
        byte[] data = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(XBlock)).ToArray();
        XBlockDocument? document = XBlockDocument.TryRead(data);
        Assert.IsNotNull(document);
        Assert.AreEqual(3, document.EntityCount);
        GameXBlock block = Deserialize(data);
        Assert.AreEqual(Dump(block), Dump(document));
        Assert.AreEqual(Dump(block), Dump(XBlockDocument.From(block)));
    }

    // Each of these is an error, or reads as something other than the bytes that are there.
    [TestMethod]
    [DataRow("id=\"b\"", "id=\"b\" id=\"c\"")]
    [DataRow("id=\"b\"", "id=\"&amp;\"")]
    [DataRow("id=\"b\"", "id=\"a<b\"")]
    [DataRow("id=\"b\"", "id=\"a\nb\"")]
    [DataRow("id=\"b\"", "id=\"\u0001\"")]
    [DataRow("id=\"b\"", "id=\"\uFFFF\"")]
    [DataRow("id=\"b\"", "id=\"b\"other=\"c\"")]
    [DataRow("id=\"b\" ", "id=\"b\"")]
    [DataRow("id=\"b\"", "other=\"b\"")]
    [DataRow("id=\"b\"", "xmlns=\"b\"")]
    [DataRow("iterations=\"1\"", "iterations=\"\"")]
    [DataRow("iterations=\"1\"", "iterations=\"x\"")]
    [DataRow("iterations=\"1\"", "iterations=\"99999999999\"")]
    [DataRow("</entitySet>", "text</entitySet>")]
    [DataRow("</entitySet>", "<!-- note --></entitySet>")]
    [DataRow("</entitySet>", "</entitySet><entitySet />")]
    [DataRow("</entitySet>", "</entityset>")]
    [DataRow("</entitySet>", "")]
    [DataRow("</game>", "")]
    [DataRow("</game>", "</game><game />")]
    [DataRow("</game>", "</game")]
    [DataRow("<game>", "<Game>")]
    [DataRow("utf-8", "utf-16")]
    public void TestUnusualXBlockIsLeftToSerializer(string from, string to) {
        string xml = XBlock.Replace(from, to);
        Assert.AreNotEqual(XBlock, xml);
        Assert.IsNull(XBlockDocument.TryRead(Encoding.UTF8.GetBytes(xml)));
    }

    // Damages a file in up to three places, some of which leave it valid.
    private static string Change(string file, Random random) {
        const string characters = "<>/=\"'& \n\t\0ab01,.-\u00E9";
        var xml = new StringBuilder(file);
        for (int change = random.Next(1, 4); change > 0; change--) {
            int at = random.Next(xml.Length - 12);
            switch (random.Next(4)) {
                case 0: xml[at] = characters[random.Next(characters.Length)]; break;
                case 1: xml.Insert(at, characters[random.Next(characters.Length)]); break;
                case 2: xml.Remove(at, random.Next(1, 12)); break;
                default: xml.Insert(at, xml.ToString(random.Next(xml.Length - 40), 40)); break;
            }
        }
        return xml.ToString();
    }

    [TestMethod]
    public void TestChangedXBlockNeverDisagrees() {
        var random = new Random(1);
        int accepted = 0;
        for (int i = 0; i < 20_000; i++) {
            string xml = Change(XBlock, random);
            byte[] data = Encoding.UTF8.GetBytes(xml);
            XBlockDocument? document = XBlockDocument.TryRead(data);
            if (document != null) {
                accepted++;
                Assert.AreEqual(Dump(Deserialize(data)), Dump(document), xml);
            }
        }
        Assert.IsTrue(accepted > 100, $"{accepted}");
    }

    [TestMethod]
    public void TestFlatFile() {
        FlatFile? file = FlatFile.TryRead(Encoding.UTF8.GetBytes(Flat), "flat/test.flat", new Utf8NameTable());
        Assert.IsNotNull(file);
        Assert.AreEqual("Test", file.Type.Name);
        Assert.AreEqual(214493526u, file.Type.Id);
        Assert.AreEqual("flat/test.flat", file.Type.Path);
        CollectionAssert.AreEqual(new[] { "Active" }, file.Type.Trait);
        CollectionAssert.AreEqual(new[] { "Proxy" }, file.Mixins);
        CollectionAssert.AreEqual(new[] { "Dimension", "Assets", "None" }, file.Type.Properties.Keys);
        Assert.AreEqual(new Vector3(450, 450.5f, -1), file.Type.Properties["Dimension"].Value);
        Assert.IsNull(file.Type.Properties["Dimension"].Source);
        CollectionAssert.AreEqual(new[] { "ReadOnly" }, file.Type.Properties["Dimension"].Trait);
        Assert.AreEqual("x", ((Dictionary<string, string>) file.Type.Properties["Assets"].Value)["a"]);
        Assert.AreEqual("Proxy", file.Type.Properties["Assets"].Source);
        Assert.AreEqual("Script", file.Type.Behaviors["Act"].Type);
    }

    [TestMethod]
    [DataRow("<trait value=\"Active\" />", "<extradata name=\"a\" type=\"b\" />")]
    [DataRow("<trait value=\"Active\" />", "<trait />")]
    [DataRow("id=\"214493526\"", "id=\"x\"")]
    [DataRow("<set value=\"450, 450.5, -1\" />", "")]
    [DataRow("index=\"a\"", "")]
    [DataRow("name=\"None\"", "name=\"Assets\"")]
    [DataRow("</model>", "")]
    public void TestUnusualFlatFileIsLeftToXmlDocument(string from, string to) {
        string xml = Flat.Replace(from, to);
        Assert.AreNotEqual(Flat, xml);
        Assert.IsNull(FlatFile.TryRead(Encoding.UTF8.GetBytes(xml), "flat/test.flat", new Utf8NameTable()));
    }

    private static string Dump(FlatFile file) {
        var text = new StringBuilder($"{file.Type.Name}|{file.Type.Id}|{file.Type.Path}|{string.Join(',', file.Type.Trait)}|{string.Join(',', file.Mixins)}\n");
        foreach ((string name, FlatProperty property) in file.Type.Properties) {
            string value = property.Value is Dictionary<string, string> entries ? string.Join(',', entries) : $"{property.Value}";
            text.Append($"{name}|{property.Name}|{property.Id}|{property.Type}|{property.Source ?? "none"}|{string.Join(',', property.Trait)}|{value}\n");
        }
        foreach ((string name, FlatBehavior behavior) in file.Type.Behaviors) {
            text.Append($"{name}|{behavior.Name}|{behavior.Id}|{behavior.Type}|{behavior.Source ?? "none"}|{string.Join(',', behavior.Trait)}\n");
        }
        return text.ToString();
    }

    [TestMethod]
    public void TestChangedFlatFileNeverDisagrees() {
        using var empty = new MemoryStream();
        using (var writer = new BinaryWriter(empty, Encoding.UTF8, true)) {
            writer.Write(0x00495446u);
            writer.Write(1);
            writer.Write("flat");
            writer.Write(0);
        }
        empty.Position = 0;
        FlatTypeIndex index = FlatTypeIndex.Deserialize(new BinaryReader(empty));

        var names = new Utf8NameTable();
        var random = new Random(1);
        int accepted = 0;
        for (int i = 0; i < 20_000; i++) {
            byte[] data = Encoding.UTF8.GetBytes(i == 0 ? Flat : Change(Flat, random));
            object? actual = Try(() => FlatFile.TryRead(data, "flat/test.flat", names) is { } file ? Dump(file) : null);
            if (actual == null) {
                Assert.AreNotEqual(0, i);
                continue;
            }
            accepted++;
            object? expected = Try(() => {
                var document = new XmlDocument();
                document.Load(new MemoryStream(data));
                return Dump(index.ReadFile(document, "flat/test.flat")!);
            });
            // After any exception the index is read again with XmlDocument, so only that one's exception matters.
            bool isError = actual is string error && error.Contains("Exception: ");
            if (isError) {
                StringAssert.Contains((string) expected!, "Exception: ");
            } else {
                Assert.AreEqual(expected, actual, Encoding.UTF8.GetString(data));
            }
        }
        Assert.IsTrue(accepted > 100, $"{accepted}");
    }

    private static object? Try(Func<object?> parse) {
        try {
            return parse();
        } catch (Exception ex) {
            return $"{ex.GetType().Name}: {ex.Message}";
        }
    }

    [TestMethod]
    [DataRow("Boolean", "True", "true", "False", " True", "1", "")]
    [DataRow("UInt16", "0", "65535", "65536", "-1", "+1", "007", " 7", "")]
    [DataRow("UInt32", "0", "999999999", "4294967295", "4294967296", "-0", "1.0")]
    [DataRow("SInt32", "0", "-1", "2147483647", "2147483648", "1,000", "")]
    [DataRow("Float32", "0", "-0", "1.5", ".5", "5.", ".", "-", "", "1e5", "1,000", "NaN", "16777217", "0.000000000000001", "3.4028236E+38", " 1", "--1", "1.2.3")]
    [DataRow("Float64", "0.1", "1e400")]
    [DataRow("Point3", "1, 2, 3", "1, 2", "1, 2, 3, 4", "1, 2, 3, x", "1,2,3", "1,  2, 3", "0, 0, 0", ", , ")]
    [DataRow("Point2", "1, 2", "1", "1, 2, 3")]
    [DataRow("Color", "0.7843137, 0.07843138, 1", "2, 0, 0", "-1, 0, 0", "1, 1", "9999999999, 0, 0", "61264664")]
    [DataRow("ColorA", "0.1, 0.2, 0.3, 0.4", "0.1, 0.2, 0.3", "0, 0, 0, 2")]
    [DataRow("String", "", "x", " \u00E9\uD55C ")]
    [DataRow("Unknown", "1")]
    public void TestValueMatchesParseType(string type, params string[] values) {
        foreach (string culture in new[] { "en-US", "pt-BR", "fa-IR", "sv-SE" }) {
            CultureInfo previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try {
                foreach (string value in values) {
                    object? expected = Try(() => FlatProperty.ParseType(type, value));
                    object? actual = Try(() => FlatValue.Parse(type, Encoding.UTF8.GetBytes(value)));
                    Assert.AreEqual(expected, actual, $"{type} '{value}' {culture}");
                    Assert.AreEqual(expected!.GetType(), actual!.GetType());
                }
            } finally {
                CultureInfo.CurrentCulture = previous;
            }
        }
    }

    [TestMethod]
    public void TestFloatMatchesParse() {
        var random = new Random(1);
        var accepted = new int[4];
        for (int i = 0; i < 400_000; i++) {
            float value = BitConverter.Int32BitsToSingle(random.Next());
            string text = (i % 4) switch {
                0 => ((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(8))).ToString("F" + random.Next(9), CultureInfo.InvariantCulture),
                1 => random.NextInt64(1_000_000_000_000_000).ToString("D15", CultureInfo.InvariantCulture).Insert(random.Next(16), "."),
                // As close as 15 decimals get to the middle between two floats, where rounding twice goes wrong.
                2 => Middle(0.125f + random.NextSingle() * 0.8f).ToString("F15", CultureInfo.InvariantCulture)[1..],
                _ => value.ToString(CultureInfo.InvariantCulture),
            };
            if (FlatValue.TryParseFloat(Encoding.UTF8.GetBytes(text), out float actual)) {
                accepted[i % 4]++;
                float expected = float.Parse(text, CultureInfo.InvariantCulture);
                Assert.AreEqual(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(actual), text);
            }
        }
        Assert.IsTrue(accepted[0] > 90_000 && accepted[1] > 90_000, string.Join(' ', accepted));
        // These round to the middle first, so only the exact text can tell which float is nearer.
        Assert.IsFalse(FlatValue.TryParseFloat(".847466379404068"u8, out _));
        Assert.IsTrue(accepted[2] is > 0 and < 100_000, string.Join(' ', accepted));

        static double Middle(float value) => ((double) value + MathF.BitIncrement(value)) / 2;
    }
}
