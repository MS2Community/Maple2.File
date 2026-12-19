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

            string[] entries = fileString.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string entry in entries) {
                int commaCount = 0;
                foreach (char c in entry) {
                    if (c == ',')
                        ++commaCount;
                }

                if (commaCount is not (1 or 2)) {
                    continue;
                }

                string[] fields = entry.Split(',');
                var file = new PackFileEntry {
                    Index = int.Parse(fields[0]),
                    Name = fields[^1]
                };
                if (fields.Length == 3) {
                    file.Hash = fields[1];
                }
                fileList.Add(file);
            }

            return fileList;
        }
    }
}
