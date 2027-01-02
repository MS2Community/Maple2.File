using System.Xml.Serialization;
using M2dXmlGenerator;

namespace Maple2.File.Parser.Xml.Table;

// ./data/xml/table/workshopmusic.xml
// Not a retail file: the music a server's own map builder offers. The names are in string/<locale>/stringworkshopmusic.xml.
[XmlRoot("ms2")]
public class WorkshopMusicRoot {
    [XmlElement] public List<WorkshopMusic> music = [];
}

public partial class WorkshopMusic {
    [XmlAttribute] public int id; // as a map's bgm: id, param and value
    [XmlAttribute] public int param;
    [XmlAttribute] public float value;
    [M2dArray] public int[] same = Array.Empty<int>(); // other bgm ids of the same song
}
