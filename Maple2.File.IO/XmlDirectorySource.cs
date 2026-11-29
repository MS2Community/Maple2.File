using System.Text;
using System.Xml;

namespace Maple2.File.IO {
    // Reads XML from an unpacked folder laid out like the archive, so a change to the source XML can
    // be parsed without repacking. For Server.m2d the root is the folder that holds "table/Server/".
    public class XmlDirectorySource : IXmlSource {
        private readonly string root;

        public XmlDirectorySource(string root) {
            this.root = Path.GetFullPath(root);
            if (!Directory.Exists(this.root)) {
                throw new DirectoryNotFoundException($"XML source folder does not exist: {this.root}");
            }
        }

        public string GetString(string path) {
            string result = Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(Resolve(path)));
            if (result.Length > 0 && result[0] == '﻿') {
                return result.Substring(1);
            }
            return result;
        }

        // Read into memory first, as M2dReader does, because parsers do not dispose the reader and
        // an open file handle would otherwise outlive the parse.
        public XmlReader GetXmlReader(string path) {
            return XmlReader.Create(new MemoryStream(System.IO.File.ReadAllBytes(Resolve(path))));
        }

        private string Resolve(string path) {
            string full = Path.GetFullPath(Path.Combine(root, path));
            string prefix = root.EndsWith(Path.DirectorySeparatorChar.ToString()) ? root : root + Path.DirectorySeparatorChar;
            if (!full.StartsWith(prefix, StringComparison.Ordinal)) {
                throw new ArgumentException($"Path resolves outside the source folder: {path}", nameof(path));
            }
            if (!System.IO.File.Exists(full)) {
                throw new FileNotFoundException($"XML source has no file {path}", full);
            }
            return full;
        }
    }
}
