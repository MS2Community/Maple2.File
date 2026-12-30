using System.Runtime.CompilerServices;
using System.Text;
using Maple2.File.Parser.Flat;
using Maple2.File.Parser.Tools;

namespace Maple2.File.Parser.MapXBlock;

/// <summary>
/// The entities of one xblock, as positions in its text. Holds what <see cref="GameXBlock"/> does in a few
/// arrays, because an xblock can have tens of thousands of entities and most of the text becomes a number.
/// </summary>
internal sealed class XBlockDocument {
    public readonly struct Entity {
        public readonly Utf8Range Id;
        public readonly Utf8Range Name;
        public readonly int Model; // Number in Models
        public readonly int FirstProperty;

        public Entity(Utf8Range id, Utf8Range name, int model, int firstProperty) {
            Id = id;
            Name = name;
            Model = model;
            FirstProperty = firstProperty;
        }
    }

    private readonly struct Property {
        public readonly int Name; // Number in PropertyNames
        public readonly int FirstSet;

        public Property(int name, int firstSet) {
            Name = name;
            FirstSet = firstSet;
        }
    }

    public readonly struct Set {
        public readonly Utf8Range Index;
        public readonly Utf8Range Value;

        public Set(Utf8Range index, Utf8Range value) {
            Index = index;
            Value = value;
        }
    }

    // Entities average 360 bytes of text. Arrays start with room for some more than that means, and grow if needed.
    private const int BytesPerEntity = 256;

    public readonly byte[] Data;
    public readonly Utf8NameTable Models = new();
    public readonly Utf8NameTable PropertyNames = new();

    private Entity[] entities;
    private Property[] properties;
    private Set[] sets;

    public int EntityCount { get; private set; }
    private int propertyCount;
    private int setCount;

    private XBlockDocument(byte[] data, int capacity) {
        Data = data;
        entities = new Entity[capacity];
        properties = new Property[capacity * 3];
        sets = new Set[capacity * 3];
    }

    public ref readonly Entity GetEntity(int index) => ref entities[index];

    /// <summary>The numbers of the properties of an entity.</summary>
    public (int Start, int End) GetProperties(int entity) {
        return (entities[entity].FirstProperty, entity + 1 < EntityCount ? entities[entity + 1].FirstProperty : propertyCount);
    }

    /// <summary>The number of the name of a property in <see cref="PropertyNames"/>.</summary>
    public int GetPropertyName(int property) => properties[property].Name;

    public ReadOnlySpan<Set> GetSets(int property) {
        int start = properties[property].FirstSet;
        int end = property + 1 < propertyCount ? properties[property + 1].FirstSet : setCount;
        return sets.AsSpan(start, end - start);
    }

    /// <summary>Returns null if the file has anything in it that exported xblocks do not.</summary>
    public static XBlockDocument? TryRead(byte[] data) {
        var document = new XBlockDocument(data, data.Length / BytesPerEntity + 16);
        return document.Read() ? document : null;
    }

    public static XBlockDocument From(GameXBlock block) {
        using var text = new MemoryStream();
        List<MapXBlock.Entity> source = block.entitySet.entity;

        Utf8Range Write(string value) {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            int start = (int) text.Position;
            text.Write(bytes, 0, bytes.Length);
            return new Utf8Range(start, bytes.Length);
        }

        var entities = new List<Entity>(source.Count);
        var properties = new List<Property>();
        var sets = new List<Set>();
        var models = new List<string>();
        var names = new List<string>();
        foreach (MapXBlock.Entity entity in source) {
            entities.Add(new Entity(Write(entity.id), Write(entity.name), models.Count, properties.Count));
            models.Add(entity.modelName);
            foreach (MapXBlock.Entity.Property property in entity.property) {
                properties.Add(new Property(names.Count, sets.Count));
                names.Add(property.name);
                foreach (MapXBlock.Entity.Set set in property.set) {
                    sets.Add(new Set(Write(set.index), Write(set.value)));
                }
            }
        }

        var document = new XBlockDocument(text.ToArray(), 0) {
            entities = entities.ToArray(),
            properties = properties.ToArray(),
            sets = sets.ToArray(),
            EntityCount = entities.Count,
            propertyCount = properties.Count,
            setCount = sets.Count,
        };
        for (int i = 0; i < entities.Count; i++) {
            Entity entity = entities[i];
            document.entities[i] = new Entity(entity.Id, entity.Name, document.Models.Add(Encoding.UTF8.GetBytes(models[i])), entity.FirstProperty);
        }
        for (int i = 0; i < properties.Count; i++) {
            document.properties[i] = new Property(document.PropertyNames.Add(Encoding.UTF8.GetBytes(names[i])), properties[i].FirstSet);
        }
        return document;
    }

