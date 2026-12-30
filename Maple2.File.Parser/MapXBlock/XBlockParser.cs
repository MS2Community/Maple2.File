using System.Reflection;
using System.Xml;
using System.Xml.Serialization;
using Maple2.File.Flat;
using Maple2.File.IO;
using Maple2.File.IO.Crypto.Common;
using Maple2.File.Parser.Flat;

namespace Maple2.File.Parser.MapXBlock;

public class XBlockParser {
    private readonly M2dReader reader;
    private readonly XmlSerializer serializer;
    private readonly ClassLookup lookup;
    private readonly FlatTypeIndex index;
    private readonly HashSet<Type> includeEntities;

    // Stream of error logs
    public Action<string> OnError;

    public XBlockParser(M2dReader reader, FlatTypeIndex index) {
        this.reader = reader;
        this.index = index ?? new FlatTypeIndex(reader);

        serializer = new XmlSerializer(typeof(GameXBlock));
        lookup = new RuntimeClassLookup(this.index);
        includeEntities = new HashSet<Type>();
    }

    public bool Include(Type type) {
        if (!typeof(IMapEntity).IsAssignableFrom(type)) {
            return false;
        }

        includeEntities.Add(type);
        return true;
    }

    public ParallelQuery<(string xblock, IEnumerable<IMapEntity> entities)> Parallel() {
        var factory = new EntityFactory(lookup, index);
        return reader.Files
            .Where(file => file.Name.StartsWith("xblock/"))
            .AsParallel()
            .Select(file => {
                string xblock = Path.GetFileNameWithoutExtension(file.Name);
                return (xblock, ParseEntities(file, factory));
            });
    }

    public void Parse(Action<string, IEnumerable<IMapEntity>> callback) {
        var factory = new EntityFactory(lookup, index);
        foreach (PackFileEntry file in reader.Files) {
            if (!file.Name.StartsWith("xblock/")) {
                continue;
            }

            string xblock = Path.GetFileNameWithoutExtension(file.Name);
            callback(xblock, ParseEntities(file, factory));
        }
    }

    public void ParseMap(string xblock, Action<IEnumerable<IMapEntity>> callback) {
        PackFileEntry file = reader.Files
            .FirstOrDefault(file => file.Name.Equals($"xblock/{xblock}.xblock"));
        if (file == default) {
            return;
        }

        callback(ParseEntities(file, new EntityFactory(lookup, index)));
    }

    public static IEnumerable<string> CheckParseOrder(ICollection<Type> types) {
        // Validate input types are all IMapEntity.
        foreach (Type parseType in types) {
            if (!typeof(IMapEntity).IsAssignableFrom(parseType)) {
                throw new ArgumentException($"Type {parseType.Name} is not IMapEntity");
            }
        }

        foreach (Type entityType in Assembly.GetAssembly(typeof(IMapEntity)).GetTypes()) {
            var assignable = new List<string>();
            foreach (Type parseType in types) {
                if (parseType.IsAssignableFrom(entityType)) {
                    assignable.Add(parseType.Name);
                }
            }

            if (assignable.Count > 1) {
                yield return $"Warning: {entityType.Name} is captured by {string.Join(", ", assignable)}";
            }
        }
    }

    private IEnumerable<IMapEntity> ParseEntities(PackFileEntry file, EntityFactory factory) {
        XBlockDocument? document;
        GameXBlock? block = null;
        try {
            byte[] data = reader.GetBytes(file);
            document = XBlockDocument.TryRead(data);
            if (document == null) {
                block = serializer.Deserialize(XmlReader.Create(new MemoryStream(data))) as GameXBlock;
            }
        } catch (Exception ex) {
            OnError?.Invoke($"Failed to deserialize xblock '{file.Name}': {ex.Message}");
            if (ex.InnerException != null) {
                OnError?.Invoke($"  Inner: {ex.InnerException.Message}");
            }
            return Array.Empty<IMapEntity>();
        }

        if (document == null) {
            if (block == null) {
                return Array.Empty<IMapEntity>();
            }
            document = XBlockDocument.From(block);
        }

        return CreateEntities(document, factory, file.Name);
    }

