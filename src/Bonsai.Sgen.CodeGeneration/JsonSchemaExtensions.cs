using System.Collections;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using NJsonSchema;
using NJsonSchema.CodeGeneration.CSharp;
using NJsonSchema.References;
using NJsonSchema.Visitors;

namespace Bonsai.Sgen.CodeGeneration
{
    internal static class JsonSchemaExtensions
    {
        public const string TypeNameAnnotation = "x-sgen-typename";
        public const string PropertyNamesSchema = "PropertyNamesSchema";
        const string ConstKeyword = "const";
        public const string UnionAdapterTag = "UnionAdapterTag";
        public const string UnionAdapterValueProperty = "Value";

        public static bool TryGetExternalTypeName(this JsonSchema schema, out string typeName)
        {
            if (schema.ExtensionData?.TryGetValue(TypeNameAnnotation, out object? value) is true &&
                value is string annotationValue)
            {
                typeName = annotationValue;
                return true;
            }

            typeName = string.Empty;
            return false;
        }

        public static Func<JsonSchema, JsonReferenceResolver> CreateJsonReferenceResolverFactory()
        {
            return CreateJsonReferenceResolverFactory(schema => new DefinitionReferenceResolver(
                new JsonSchemaAppender(schema, new DefaultTypeNameGenerator())));
        }

        public static Func<JsonSchema, JsonReferenceResolver> CreateJsonReferenceResolverFactory(
            Func<JsonSchema, JsonReferenceResolver> referenceResolverFactory)
        {
            return schema =>
            {
                DefinitionSchemaVisitor.ResolveDefinitionSchemas(schema, new DefaultContractResolver(), "#");
                return referenceResolverFactory(schema);
            };
        }

        public static JsonSchema WithCompatibleDefinitions(this JsonSchema schema, ITypeNameGenerator typeNameGenerator)
        {
            var schemaAppender = new JsonSchemaAppender(schema, typeNameGenerator);
            var referenceResolver = new JsonReferenceResolver(schemaAppender);
            var definitionVisitor = new DefinitionSchemaVisitor(schema, referenceResolver);
            definitionVisitor.Visit(schema);
            return schema;
        }

        public static JsonSchema WithResolvedAnyOfNullableProperty(this JsonSchema schema)
        {
            var anyOfNullablePropertyVisitor = new AnyOfNullablePropertySchemaVisitor();
            anyOfNullablePropertyVisitor.Visit(schema);
            return schema;
        }

        public static bool TryGetUnionAdapterTag(this JsonSchema schema, out string tag)
        {
            if (schema.ExtensionData?.TryGetValue(UnionAdapterTag, out object? value) is true &&
                value is DiscriminatorTag discriminatorTag)
            {
                tag = discriminatorTag.Value;
                return true;
            }

            tag = string.Empty;
            return false;
        }

        record DiscriminatorTag(string Value);

        public static JsonSchema WithResolvedDiscriminatorInheritance(this JsonSchema schema, CSharpGeneratorSettings settings)
        {
            var discriminatorVisitor = new DiscriminatorSchemaVisitor(schema, settings);
            var derivedDiscriminatorVisitor = new DerivedDiscriminatorSchemaVisitor();
            discriminatorVisitor.Visit(schema);
            derivedDiscriminatorVisitor.Visit(schema);
            return schema;
        }

        class DefinitionReferenceResolver(JsonSchemaAppender schemaAppender) : JsonReferenceResolver(schemaAppender)
        {
            public override async Task<IJsonReference> ResolveFileReferenceAsync(string filePath, CancellationToken cancellationToken = default)
            {
                return await JsonSchema.FromFileAsync(filePath, ResolveDefinitionSchemas, cancellationToken);
            }

            public override async Task<IJsonReference> ResolveUrlReferenceAsync(string url, CancellationToken cancellationToken = default)
            {
                return await JsonSchema.FromUrlAsync(url, ResolveDefinitionSchemas, cancellationToken);
            }

            private JsonReferenceResolver ResolveDefinitionSchemas(JsonSchema schema)
            {
                DefinitionSchemaVisitor.ResolveDefinitionSchemas(schema, new DefaultContractResolver(), "#");
                return this;
            }
        }

        class DiscriminatorSchemaVisitor : JsonSchemaVisitorBase
        {
            readonly Dictionary<JsonSchema, string> definitionTypeNameLookup = new();

