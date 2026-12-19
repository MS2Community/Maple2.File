using System.Diagnostics;
using Maple2.File.IO;

if (args.Length < 1) {
    Console.Error.WriteLine("Usage: MS2Verify <path-to-m2d-or-directory> [...more paths]");
    Console.Error.WriteLine("Returns 0 on success, 1 if scan access is denied, an archive is empty or verification fails.");
    return 2;
}

static bool IsArchive(string path) => path.EndsWith(".m2d", StringComparison.OrdinalIgnoreCase);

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
        using var reader = new M2dReader(path);
        total = reader.Files.Count;
        if (total == 0) {
            failures.Add($"{path} :: Archive contains no entries.");
        }

        foreach (var entry in reader.Files) {
            try {
                _ = reader.GetBytes(entry);
                verified++;
            } catch (Exception ex) {
                failures.Add($"{path} :: {entry.Name} -> {ex.Message}");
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
