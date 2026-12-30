using System.Collections;
using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using Maple2.File.Flat;
using Maple2.File.Parser.Flat;

namespace Maple2.File.Parser.MapXBlock;

/// <summary>
/// Creates map entities. Sets up one entity for each model and copies it, instead of assigning every property of
/// the model again for each entity. Safe to use from several threads. Changes to the index are only seen
/// by models that have not been used yet, so each pass over the archive starts with a new factory.
/// </summary>
internal sealed class EntityFactory {
    private readonly ClassLookup lookup;
    private readonly FlatTypeIndex index;
    private readonly ConcurrentDictionary<string, Model> models = new();

    public EntityFactory(ClassLookup lookup, FlatTypeIndex index) {
        this.lookup = lookup;
        this.index = index;
    }

    public Model GetModel(string name) {
        return models.TryGetValue(name, out Model? model) ? model : models.GetOrAdd(name, new Model(this, name));
    }

    /// <summary>What an entity can assign to one property of its model.</summary>
    public sealed class Property {
        public readonly string Name;
        public readonly bool IsKnown; // Whether the model has it
        public readonly string Type = string.Empty;
        public readonly bool IsAssoc;
        /// <summary>Null if the class does not have the property.</summary>
        public readonly FieldInfo? Field;

        public Property(string name, FlatProperty? property, FieldInfo? field) {
            Name = name;
            Field = field;
            if (property != null) {
                IsKnown = true;
                Type = property.Type;
                IsAssoc = property.Type.StartsWith("Assoc");
            }
        }
    }

    public sealed class Model {
        private static readonly Func<object, object> CopyObject = (Func<object, object>) Delegate.CreateDelegate(
            typeof(Func<object, object>), typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!);

        public readonly string Name;
        /// <summary>Null if the model is unknown, and its entities are skipped.</summary>
        public readonly Type? MixinType;

        private readonly EntityFactory factory;
        private readonly ConcurrentDictionary<string, Property> properties = new();
        private volatile Prototype? prototype;

        public Model(EntityFactory factory, string name) {
            this.factory = factory;
            Name = name;
            try {
                MixinType = factory.lookup.GetMixinType(name);
            } catch {
                MixinType = null;
            }
        }

        public Property GetProperty(string name) {
            if (properties.TryGetValue(name, out Property? property)) {
                return property;
            }

            FlatProperty? modelProperty = factory.index.GetType(Name).GetProperty(name);
            FieldInfo? field = factory.lookup.GetField(factory.lookup.GetClass(Name), name);
            return properties.GetOrAdd(name, new Property(name, modelProperty, field));
        }

        /// <summary>Creates an entity that has the values of the model.</summary>
        public IMapEntity Create(Action<string>? onError, out Prototype source) {
            source = prototype ??= new Prototype(factory, Name, onError);
            // Reported again for each entity.
            foreach (string error in source.Errors) {
                onError?.Invoke(error);
            }

            object entity = CopyObject(source.Entity);
            foreach (FieldInfo field in source.OwnDictionaries) {
                field.SetValue(entity, CopyDictionary(field, source.Entity));
            }
            return (IMapEntity) entity;
        }

        private static object? CopyDictionary(FieldInfo field, object entity) {
            return field.GetValue(entity) switch {
                Dictionary<string, string> strings => new Dictionary<string, string>(strings),
                Dictionary<string, Vector3> points => new Dictionary<string, Vector3>(points),
                Dictionary<string, uint> numbers => new Dictionary<string, uint>(numbers),
                Dictionary<string, int> numbers => new Dictionary<string, int>(numbers),
                // Only the constructor knows how to make any other one.
                _ => field.GetValue(Activator.CreateInstance(entity.GetType())),
            };
        }
    }

    /// <summary>An entity with the values of its model, which is only there to be copied.</summary>
    public sealed class Prototype {
        public readonly object Entity;
        public readonly FieldInfo ModelName;
        public readonly FieldInfo EntityId;
        public readonly FieldInfo EntityName;
        /// <summary>
        /// Dictionaries that the constructor of the class makes for each entity. Those in the model itself are not
        /// here, because all of its entities share them.
        /// </summary>
        public readonly FieldInfo[] OwnDictionaries;
        public readonly List<string> Errors = new();

        public Prototype(EntityFactory factory, string modelName, Action<string>? onError) {
            Type type = factory.lookup.GetClass(modelName);
            Entity = Activator.CreateInstance(type) ?? throw new InvalidOperationException($"Unable to create instance of: {modelName}");

            // The constructor has the values of whichever model the class was generated from, which can be
            // another one with the same mixin. Only the properties of this model itself replace those.
            var shared = new HashSet<FieldInfo>();
            try {
                foreach (FlatProperty property in factory.index.GetType(modelName).GetProperties()) {
                    FieldInfo? field = factory.lookup.GetField(type, property.Name);
                    if (field == null) {
                        Errors.Add($"Ignoring unknown field {property.Name} on {type.Name}");
                        continue;
                    }
                    field.SetValue(Entity, property.Value);
                    shared.Add(field);
                }
            } catch {
                foreach (string error in Errors) {
                    onError?.Invoke(error);
                }
                throw;
            }

            ModelName = factory.lookup.GetField(type, "ModelName");
            EntityId = factory.lookup.GetField(type, "EntityId");
            EntityName = factory.lookup.GetField(type, "EntityName");
            OwnDictionaries = type.GetFields()
                .Where(field => !shared.Contains(field) && field.GetValue(Entity) is IDictionary)
                .ToArray();
        }
    }
}