            public DiscriminatorSchemaVisitor(JsonSchema rootObject, CSharpGeneratorSettings settings)
            {
                RootObject = rootObject;
                Settings = settings;
                VisitDefinitions(rootObject);
            }

            public JsonSchema RootObject { get; }

            public CSharpGeneratorSettings Settings { get; }

            private bool IsExternal(JsonSchema schema)
            {
                return schema.TryGetExternalTypeName(out var typeName) &&
                    !CSharpTypeNameGenerator.NamespaceEquals(typeName, Settings.Namespace);
            }

            private void ResolveUnionInheritance(JsonSchema baseSchema, string baseTypeNameHint)
            {
                if (IsExternal(baseSchema))
                {
                    foreach (var derivedSchema in baseSchema.OneOf)
                    {
                        if (derivedSchema.IsNullable(SchemaType.JsonSchema))
                            continue;

                        var actualSchema = derivedSchema.ActualSchema;
                        if (!actualSchema.AllOf.Any(schema => schema.Reference == baseSchema))
                        {
                            actualSchema.AllOf.Add(new JsonSchema { Reference = baseSchema });
                        }
                    }
                    return;
                }

                baseSchema.IsAbstract = true;
                ResolveCommonBaseInheritance(baseSchema);
                var baseTypeName = Settings.TypeNameGenerator.Generate(baseSchema, baseTypeNameHint, Array.Empty<string>());
                foreach (var derivedSchema in baseSchema.OneOf)
                {
                    if (derivedSchema.IsNullable(SchemaType.JsonSchema))
                        continue;

                    var memberSchema = derivedSchema.ActualSchema;
                    if (!IsExternal(memberSchema) && memberSchema.InheritedSchema == null)
                    {
                        memberSchema.AllOf.Add(new JsonSchema { Reference = baseSchema });
                    }
                }

                foreach (var derivedSchema in baseSchema.OneOf.ToList())
                {
                    if (derivedSchema.IsNullable(SchemaType.JsonSchema))
                        continue;

                    var memberSchema = derivedSchema.ActualSchema;
                    if (memberSchema.AllInheritedSchemas.Contains(baseSchema) ||
                        memberSchema.TryGetUnionAdapterTag(out _))
                        continue;

                    if (memberSchema.DiscriminatorObject != null)
                    {
                        definitionTypeNameLookup.TryGetValue(memberSchema, out var memberTypeName);
                        throw new InvalidOperationException(
                            $"The discriminated union '{baseTypeName}' has a member '{memberTypeName}' which is " +
                            "itself a discriminated union. Declare a single union listing every member directly.");
                    }

                    var adapterSchema = CreateUnionAdapter(baseSchema, baseTypeName, memberSchema);
                    ReplaceUnionMember(baseSchema.OneOf, derivedSchema, adapterSchema);
                    if (baseSchema.DiscriminatorObject is OpenApiDiscriminator discriminator)
                    {
                        foreach (var mapping in discriminator.Mapping.ToList())
                        {
                            if (mapping.Value.ActualSchema == memberSchema)
                                discriminator.Mapping[mapping.Key] = new JsonSchema { Reference = adapterSchema };
                        }
                    }
                }
            }

            private void ResolveCommonBaseInheritance(JsonSchema baseSchema)
            {
                var memberSchemas = baseSchema.OneOf
                    .Where(derivedSchema => !derivedSchema.IsNullable(SchemaType.JsonSchema))
                    .Select(derivedSchema => derivedSchema.ActualSchema)
                    .ToList();
                var commonBaseSchema = memberSchemas.FirstOrDefault()?.InheritedSchema?.ActualSchema;
                if (commonBaseSchema == null ||
                    commonBaseSchema == baseSchema ||
                    commonBaseSchema.DiscriminatorObject != null ||
                    memberSchemas.Any(memberSchema =>
                        IsExternal(memberSchema) ||
                        memberSchema.InheritedSchema?.ActualSchema != commonBaseSchema))
                    return;

                var unionBaseSchema = baseSchema.InheritedSchema?.ActualSchema;
                if (unionBaseSchema != null && unionBaseSchema != commonBaseSchema)
                    return;

                if (unionBaseSchema == null)
                {
                    baseSchema.AllOf.Add(new JsonSchema { Reference = commonBaseSchema });
                }

                foreach (var memberSchema in memberSchemas)
                {
                    var inheritedSchema = memberSchema.AllOf.First(schema => schema.ActualSchema == commonBaseSchema);
                    memberSchema.AllOf.Remove(inheritedSchema);
                    memberSchema.AllOf.Add(new JsonSchema { Reference = baseSchema });
                }
            }