    // Lazy, and creates new entities each time it is enumerated.
    private IEnumerable<IMapEntity> CreateEntities(XBlockDocument document, EntityFactory factory, string mapId) {
        // By their number in the document. Filled in as needed, always with the same values.
        var models = new EntityFactory.Model?[document.Models.Count];
        var properties = new EntityFactory.Property?[]?[document.Models.Count];
        var unknownModels = new HashSet<string>();

        return Enumerable.Range(0, document.EntityCount)
            .Where(entity => {
                int number = document.GetEntity(entity).Model;
                EntityFactory.Model model = models[number] ??= factory.GetModel(document.Models[number]);
                return model.MixinType != null && (includeEntities.Count == 0 || IsIncluded(model.MixinType));
            })
            .Select(entity => {
                int number = document.GetEntity(entity).Model;
                EntityFactory.Model model = models[number]!;
                try {
                    return CreateEntity(document, entity, model, properties[number] ??= new EntityFactory.Property?[document.PropertyNames.Count], mapId);
                } catch (UnknownModelTypeException ex) {
                    // Reduce noise from this exception to once per file
                    if (unknownModels.Add(model.Name)) {
                        OnError?.Invoke(ex.Message);
                    }
                    return null;
                }
            })
            .Where(entity => entity != null)!;
    }

    private bool IsIncluded(Type mixinType) {
        return includeEntities.Any(keep => keep.IsAssignableFrom(mixinType));
    }

    private IMapEntity CreateEntity(XBlockDocument document, int number, EntityFactory.Model model, EntityFactory.Property?[] properties, string mapId) {
        IMapEntity mapEntity = model.Create(OnError, out EntityFactory.Prototype prototype);

        // Assign entity specific values
        (int start, int end) = document.GetProperties(number);
        for (int i = start; i < end; i++) {
            ReadOnlySpan<XBlockDocument.Set> sets = document.GetSets(i);
            // Not setting any values
            if (sets.IsEmpty) {
                continue;
            }

            int name = document.GetPropertyName(i);
            EntityFactory.Property property = properties[name] ??= model.GetProperty(document.PropertyNames[name]);
            if (!property.IsKnown) {
                OnError?.Invoke($"Ignoring unknown property {property.Name} on {model.Name} from map {mapId}");
                continue;
            }

            object value;
            if (property.IsAssoc) {
                var values = new List<(string, string)>(sets.Length);
                foreach (XBlockDocument.Set set in sets) {
                    values.Add((FlatValue.ToText(set.Index.Of(document.Data)), FlatValue.ToText(set.Value.Of(document.Data))));
                }
                value = FlatProperty.ParseAssocType(property.Type, values);
            } else {
                value = FlatValue.Parse(property.Type, sets[0].Value.Of(document.Data));
            }

            if (property.Field == null) {
                OnError?.Invoke($"Ignoring unknown field {property.Name} on {mapEntity.GetType().Name}");
                continue;
            }
            property.Field.SetValue(mapEntity, value);
        }

        XBlockDocument.Entity entity = document.GetEntity(number);
        prototype.ModelName.SetValue(mapEntity, model.Name);
        prototype.EntityId.SetValue(mapEntity, FlatValue.ToText(entity.Id.Of(document.Data)));
        prototype.EntityName.SetValue(mapEntity, FlatValue.ToText(entity.Name.Of(document.Data)));

        return mapEntity;
    }

    public void ParseXml(XmlReader xmlReader, Action<IEnumerable<IMapEntity>> callback) {
        if (serializer.Deserialize(xmlReader) is GameXBlock block) {
            callback(CreateEntities(XBlockDocument.From(block), new EntityFactory(lookup, index), "XML Input"));
        } else {
            callback(Array.Empty<IMapEntity>());
        }
    }
}
