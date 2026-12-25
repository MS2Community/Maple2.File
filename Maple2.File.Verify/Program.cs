using System.Diagnostics;
using Maple2.File.IO;
using Maple2.File.IO.Crypto.Common;

if (args.Length < 1) {
    Console.Error.WriteLine("Usage: MS2Verify <path-to-m2d-or-directory> [...more paths]");
    Console.Error.WriteLine("Returns 0 on success, 1 if scan access is denied, an archive is empty or verification fails.");
    return 2;
}

static bool IsArchive(string path) => path.EndsWith(".m2d", StringComparison.OrdinalIgnoreCase);

// Checks every entry and returns an error message for each one, in entry order. Only a completed check
// turns the message into null, so an entry that was missed for any reason counts as a failure.
static string?[] CheckEntries(M2dReader reader) {
    const uint largeEntry = 1 << 20;
    const int batch = 16;
    const long bytesPerWorker = 1 << 18;

    IReadOnlyList<PackFileEntry> files = reader.Files;
    string?[] errors = new string?[files.Count];
    Array.Fill(errors, "The entry was not checked.");

    // Largest first, so that no worker is left alone with a big entry at the end. The rest go in small
    // batches in file order.
    long totalSize = 0;
    var large = new List<(uint Size, int Index)>();
    for (int i = 0; i < files.Count; i++) {
        uint size = SizeOf(files[i]);
        totalSize += size;
        if (size >= largeEntry) {
            large.Add((size, i));
        }
    }
    large.Sort((a, b) => b.Size.CompareTo(a.Size));

    int nextLarge = 0;
    int nextBatch = 0;
    long workers = Math.Min(Environment.ProcessorCount, 1 + totalSize / bytesPerWorker);
    // A worker holds an entry both encoded and decoded, in buffers of up to twice the size. Use fewer
    // workers when that does not fit in memory.
    long memoryPerWorker = 4L * (large.Count > 0 ? large[0].Size : largeEntry);
    workers = Math.Clamp(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / memoryPerWorker, 1, workers);
    var threads = new List<Thread>((int) workers);
    for (int i = 1; i < workers; i++) {
        Thread thread;
        try {
            thread = new Thread(Work);
            thread.Start();
        } catch (OutOfMemoryException) {
            // The system allows no more threads. The ones there are share out the work all the same.
            break;
        }
        threads.Add(thread);
    }
    Work();
    foreach (Thread thread in threads) {
        thread.Join();
    }
    return errors;

    // An entry that the file table does not mention has no header. Checking it fails.
    static uint SizeOf(PackFileEntry entry) => entry.FileHeader?.EncodedFileSize ?? 0;

    void Work() {
        try {
            int position;
            while ((position = Interlocked.Increment(ref nextLarge) - 1) < large.Count) {
                Check(large[position].Index);
            }
            while ((position = Interlocked.Add(ref nextBatch, batch) - batch) < files.Count) {
                int end = Math.Min(position + batch, files.Count);
                for (int i = position; i < end; i++) {
                    if (SizeOf(files[i]) < largeEntry) {
                        Check(i);
                    }
                }
            }
        } catch (OutOfMemoryException) {
            // There was not even memory for an error message. The entry stays unchecked and fails the run.
        }
    }

    void Check(int index) {
        try {
            reader.CheckEntry(files[index]);
            errors[index] = null;
        } catch (Exception ex) {
            errors[index] = ex.Message;
        }
    }
}

var archives = new HashSet<string>(StringComparer.Ordinal);
foreach (string arg in args) {
    if (Directory.Exists(arg)) {
        try {
            archives.UnionWith(Directory.EnumerateFiles(arg, "*", SearchOption.AllDirectories).Where(IsArchive));
        } catch (UnauthorizedAccessException ex) {
            Console.Error.WriteLine($"Failed to scan '{arg}': {ex.Message}");
            return 1;
        }
    } else if (File.Exists(arg) && IsArchive(arg)) {
        archives.Add(arg);
    } else {
        Console.Error.WriteLine($"Skipping '{arg}': not an .m2d file or directory.");
    }
}

if (archives.Count == 0) {
    Console.Error.WriteLine("No .m2d archives found.");
    return 2;
}

var failures = new List<string>();
var totalStopwatch = Stopwatch.StartNew();

foreach (string path in archives.OrderBy(p => p)) {
    var sw = Stopwatch.StartNew();
    int failuresBefore = failures.Count;
    int verified = 0;
    int total = 0;

    try {
        using var reader = new M2dReader(path, strict: true);
        total = reader.Files.Count;
        if (total == 0) {
            failures.Add($"{path} :: Archive contains no entries.");
        }

        string?[] errors = CheckEntries(reader);
        for (int i = 0; i < errors.Length; i++) {
            if (errors[i] == null) {
                verified++;
            } else {
                failures.Add($"{path} :: {reader.Files[i].Name} -> {errors[i]}");
            }
        }
    } catch (Exception ex) {
        failures.Add($"{path} :: <archive open> -> {ex.Message}");
    }

    sw.Stop();
    string status = failures.Count == failuresBefore ? "OK" : "FAIL";
    Console.WriteLine($"[{status}] {path}  ({verified}/{total} entries, {sw.ElapsedMilliseconds}ms)");
}

totalStopwatch.Stop();
Console.WriteLine();
Console.WriteLine($"Verified {archives.Count} archive(s) in {totalStopwatch.ElapsedMilliseconds}ms");

if (failures.Count > 0) {
    Console.Error.WriteLine();
    Console.Error.WriteLine($"FAILED: {failures.Count} verification error{(failures.Count == 1 ? "" : "s")}:");
    foreach (string f in failures) {
        Console.Error.WriteLine($"  {f}");
    }
    return 1;
}

Console.WriteLine("All entries verified successfully.");
return 0;