            private JsonSchema CreateUnionAdapter(JsonSchema baseSchema, string baseTypeName, JsonSchema memberSchema)
            {
                var tag = baseSchema.DiscriminatorObject?.Mapping
                    .FirstOrDefault(mapping => mapping.Value.ActualSchema == memberSchema).Key;
                if (string.IsNullOrEmpty(tag))
                {
                    throw new InvalidOperationException(
                        $"The discriminated union '{baseTypeName}' has a member with no discriminator mapping.");
                }

                var adapterTypeName = baseTypeName + CSharpNamingConvention.Instance.Apply(tag);
                var clashesWithDefinition = RootObject.Definitions.Any(definition =>
                    definition.Key == adapterTypeName ||
                    definition.Value.TryGetExternalTypeName(out var typeName) &&
                    CSharpTypeNameGenerator.NamespaceEquals(typeName, Settings.Namespace) &&
                    CSharpTypeNameGenerator.GetTypeNameWithoutNamespace(typeName) == adapterTypeName);
                if (clashesWithDefinition)
                {
                    throw new InvalidOperationException(
                        $"The adapter type '{adapterTypeName}' for the member '{tag}' of the discriminated union " +
                        $"'{baseTypeName}' clashes with an existing type. Rename the discriminator value to resolve it.");
                }

                var discriminatorName = baseSchema.DiscriminatorObject!.PropertyName;
                if (memberSchema.ActualProperties.TryGetValue(discriminatorName, out var discriminatorProperty) &&
                    !IsConstant(discriminatorProperty))
                {
                    throw new InvalidOperationException(
                        $"The member '{tag}' of the discriminated union '{baseTypeName}' has a property " +
                        $"'{discriminatorName}' that clashes with the discriminator. Declare the property as a " +
                        "constant or rename it to resolve it.");
                }

                var adapterSchema = new JsonSchema { Type = JsonObjectType.Object };
                adapterSchema.AllOf.Add(new JsonSchema { Reference = baseSchema });
                adapterSchema.Properties.Add(UnionAdapterValueProperty, new JsonSchemaProperty { Reference = memberSchema });
                adapterSchema.ExtensionData = new Dictionary<string, object>
                {
                    [TypeNameAnnotation] = $"{Settings.Namespace}.{adapterTypeName}",
                    [UnionAdapterTag] = new DiscriminatorTag(tag)
                };
                RootObject.Definitions.Add(adapterTypeName, adapterSchema);
                return adapterSchema;
            }

            private static bool IsConstant(JsonSchema schema)
            {
                var actualSchema = schema.ActualSchema;
                return actualSchema.ExtensionData?.ContainsKey(ConstKeyword) is true || actualSchema.Enumeration.Count == 1;
            }

            private static void ReplaceUnionMember(ICollection<JsonSchema> members, JsonSchema member, JsonSchema adapterSchema)
            {
                if (member.HasReference)
                {
                    member.Reference = adapterSchema;
                    return;
                }

                var index = members.ToList().IndexOf(member);
                var replacement = members.ToList();
                replacement[index] = new JsonSchema { Reference = adapterSchema };
                members.Clear();
                foreach (var schema in replacement)
                {
                    members.Add(schema);
                }
            }

