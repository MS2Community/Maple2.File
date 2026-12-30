using System.Collections.Concurrent;
using Maple2.File.IO.Crypto.Common;
using Maple2.File.IO.Nif;
using Maple2.File.Parser.Tools;

namespace Maple2.File.Parser;

public class NifParser {
    // Files are read ahead of the caller up to both of these. The second one is in bytes.
    private static readonly int MaxFilesAhead = Environment.ProcessorCount * 8;
    private const long MaxSizeAhead = 64 << 20;

    private readonly List<PrefixedM2dReader> modelM2dReaders;

    public NifParser(List<PrefixedM2dReader> modelM2dReaders) {
        this.modelM2dReaders = modelM2dReaders;
    }

    /// <summary>
    /// Returns the files in the order they are in the archives. An enumerator only runs on one thread at a time,
    /// even in Parallel.ForEach, so other threads decrypt and decompress the next few files meanwhile.
    /// </summary>
    public IEnumerable<(uint llid, string relpath, NifDocument document)> Parse() {
        using var readers = new ReaderThreads();
        using IEnumerator<PendingFile> files = ListFiles().GetEnumerator();
        var ahead = new Queue<PendingFile>();
        long sizeAhead = 0;
        bool hasMore = true;
        while (true) {
            while (hasMore && (ahead.Count == 0 || ahead.Count < MaxFilesAhead && sizeAhead < MaxSizeAhead)) {
                hasMore = files.MoveNext();
                if (hasMore) {
                    ahead.Enqueue(files.Current);
                    sizeAhead += files.Current.Size;
                    readers.Add(files.Current.Data);
                }
            }
            if (!ahead.TryDequeue(out PendingFile? file)) {
                yield break;
            }
            sizeAhead -= file.Size;

            byte[] data;
            try {
                data = file.Data.GetAwaiter().GetResult();
            } catch (Exception ex) {
                Console.Error.WriteLine($"[NifParser] Failed to decrypt: {file.Path} from {file.Reader.PathPrefix} (FileIndex={file.Entry.FileHeader?.FileIndex}): {ex.Message}");
                continue;
            }

            yield return (LlidHash.Hash(file.Path), file.Path, new NifDocument(file.Path, data));
        }
    }

    private IEnumerable<PendingFile> ListFiles() {
        foreach (PrefixedM2dReader nifReader in modelM2dReaders) {
            foreach (PackFileEntry entry in nifReader.Files.Where(entry => entry.Name.EndsWith(".nif"))) {
                yield return new PendingFile(nifReader, entry);
            }
        }
    }

    private sealed class PendingFile {
        public readonly PrefixedM2dReader Reader;
        public readonly PackFileEntry Entry;
        public readonly string Path;
        public readonly Task<byte[]> Data;
        /// <summary>Only an estimate, because the header can be wrong.</summary>
        public readonly long Size;

        public PendingFile(PrefixedM2dReader reader, PackFileEntry entry) {
            Reader = reader;
            Entry = entry;
            Path = reader.PathPrefix + entry.Name;
            Data = new Task<byte[]>(() => reader.GetBytes(entry));
            Size = (long) Math.Min(entry.FileHeader?.FileSize ?? 0, (ulong) MaxSizeAhead);
        }
    }

    /// <summary>
    /// Runs tasks in the order they are added. Not on the thread pool, because Parallel.ForEach fills that with threads
    /// that wait for the enumerator.
    /// </summary>
    private sealed class ReaderThreads : IDisposable {
        private readonly BlockingCollection<Task> tasks = new();
        private readonly List<Thread> threads = new();
        private volatile bool isStopped;

        public void Add(Task task) {
            tasks.Add(task);
            if (threads.Count < Environment.ProcessorCount) {
                var thread = new Thread(Run) { IsBackground = true, Name = nameof(NifParser) };
                threads.Add(thread);
                thread.Start();
            }
        }

        private void Run() {
            foreach (Task task in tasks.GetConsumingEnumerable()) {
                if (isStopped) {
                    return;
                }
                task.RunSynchronously(TaskScheduler.Default);
                _ = task.Exception; // The caller may never get to this file, and an exception nobody looks at is reported.
            }
        }

        // Waits for the files that are being read, so that the archives can be closed right after.
        public void Dispose() {
            isStopped = true;
            tasks.CompleteAdding();
            foreach (Thread thread in threads) {
                thread.Join();
            }
            tasks.Dispose();
        }
    }
}
