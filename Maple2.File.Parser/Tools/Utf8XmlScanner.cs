using System.Runtime.CompilerServices;
using System.Text;

namespace Maple2.File.Parser.Tools;

/// <summary>Optimises a method in full the first time it runs. Unity's netstandard2.1 does not have the option.</summary>
internal static class Jit {
#if NETCOREAPP
    public const MethodImplOptions OPTIMIZED = MethodImplOptions.AggressiveOptimization;
#else
    public const MethodImplOptions OPTIMIZED = 0;
#endif
}

/// <summary>
/// Reads the part of XML that the exported flat and xblock files are written in: elements with plain ASCII
/// attributes and no text. It has to be at least as strict as XmlReader. Every method returns false for
/// anything else, valid XML or not, and the caller then has to read the file with XmlReader instead.
/// </summary>
internal ref struct Utf8XmlScanner {
    private readonly ReadOnlySpan<byte> data;
    private int position;

    public Utf8XmlScanner(ReadOnlySpan<byte> data) {
        this.data = data;
        position = 0;
    }

    /// <summary>Reads the byte order mark, if there is one, and the XML declaration.</summary>
    public bool ReadDeclaration() {
        TryRead("\uFEFF"u8);
        return TryRead("<?xml version=\"1.0\" encoding=\"utf-8\"?>"u8);
    }

    /// <summary>Reads up to the attributes of the next element, if it has this name.</summary>
    public bool TryReadStart(ReadOnlySpan<byte> name) {
        SkipSpace();
        int end = position + 1 + name.Length;
        if (end >= data.Length || data[position] != '<' || !data.Slice(position + 1, name.Length).SequenceEqual(name) || !EndsName(data[end])) {
            return false;
        }
        position = end;
        return true;
    }

    /// <summary>Reads the closing tag of an element, if it is next and has this name.</summary>
    public bool TryReadEnd(ReadOnlySpan<byte> name) {
        SkipSpace();
        int end = position + 2 + name.Length;
        if (end >= data.Length || data[position] != '<' || data[position + 1] != '/' || !data.Slice(position + 2, name.Length).SequenceEqual(name) || !EndsName(data[end])) {
            return false;
        }
        position = end;
        SkipSpace();
        return TryRead(">"u8);
    }

    /// <summary>Reads the next attribute of the current element, if it has one more.</summary>
    [MethodImpl(Jit.OPTIMIZED)]
    public bool TryReadAttribute(out ReadOnlySpan<byte> name, out Utf8Range value) {
        name = default;
        value = default;
        int start = position;
        SkipSpace();
        if (position == start) {
            return false;
        }

        int nameStart = position;
        while (position < data.Length && (data[position] | 0x20) is >= 'a' and <= 'z') {
            position++;
        }
        name = data[nameStart..position];
        if (name.IsEmpty || !TryRead("=\""u8)) {
            position = nameStart;
            return false;
        }

        int valueStart = position;
        while (position < data.Length) {
            byte current = data[position];
            if (current == '"') {
                value = new Utf8Range(valueStart, position - valueStart);
                position++;
                return true;
            }
            // Control characters are invalid or change to a space, & starts a reference and < is invalid.
            if (current is < 0x20 or >= 0x7F or (byte) '&' or (byte) '<') {
                break;
            }
            position++;
        }

        position = nameStart;
        return false;
    }

    /// <summary>
    /// Reads the end of the opening tag after its attributes. This is what fails if
    /// <see cref="TryReadAttribute"/> stopped at something it cannot read.
    /// </summary>
    public bool ReadStartEnd(out bool isEmpty) {
        SkipSpace();
        isEmpty = TryRead("/>"u8);
        return isEmpty || TryRead(">"u8);
    }

    /// <summary>Whether nothing but whitespace is left.</summary>
    public bool ReadEndOfFile() {
        SkipSpace();
        return position == data.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryRead(ReadOnlySpan<byte> literal) {
        if (!data[position..].StartsWith(literal)) {
            return false;
        }
        position += literal.Length;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SkipSpace() {
        while (position < data.Length && IsSpace(data[position])) {
            position++;
        }
    }

    private static bool IsSpace(byte value) => value is (byte) ' ' or (byte) '\n' or (byte) '\t' or (byte) '\r';

    private static bool EndsName(byte value) => IsSpace(value) || value is (byte) '>' or (byte) '/';
}

/// <summary>Where a piece of ASCII text is in a file.</summary>
internal readonly struct Utf8Range {
    public readonly int Start;
    public readonly int Length;

    public Utf8Range(int start, int length) {
        Start = start;
        Length = length;
    }

    public ReadOnlySpan<byte> Of(byte[] data) => data.AsSpan(Start, Length);
}

/// <summary>Numbers distinct names in the order they are first added, and has one string for each.</summary>
internal sealed class Utf8NameTable {
    private readonly List<string> names = new();
    private readonly List<byte[]> keys = new();
    private int[] buckets = new int[256]; // Number of the name plus one, 0 is free.

    public int Count => names.Count;

    public string this[int number] => names[number];

    /// <summary>The string of a name, which is added if it is new.</summary>
    public string GetText(ReadOnlySpan<byte> name) => names[Add(name)];

    /// <summary>The number of a name, which is added if it is new.</summary>
    [MethodImpl(Jit.OPTIMIZED)]
    public int Add(ReadOnlySpan<byte> name) {
        for (int bucket = Hash(name) & (buckets.Length - 1); ; bucket = (bucket + 1) & (buckets.Length - 1)) {
            int number = buckets[bucket] - 1;
            if (number >= 0) {
                if (name.SequenceEqual(keys[number])) {
                    return number;
                }
                continue;
            }

            keys.Add(name.ToArray());
            names.Add(Encoding.UTF8.GetString(name));
            buckets[bucket] = names.Count;
            if (names.Count * 2 > buckets.Length) {
                Grow();
            }
            return names.Count - 1;
        }
    }

    private void Grow() {
        buckets = new int[buckets.Length * 2];
        for (int number = 0; number < keys.Count; number++) {
            int bucket = Hash(keys[number]) & (buckets.Length - 1);
            while (buckets[bucket] != 0) {
                bucket = (bucket + 1) & (buckets.Length - 1);
            }
            buckets[bucket] = number + 1;
        }
    }

    // FNV1A32
    private static int Hash(ReadOnlySpan<byte> name) {
        unchecked {
            uint hash = 0x811C9DC5;
            foreach (byte value in name) {
                hash = (hash ^ value) * 0x01000193;
            }
            return (int) (hash ^ (hash >> 15));
        }
    }
}