            protected override JsonSchema VisitSchema(JsonSchema schema, string path, string? typeNameHint)
            {
                var actualSchema = schema.ActualSchema;
                if (actualSchema.DiscriminatorObject != null)
                {
                    var isDefinition = definitionTypeNameLookup.TryGetValue(actualSchema, out _);
                    if (schema is JsonSchemaProperty || schema.ParentSchema?.Item == schema || isDefinition)
                    {
                        var discriminatorSchema = isDefinition ? actualSchema : null;
                        if (string.IsNullOrEmpty(typeNameHint))
                        {
                            typeNameHint = "Anonymous";
                        }

                        if (discriminatorSchema == null && !RootObject.Definitions.TryGetValue(typeNameHint, out discriminatorSchema))
                        {
                            discriminatorSchema = new JsonSchema();
                            discriminatorSchema.DiscriminatorObject = actualSchema.DiscriminatorObject;
                            if (actualSchema.ExtensionData?.Count > 0)
                            {
                                discriminatorSchema.ExtensionData = new Dictionary<string, object>(actualSchema.ExtensionData);
                            }
                            foreach (var derivedSchema in actualSchema.OneOf)
                            {
                                if (!derivedSchema.IsNullable(SchemaType.JsonSchema))
                                    discriminatorSchema.OneOf.Add(derivedSchema);
                            }
                            RootObject.Definitions.Add(typeNameHint, discriminatorSchema);
                        }

                        if (!isDefinition)
                        {
                            actualSchema.DiscriminatorObject = null;
                            actualSchema.IsAbstract = false;
                            foreach (var derivedSchema in actualSchema.OneOf.ToList())
                            {
                                if (!derivedSchema.IsNullable(SchemaType.JsonSchema))
                                    actualSchema.OneOf.Remove(derivedSchema);
                            }
                            actualSchema.OneOf.Add(new JsonSchema { Reference = discriminatorSchema });
                        }

                        if (discriminatorSchema.OneOf.Count > 0)
                        {
                            var baseTypeNameHint = definitionTypeNameLookup.TryGetValue(discriminatorSchema, out var definitionName)
                                ? definitionName
                                : typeNameHint;
                            ResolveUnionInheritance(discriminatorSchema, baseTypeNameHint);
                        }
                    }
                }

                return schema;
            }

            private void VisitDefinitions(JsonSchema schema)
            {
                if (schema == null ||
                    schema.Reference != null)
                {
                    return;
                }

                if (schema.DiscriminatorObject != null &&
                    schema.OneOf.Count(derivedSchema => !derivedSchema.IsNullable(SchemaType.JsonSchema)) == 1)
                {
                    schema.Type = JsonObjectType.Object;
                }

                VisitDefinitions(schema.Item);
                VisitDefinitions(schema.AdditionalItemsSchema);
                VisitDefinitions(schema.AdditionalPropertiesSchema);
                VisitDefinitions(schema.Items);
                VisitDefinitions(schema.AllOf);
                VisitDefinitions(schema.AnyOf);
                VisitDefinitions(schema.OneOf);
                VisitDefinitions(schema.Not);
                VisitDefinitions(schema.DictionaryKey);
                VisitDefinitions(schema.Properties);
                VisitDefinitions(schema.PatternProperties);
                if (schema.Definitions.Count > 0)
                {
                    foreach (var definition in schema.Definitions)
                    {
                        definitionTypeNameLookup[definition.Value] = definition.Key;
                        VisitDefinitions(definition.Value);
                    }
                }
            }

            private void VisitDefinitions(ICollection<JsonSchema> collection)
            {
                if (collection.Count > 0)
                {
                    foreach (var schema in collection)
                    {
                        VisitDefinitions(schema);
                    }
                }
            }

            private void VisitDefinitions(IDictionary<string, JsonSchemaProperty> dictionary)
            {
                if (dictionary.Count > 0)
                {
                    foreach (var schema in dictionary.Values)
                    {
                        VisitDefinitions(schema);
                    }
                }
            }
        }

        class DerivedDiscriminatorSchemaVisitor : JsonSchemaVisitorBase
        {
            protected override JsonSchema VisitSchema(JsonSchema schema, string path, string typeNameHint)
            {
                foreach (var baseSchema in schema.AllInheritedSchemas)
                {
                    var discriminatorSchema = baseSchema.DiscriminatorObject;
                    if (discriminatorSchema != null)
                    {
                        schema.Properties.Remove(discriminatorSchema.PropertyName);
                    }
                }

                return schema;
            }
        }

        class AnyOfNullablePropertySchemaVisitor : JsonSchemaVisitorBase
        {
            protected override JsonSchema VisitSchema(JsonSchema schema, string path, string typeNameHint)
            {
                if (schema.OneOf.Count == 0 && schema.AnyOf.Count >= 2)
                {
                    var nullableCount = schema.AnyOf.Count(anyOf => anyOf.IsNullable(SchemaType.JsonSchema));
                    if (schema.AnyOf.Count == 2 && nullableCount == 1 || schema.AnyOf.All(IsScalar))
                    {
                        foreach (var anyOf in schema.AnyOf)
                        {
                            schema.OneOf.Add(anyOf);
                        }
                        schema.AnyOf.Clear();
                    }
                }

                return schema;
            }

            static bool IsScalar(JsonSchema schema)
            {
                var type = schema.ActualSchema.Type;
                return type != JsonObjectType.None &&
                    !type.HasFlag(JsonObjectType.Object) &&
                    !type.HasFlag(JsonObjectType.Array);
            }
        }

