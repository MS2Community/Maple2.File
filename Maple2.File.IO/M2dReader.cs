using System.Text;
using System.Xml;
using Maple2.File.IO.Crypto;
using Maple2.File.IO.Crypto.Common;
using Maple2.File.IO.Crypto.Stream;

namespace Maple2.File.IO {
    public class M2dReader : IDisposable {
        private readonly FileStream m2dFile;
        private readonly EntrySource source;
        public readonly IReadOnlyList<PackFileEntry> Files;

        public M2dReader(string path) {
            m2dFile = System.IO.File.OpenRead(path);
            try {
                source = new EntrySource(m2dFile);
                Files = ReadHeader(path);
            } catch {
                m2dFile.Dispose();
                throw;
            }
        }

        private static IReadOnlyList<PackFileEntry> ReadHeader(string path) {
            FileStream header;
            try {
                header = System.IO.File.OpenRead(Path.ChangeExtension(path, ".m2h"));
            } catch (FileNotFoundException) when (path.EndsWith(".M2D", StringComparison.Ordinal)) {
                string uppercaseHeader = Path.ChangeExtension(path, ".M2H");
                if (!System.IO.File.Exists(uppercaseHeader)) {
                    throw;
                }
                header = System.IO.File.OpenRead(uppercaseHeader);
            }

            using var headerReader = new BinaryReader(header);
            var stream = IPackStream.CreateStream(headerReader);

            string fileString =
                Encoding.UTF8.GetString(CryptoManager.DecryptFileString(stream, headerReader.BaseStream));
            stream.FileList.AddRange(PackFileEntry.CreateFileList(fileString));
            if (!IsStrictlyIncreasing(stream.FileList)) {
                stream.FileList.Sort();
            }

            // Load the file allocation table and assign each file header to the entry within the list
            byte[] fileTable = CryptoManager.DecryptFileTable(stream, headerReader.BaseStream);

            using var tableStream = new MemoryStream(fileTable);
            using var reader = new BinaryReader(tableStream);
            stream.InitFileList(reader);

            return stream.FileList;
        }

        // Archives are normally written in order. Duplicates still go through Sort, which may reorder them.
        private static bool IsStrictlyIncreasing(List<PackFileEntry> files) {
            for (int i = 1; i < files.Count; i++) {
                if (files[i].Index <= files[i - 1].Index) {
                    return false;
                }
            }
            return true;
        }

        public PackFileEntry GetEntry(string filename) {
            return Files.First(entry => entry.Name.EndsWith(filename));
        }

        public XmlReader GetXmlReader(PackFileEntry entry) {
            return XmlReader.Create(new MemoryStream(DecryptEntry(entry)));
        }

        public XmlDocument GetXmlDocument(PackFileEntry entry) {
            var document = new XmlDocument();
            byte[] data = DecryptEntry(entry);
            try {
                document.Load(new MemoryStream(data));
            } catch {
                string xmlText = Encoding.Default.GetString(data);
                document.LoadXml(xmlText);
            }

            return document;
        }

        public byte[] GetBytes(PackFileEntry entry) {
            return DecryptEntry(entry);
        }

        public string GetString(PackFileEntry entry) {
            byte[] data = DecryptEntry(entry);
            string result = Encoding.Default.GetString(data);
            // Remove UTF-8 BOM if present
            if (result.Length > 0 && result[0] == '\uFEFF') {
                return result[1..];
            }
            return result;
        }

        /// <summary>
        /// Throws in exactly the cases <see cref="GetBytes"/> does, without building the contents.
        /// </summary>
        internal void CheckEntry(PackFileEntry entry) {
            DecryptEntry(entry, true);
        }

        private byte[] DecryptEntry(PackFileEntry entry, bool checkOnly = false) {
            try {
                return CryptoManager.DecryptData(entry.FileHeader, source, checkOnly);
            } catch (Exception ex) {
                throw new InvalidDataException(
                    $"Failed to decrypt entry '{entry.Name}' from '{m2dFile.Name}' " +
                    $"(offset={entry.FileHeader.Offset}, encoded={entry.FileHeader.EncodedFileSize}, " +
                    $"compressed={entry.FileHeader.CompressedFileSize}, size={entry.FileHeader.FileSize}, " +
                    $"flag={entry.FileHeader.BufferFlag}): {ex.Message}", ex);
            }
        }

        public void Dispose() {
            m2dFile?.Dispose();
        }
    }
}
