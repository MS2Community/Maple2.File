using System.Xml.Serialization;

namespace Maple2.File.Parser.Xml.Table.Server;

// ./data/server/table/Server/NA/expcontrol.xml
[XmlRoot("ms2")]
public class ExpControlRoot {
    [XmlElement] public List<ExpControl> exp;
}

public class ExpControl {
    [XmlAttribute] public int lv;
    [XmlAttribute] public float npcReward_common;
    [XmlAttribute] public float npcReward_dungeonElite;
    [XmlAttribute] public float npcReward_elite;
    [XmlAttribute] public float npcReward_boss;
    [XmlAttribute] public float npcReward_dungeonBoss;
    [XmlAttribute] public float questReward_epic;
    [XmlAttribute] public float questReward_world;
    [XmlAttribute] public float questReward_guide;
    [XmlAttribute] public float miniGame;
    [XmlAttribute] public float fishing;
    [XmlAttribute] public float instrument;
}
