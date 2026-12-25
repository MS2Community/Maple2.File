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

        public M2dReader(string path) : this(path, false) { }

        /// <summary>With strict it also fails if the file list and the file table do not match each other, their sizes or checksums.</summary>
        internal M2dReader(string path, bool strict) {
            m2dFile = System.IO.File.OpenRead(path);
            try {
                source = new EntrySource(m2dFile);
                Files = ReadHeader(path, strict);
            } catch {
                m2dFile.Dispose();
                throw;
            }
        }

        private static IReadOnlyList<PackFileEntry> ReadHeader(string path, bool strict) {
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
                Encoding.UTF8.GetString(CryptoManager.DecryptFileString(stream, headerReader.BaseStream, strict));
            stream.FileList.AddRange(PackFileEntry.CreateFileList(fileString));
            if (!IsStrictlyIncreasing(stream.FileList)) {
                stream.FileList.Sort();
            }

            // Load the file allocation table and assign each file header to the entry within the list
            byte[] fileTable = CryptoManager.DecryptFileTable(stream, headerReader.BaseStream, strict);

            if (strict) {
                CheckFileList(stream);
            }

            using var tableStream = new MemoryStream(fileTable);
            using var reader = new BinaryReader(tableStream);
            stream.InitFileList(reader);
            // An empty archive needs something in its table, because no size in the header may be 0.
            if (strict && stream.FileListCount > 0 && tableStream.Position != tableStream.Length) {
                throw new InvalidDataException($"The file table goes on after its {stream.FileListCount} rows.");
            }

            return stream.FileList;
        }

        // A row of the file table belongs to the file with its number. Unless the files are numbered from 1 without a gap,
        // and there is a row for each, one can end up with the data of another, or be lost before anybody looks at its data.
        private static void CheckFileList(IPackStream stream) {
            if ((ulong) stream.FileList.Count != stream.FileListCount) {
                throw new InvalidDataException($"The file list has {stream.FileList.Count} files, but the file table has {stream.FileListCount}.");
            }
            for (int i = 0; i < stream.FileList.Count; i++) {
                if (stream.FileList[i].Index != i + 1) {
                    throw new InvalidDataException($"File {i + 1} of the file list has the number {stream.FileList[i].Index}.");
                }
            }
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
        /// Throws in the cases <see cref="GetBytes"/> does, and also if a size or the checksum does not match.
        /// Does not build the contents.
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
