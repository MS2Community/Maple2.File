using System.Globalization;
using Maple2.File.IO.Crypto.Stream;

namespace Maple2.File.IO.Crypto.Common {
    [Serializable]
    public class PackFileEntry : IComparable<PackFileEntry> {
        public int Index { get; set; } // The index of the file in the lookup table
        public string Hash { get; set; } // A hash assigned to all files in the directory
        public string Name { get; set; } // The full name of the file (path/name.ext)
        public string TreeName { get; set; } // The visual name displayed in the tree (name.ext)
        public IPackFileHeader FileHeader { get; set; } // The file information (size, offset, etc.)
        public byte[] Data { get; set; } // The raw, decrypted, and current data buffer of the file
        public bool Changed { get; set; } // If the data has been modified in the repacker

        public PackFileEntry CreateCopy(byte[] data = null) {
            return new PackFileEntry {
                Index = int.MaxValue,
                Hash = Hash,
                Name = Name,
                TreeName = TreeName,
                //FileHeader = this.FileHeader,
                Data = data ?? Data,
                Changed = true
            };
        }

        public int CompareTo(PackFileEntry entry) {
            if (Index == entry.Index) return 0;
            if (Index > entry.Index) return 1;
            return -1;
        }

        public override string ToString() {
            return string.IsNullOrEmpty(Hash) ? $"{Index},{Name}\r\n" : $"{Index},{Hash},{Name}\r\n";
        }

        /*
         * Creates a collection of pack file entries from the file string.
         *
         * @param fileString The string containing a table of of files
         *
         * @return A list of file entries with their index/hash/name loaded
         *
        */
        public static List<PackFileEntry> CreateFileList(string fileString) {
            List<PackFileEntry> fileList = new List<PackFileEntry>();

            // Rows are cut out as spans, because a big archive has well over 100,000 of them.
            ReadOnlySpan<char> rest = fileString.AsSpan();
            while (rest.Length > 0) {
                int end = rest.IndexOf("\r\n".AsSpan());
                ReadOnlySpan<char> entry = end < 0 ? rest : rest.Slice(0, end);
                rest = end < 0 ? default : rest.Slice(end + 2);

                int first = entry.IndexOf(',');
                if (first < 0) {
                    continue;
                }
                ReadOnlySpan<char> name = entry.Slice(first + 1);
                int second = name.IndexOf(',');
                ReadOnlySpan<char> hash = default;
                if (second >= 0) {
                    hash = name.Slice(0, second);
                    name = name.Slice(second + 1);
                    if (name.IndexOf(',') >= 0) {
                        continue;
                    }
                }

                var file = new PackFileEntry {
                    Index = int.Parse(entry.Slice(0, first), NumberStyles.Integer),
                    Name = name.ToString()
                };
                if (second >= 0) {
                    file.Hash = hash.ToString();
                }
                fileList.Add(file);
            }

            return fileList;
        }
    }
}
