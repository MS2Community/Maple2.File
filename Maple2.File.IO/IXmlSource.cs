using System.Xml;

namespace Maple2.File.IO {
    // Where a parser reads its XML files from. Paths are archive-relative, such as
    // "table/Server/constants.xml". M2dReader serves them from a packed archive and
    // XmlDirectorySource from an unpacked folder. Other implementations, such as one backed by a
    // database, only have to return the same text for the same path.
    public interface IXmlSource {
        // The file's text with any UTF-8 byte order mark removed.
        string GetString(string path);

        XmlReader GetXmlReader(string path);
    }
}
