using System.Xml.Serialization;
using M2dXmlGenerator;

namespace Maple2.File.Parser.Xml.Table;

// ./data/xml/table/questmaskportal.xml
[XmlRoot("ms2")]
public partial class QuestMaskPortalRoot {
    [XmlElement] public List<QuestMaskPortal> field = new();
}

// The portals of one field that the client shows or hides by quest state.
public partial class QuestMaskPortal {
    [XmlAttribute] public int fieldID;

    [XmlElement] public List<Key> key = new();

    public partial class Key {
        [XmlAttribute] public int id; // Portal id
        // True shows the portal while a mask holds, false hides it then. A key left with no mask, because
        // its feature is off, does neither.
        [XmlAttribute] public bool enableInMask = true;

        [M2dFeatureLocale] private IList<Mask> _mask;
    }

    // Holds from startQuestID reaching startQuestState until endQuestID passes endQuestState. States are
    // 1 accepted, 2 completable and 3 completed. An end quest of 0 never passes.
    public partial class Mask : IFeatureLocale {
        [XmlAttribute] public int startQuestID;
        [XmlAttribute] public int startQuestState;
        [XmlAttribute] public int endQuestID;
        [XmlAttribute] public int endQuestState;
    }
}
