using System.Xml.Serialization;

namespace Maple2.File.Parser.Xml.Table.Server;

// ./data/server/table/Server/monsterExpTable.xml
[XmlRoot("ms2")]
public class MonsterExpTableRoot {
    [XmlElement] public List<MonsterExpTable> exp;
}

public class MonsterExpTable {
    [XmlAttribute] public int level;
    [XmlAttribute] public long common;
    [XmlAttribute] public long dungeonElite;
    [XmlAttribute] public long elite;
    [XmlAttribute] public long boss;
    [XmlAttribute] public long dungeonBoss;
}
