using System.Xml.Serialization;

namespace Maple2.File.Parser.Xml.Table;

// ./data/xml/table/ugcbackground.xml
// The backgrounds a home can pick from.
[XmlRoot("ms2")]
public class UgcBackgroundRoot {
    [XmlElement] public List<UgcBackground> list = [];
}

public class UgcBackground {
    [XmlAttribute] public int id; // one above the number the client and server know it by
    [XmlAttribute] public string path = string.Empty; // as a map's bgDay
    [XmlAttribute] public string feature = string.Empty;
}