    // There are few xblocks but each one is large, so these cannot wait for the runtime to optimise them.
    [MethodImpl(Jit.OPTIMIZED)]
    private bool Read() {
        var scanner = new Utf8XmlScanner(Data);
        if (!scanner.ReadDeclaration()
            || !scanner.TryReadStart("game"u8) || !scanner.ReadStartEnd(out bool isEmpty) || isEmpty
            || !scanner.TryReadStart("entitySet"u8) || !scanner.ReadStartEnd(out isEmpty) || isEmpty) {
            return false;
        }
        while (scanner.TryReadStart("entity"u8)) {
            if (!ReadEntity(ref scanner)) {
                return false;
            }
        }
        return scanner.TryReadEnd("entitySet"u8) && scanner.TryReadEnd("game"u8) && scanner.ReadEndOfFile();
    }

    [MethodImpl(Jit.OPTIMIZED)]
    private bool ReadEntity(ref Utf8XmlScanner scanner) {
        Utf8Range id = default, model = default, entityName = default;
        bool hasId = false, hasModel = false, hasName = false, hasIterations = false;
        while (scanner.TryReadAttribute(out ReadOnlySpan<byte> name, out Utf8Range value)) {
            // An attribute that is there twice is an error.
            if (name.SequenceEqual("id"u8) && !hasId) {
                (id, hasId) = (value, true);
            } else if (name.SequenceEqual("modelName"u8) && !hasModel) {
                (model, hasModel) = (value, true);
            } else if (name.SequenceEqual("name"u8) && !hasName) {
                (entityName, hasName) = (value, true);
            } else if (name.SequenceEqual("iterations"u8) && !hasIterations && FlatValue.TryParseDigits(value.Of(Data), out _)) {
                hasIterations = true; // Nothing uses it, but it has to be a number.
            } else {
                return false;
            }
        }
        if (!scanner.ReadStartEnd(out bool isEmpty)) {
            return false;
        }

        if (EntityCount == entities.Length) {
            Array.Resize(ref entities, entities.Length * 2);
        }
        entities[EntityCount++] = new Entity(id, entityName, Models.Add(model.Of(Data)), propertyCount);
        if (isEmpty) {
            return true;
        }
        while (scanner.TryReadStart("property"u8)) {
            if (!ReadProperty(ref scanner)) {
                return false;
            }
        }
        return scanner.TryReadEnd("entity"u8);
    }

    [MethodImpl(Jit.OPTIMIZED)]
    private bool ReadProperty(ref Utf8XmlScanner scanner) {
        Utf8Range propertyName = default;
        bool hasName = false;
        while (scanner.TryReadAttribute(out ReadOnlySpan<byte> name, out Utf8Range value)) {
            if (!name.SequenceEqual("name"u8) || hasName) {
                return false;
            }
            (propertyName, hasName) = (value, true);
        }
        if (!scanner.ReadStartEnd(out bool isEmpty)) {
            return false;
        }

        if (propertyCount == properties.Length) {
            Array.Resize(ref properties, properties.Length * 2);
        }
        properties[propertyCount++] = new Property(PropertyNames.Add(propertyName.Of(Data)), setCount);
        if (isEmpty) {
            return true;
        }
        while (scanner.TryReadStart("set"u8)) {
            if (!ReadSet(ref scanner)) {
                return false;
            }
        }
        return scanner.TryReadEnd("property"u8);
    }

    [MethodImpl(Jit.OPTIMIZED)]
    private bool ReadSet(ref Utf8XmlScanner scanner) {
        Utf8Range index = default, setValue = default;
        bool hasIndex = false, hasValue = false;
        while (scanner.TryReadAttribute(out ReadOnlySpan<byte> name, out Utf8Range value)) {
            if (name.SequenceEqual("value"u8) && !hasValue) {
                (setValue, hasValue) = (value, true);
            } else if (name.SequenceEqual("index"u8) && !hasIndex) {
                (index, hasIndex) = (value, true);
            } else {
                return false;
            }
        }
        if (!scanner.ReadStartEnd(out bool isEmpty) || !isEmpty && !scanner.TryReadEnd("set"u8)) {
            return false;
        }

        if (setCount == sets.Length) {
            Array.Resize(ref sets, sets.Length * 2);
        }
        sets[setCount++] = new Set(index, setValue);
        return true;
    }
}
