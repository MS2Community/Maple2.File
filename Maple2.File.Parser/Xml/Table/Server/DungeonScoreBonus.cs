using System.Xml.Serialization;

namespace Maple2.File.Parser.Xml.Table.Server;

// ./data/server/table/Server/DungeonScoreBonus.xml
// dungeonroom.xml's scoreBonusId names a bonusId here. A bonusId has one row per item, so a
// requireScore can repeat within it.
[XmlRoot("ms2")]
public class DungeonScoreBonusRoot {
    [XmlElement] public List<DungeonScoreBonus> scoreBonus;
}

public partial class DungeonScoreBonus {
    [XmlAttribute] public int bonusId;
    [XmlAttribute] public int requireScore;
    [XmlAttribute] public int itemId;
    [XmlAttribute] public int count;
}
