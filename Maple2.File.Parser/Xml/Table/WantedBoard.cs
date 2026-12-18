using System.Xml.Serialization;

namespace Maple2.File.Parser.Xml.Table;

// ./data/xml/table/wantedboard.xml
// Not a retail file: a server's own quest board. One <board> line, then one <notice> per quest.
[XmlRoot("ms2")]
public class WantedBoardRoot {
    [XmlElement] public WantedBoardSetting? board;
    [XmlElement] public List<WantedBoardNotice> notice = [];
}

public class WantedBoardSetting {
    [XmlAttribute] public int npc;
    [XmlAttribute] public int postedCount;
    [XmlAttribute] public int maxInProgress;
    [XmlAttribute] public int maxErrands;
    [XmlAttribute] public int maxFieldBosses;
    [XmlAttribute] public string period = string.Empty; // daily, weekly
}

public class WantedBoardNotice {
    [XmlAttribute] public int id; // quest id
    [XmlAttribute] public string kind = string.Empty; // hunt, elite, fieldBoss, errand
    [XmlAttribute] public int danger;
    [XmlAttribute] public int group;
    [XmlAttribute] public int worldBoss;
}