        class DefinitionSchemaVisitor : JsonSchemaVisitorBase
        {
            const string DefsExtension = "$defs";
            const string ReferenceKeyword = "$ref";
            const string PropertyNamesExtension = "propertyNames";
            const string PrefixItemsExtension = "prefixItems";

            public DefinitionSchemaVisitor(object rootObject, JsonReferenceResolver referenceResolver)
            {
                RootObject = rootObject;
                ReferenceResolver = referenceResolver;
                ContractResolver = new DefaultContractResolver();
            }

            public object RootObject { get; }

            public JsonReferenceResolver ReferenceResolver { get; }

            public IContractResolver ContractResolver { get; }

            protected override IJsonReference VisitJsonReference(IJsonReference reference, string path, string typeNameHint)
            {
                if (reference.ReferencePath != null && reference.Reference == null)
                {
                    reference.Reference = ReferenceResolver.ResolveReferenceAsync(
                        RootObject,
                        reference.ReferencePath,
                        reference.GetType(),
                        ContractResolver).Result;
                }

                return base.VisitJsonReference(reference, path, typeNameHint);
            }

            public static void ResolveDefinitionSchemas(JsonSchema schema, IContractResolver contractResolver, string path)
            {
                if (schema.ExtensionData?.TryGetValue(DefsExtension, out var defs) is true &&
                    defs is IDictionary<string, object> definitions)
                {
                    foreach (var entry in definitions.ToList())
                    {
                        JsonSchema definition;
                        if (entry.Value is IDictionary dictionary)
                        {
                            var settings = new JsonSerializerSettings { ContractResolver = contractResolver };
                            var json = JsonConvert.SerializeObject(dictionary, settings);
                            definition = JsonConvert.DeserializeObject<JsonSchema>(json, settings) ??
                                throw new InvalidOperationException(
                                    $"Unable to resolve definition {entry.Key} within JSON path '{path}'.");
                            definitions[entry.Key] = definition;
                        }
                        else definition = (JsonSchema)entry.Value;

                        if (schema.Definitions.TryGetValue(entry.Key, out var existing))
                        {
                            if (existing != definition)
                                throw new InvalidOperationException(
                                    $"The key '{entry.Key}' in '$defs' conflicts with an existing definition.");
                            else continue;
                        }
                        schema.Definitions.Add(entry.Key, definition);
                    }
                }
            }

            static void ResolvePrefixItems(JsonSchema schema, IContractResolver contractResolver, string path)
            {
                if (schema.ExtensionData?.TryGetValue(PrefixItemsExtension, out var value) is true &&
                    value is IEnumerable prefixItems and not string)
                {
                    var settings = new JsonSerializerSettings { ContractResolver = contractResolver };
                    foreach (var item in prefixItems)
                    {
                        var itemSchema = item as JsonSchema ??
                            JsonConvert.DeserializeObject<JsonSchema>(JsonConvert.SerializeObject(item, settings), settings) ??
                            throw new InvalidOperationException($"Unable to resolve tuple item within JSON path '{path}'.");
                        schema.Items.Add(itemSchema);
                    }

                    schema.ExtensionData.Remove(PrefixItemsExtension);
                    if (schema.Item is not null)
                    {
                        schema.AdditionalItemsSchema = schema.Item;
                        schema.Item = null;
                    }
                }
            }

            protected override JsonSchema VisitSchema(JsonSchema schema, string path, string typeNameHint)
            {
                ResolveDefinitionSchemas(schema, ContractResolver, path);
                ResolvePrefixItems(schema, ContractResolver, path);

                if (schema.IsDictionary &&
                    schema.ExtensionData?.TryGetValue(PropertyNamesExtension, out var value) is true &&
                    value is IDictionary<string, object> propertyNames &&
                    propertyNames.TryGetValue(ReferenceKeyword, out var referenceValue) &&
                    referenceValue is string referencePath)
                {
                    var reference = ReferenceResolver.ResolveReferenceAsync(
                        RootObject,
                        referencePath,
                        typeof(JsonSchema),
                        ContractResolver).Result;
                    if (reference is JsonSchema propertyNamesSchema)
                    {
                        schema.ExtensionData[PropertyNamesSchema] = propertyNamesSchema;
                    }
                }

                return schema;
            }
        }
    }
}
