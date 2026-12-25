using System.Xml.Serialization;

namespace Maple2.File.Parser.Xml.Table;

// ./data/xml/table/mapworkshop.xml
// Not a retail file: a server's own map builder. Each <map> is a map where housing items are placed
// for free, and each <key> an item its palette offers there. Unlike shop_ugcall.xml it carries no price.
// A <marker> is an item that stands for something else on the finished map, such as a spawn point, and a
// <music> a tune to pick for it. A <sound> is one a marker of type sound can play.
[XmlRoot("ms2")]
public class MapWorkshopRoot {
    [XmlElement] public List<MapWorkshopMap> map = [];
    [XmlElement] public List<MapWorkshopItem> key = [];
    [XmlElement] public List<MapWorkshopMarker> marker = [];
    [XmlElement] public List<MapWorkshopMusic> music = [];
    [XmlElement] public List<MapWorkshopSound> sound = [];
}

public class MapWorkshopMap {
    [XmlAttribute] public int id; // map id
}

public class MapWorkshopItem {
    [XmlAttribute] public int id; // item id
}

public class MapWorkshopMarker {
    [XmlAttribute] public int id; // item id
    [XmlAttribute] public string type = string.Empty;
    [XmlAttribute] public int hidden; // item id that takes its place once it is set, 0 for none
}

public class MapWorkshopMusic {
    [XmlAttribute] public int id; // as a map's bgm: id, param and value
    [XmlAttribute] public int param;
    [XmlAttribute] public float value;
    [XmlAttribute] public int map; // map id that plays it
}

public class MapWorkshopSound {
    [XmlAttribute] public string @event = string.Empty; // as an MS2Sound entity's soundEventID
    [XmlAttribute] public string name = string.Empty;
    [XmlAttribute] public int blocks; // how far it is heard, 0 for the whole map
    [XmlAttribute] public string words = string.Empty; // more a search finds it by
}
