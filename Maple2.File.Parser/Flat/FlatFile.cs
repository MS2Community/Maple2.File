using System.Runtime.CompilerServices;
using Maple2.File.Parser.Tools;

namespace Maple2.File.Parser.Flat;

/// <summary>A flat file by itself. The mixins of the type are only names until all files are read.</summary>
internal sealed class FlatFile {
    public readonly FlatType Type;
    public readonly List<string> Mixins;

    public FlatFile(FlatType type, List<string> mixins) {
        Type = type;
        Mixins = mixins;
    }

    /// <summary>
    /// Returns null if the file is anything but a plain list of traits, mixins, properties and behaviors. Files repeat
    /// the same names over and over, so they share the strings in names.
    /// </summary>
    [MethodImpl(Jit.OPTIMIZED)]
    public static FlatFile? TryRead(byte[] data, string path, Utf8NameTable names) {
        var scanner = new Utf8XmlScanner(data);
        Span<Utf8Range> values = stackalloc Utf8Range[4];
        if (!scanner.ReadDeclaration() || !scanner.TryReadStart("model"u8) || !TryReadAttributes(ref scanner, data, values, out int found, out bool isEmpty)
            || isEmpty || found != (Name | Id) || !uint.TryParse(FlatValue.ToText(values[1].Of(data)), out uint id)) {
            return null;
        }

        var type = new FlatType(FlatValue.ToText(values[0].Of(data)), id) {
            Path = path,
        };
        var mixins = new List<string>();
        while (true) {
            if (scanner.TryReadStart("property"u8)) {
                if (!TryReadProperty(ref scanner, data, type, names)) {
                    return null;
                }
            } else if (scanner.TryReadStart("mixin"u8)) {
                if (!TryReadAttributes(ref scanner, data, values, out found, out isEmpty) || !isEmpty || (found & Name) == 0) {
                    return null;
                }
                mixins.Add(names.GetText(values[0].Of(data)));
            } else if (scanner.TryReadStart("behavior"u8)) {
                if (!TryReadAttributes(ref scanner, data, values, out found, out isEmpty) || !isEmpty || (found & Required) != Required) {
                    return null;
                }
                var behavior = new FlatBehavior {
                    Name = names.GetText(values[0].Of(data)),
                    Id = names.GetText(values[1].Of(data)),
                    Type = names.GetText(values[2].Of(data)),
                    Source = ((found & Source) != 0 ? names.GetText(values[3].Of(data)) : null)!,
                };
                if (!type.Behaviors.TryAdd(behavior.Name, behavior)) {
                    return null;
                }
            } else if (scanner.TryReadStart("trait"u8)) {
                if (!TryReadTrait(ref scanner, data, type.Trait, names)) {
                    return null;
                }
            } else {
                break;
            }
        }

        return scanner.TryReadEnd("model"u8) && scanner.ReadEndOfFile() ? new FlatFile(type, mixins) : null;
    }

    private const int Name = 1;
    private const int Id = 2;
    private const int Kind = 4; // type
    private const int Source = 8;
    private const int Required = Name | Id | Kind;

    // Reads name, id, type and source to values, in that order, and sets the bits of those that are there.
    private static bool TryReadAttributes(ref Utf8XmlScanner scanner, byte[] data, scoped Span<Utf8Range> values, out int found, out bool isEmpty) {
        found = 0;
        isEmpty = false;
        while (scanner.TryReadAttribute(out ReadOnlySpan<byte> name, out Utf8Range value)) {
            int number = name.SequenceEqual("name"u8) ? 0 : name.SequenceEqual("id"u8) ? 1 : name.SequenceEqual("type"u8) ? 2 : name.SequenceEqual("source"u8) ? 3 : -1;
            if (number < 0 || (found & (1 << number)) != 0) {
                return false;
            }
            found |= 1 << number;
            values[number] = value;
        }
        return scanner.ReadStartEnd(out isEmpty);
    }

    // An element with nothing but a value and, for a set, an index.
    private static bool TryReadValue(ref Utf8XmlScanner scanner, out Utf8Range value, out Utf8Range index, out bool hasIndex) {
        value = default;
        index = default;
        hasIndex = false;
        bool hasValue = false;
        while (scanner.TryReadAttribute(out ReadOnlySpan<byte> name, out Utf8Range attribute)) {
            if (name.SequenceEqual("value"u8) && !hasValue) {
                (value, hasValue) = (attribute, true);
            } else if (name.SequenceEqual("index"u8) && !hasIndex) {
                (index, hasIndex) = (attribute, true);
            } else {
                return false;
            }
        }
        return scanner.ReadStartEnd(out bool isEmpty) && isEmpty && hasValue;
    }

    private static bool TryReadTrait(ref Utf8XmlScanner scanner, byte[] data, List<string> traits, Utf8NameTable names) {
        if (!TryReadValue(ref scanner, out Utf8Range value, out _, out bool hasIndex) || hasIndex) {
            return false;
        }
        traits.Add(names.GetText(value.Of(data)));
        return true;
    }

    [MethodImpl(Jit.OPTIMIZED)]
    private static bool TryReadProperty(ref Utf8XmlScanner scanner, byte[] data, FlatType type, Utf8NameTable names) {
        Span<Utf8Range> values = stackalloc Utf8Range[4];
        if (!TryReadAttributes(ref scanner, data, values, out int found, out bool isEmpty) || (found & Required) != Required) {
            return false;
        }

        var property = new FlatProperty {
            Name = names.GetText(values[0].Of(data)),
            Id = names.GetText(values[1].Of(data)),
            Type = names.GetText(values[2].Of(data)),
            Source = ((found & Source) != 0 ? names.GetText(values[3].Of(data)) : null)!,
        };
        bool isAssoc = property.Type.StartsWith("Assoc");
        List<(string, string)>? entries = isAssoc ? new List<(string, string)>() : null;
        Utf8Range first = default;
        bool hasSet = false;
        while (!isEmpty) {
            if (scanner.TryReadStart("set"u8)) {
                if (!TryReadValue(ref scanner, out Utf8Range value, out Utf8Range index, out bool hasIndex) || isAssoc && !hasIndex) {
                    return false;
                }
                entries?.Add((FlatValue.ToText(index.Of(data)), FlatValue.ToText(value.Of(data))));
                if (!hasSet) {
                    (first, hasSet) = (value, true);
                }
            } else if (scanner.TryReadStart("trait"u8)) {
                if (!TryReadTrait(ref scanner, data, property.Trait, names)) {
                    return false;
                }
            } else if (scanner.TryReadEnd("property"u8)) {
                break;
            } else {
                return false;
            }
        }

        if (!isAssoc && !hasSet) {
            return false;
        }
        property.Value = isAssoc ? FlatProperty.ParseAssocType(property.Type, entries!) : FlatValue.Parse(property.Type, first.Of(data));
        return type.Properties.TryAdd(property.Name, property);
    }
}
