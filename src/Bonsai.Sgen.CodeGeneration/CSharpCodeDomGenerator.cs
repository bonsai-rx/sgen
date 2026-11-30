using System.CodeDom.Compiler;
using Microsoft.CSharp;
using NJsonSchema;
using NJsonSchema.CodeGeneration;
using NJsonSchema.CodeGeneration.CSharp;
using NJsonSchema.CodeGeneration.CSharp.Models;

namespace Bonsai.Sgen.CodeGeneration
{
    internal class CSharpCodeDomGenerator : CSharpGenerator
    {
        private readonly CSharpTypeResolver _resolver;
        private readonly CodeDomProvider _provider;
        private readonly CodeGeneratorOptions _options;

        public CSharpCodeDomGenerator(object rootObject)
            : this(rootObject, new CSharpCodeDomGeneratorSettings())
        {
        }

        public CSharpCodeDomGenerator(object rootObject, CSharpCodeDomGeneratorSettings settings)
            : this(rootObject, settings, new CSharpTypeResolver(settings))
        {
        }

        public CSharpCodeDomGenerator(object rootObject, CSharpCodeDomGeneratorSettings settings, CSharpTypeResolver resolver)
            : base(rootObject, settings, resolver)
        {
            _resolver = resolver;
            _provider = new CSharpCodeProvider();
            _options = new CodeGeneratorOptions { BracingStyle = "C" };
            Settings = settings;
            if (rootObject is JsonSchema schema && settings.TypeNameGenerator is CSharpTypeNameGenerator typeNameGenerator)
                typeNameGenerator.ReserveAnnotatedTypeNames(schema);
        }

        public CSharpTypeResolver Resolver => _resolver;

        public new CSharpCodeDomGeneratorSettings Settings { get; }

        protected override CodeArtifact GenerateType(JsonSchema schema, string typeNameHint)
        {
            if (schema.TryGetExternalTypeName(out var typeName) && !CSharpTypeNameGenerator.NamespaceEquals(typeName, Settings.Namespace))
                return new CodeArtifact(typeNameHint, default, default, default, string.Empty);

            typeName = _resolver.GetOrGenerateTypeName(schema, typeNameHint);
            if (schema.IsEnumeration)
            {
                return GenerateEnum(schema, typeName);
            }
            else
            {
                return GenerateClass(schema, typeName);
            };
        }

        private CodeArtifact GenerateClass(JsonSchema schema, string typeName)
        {
            var model = new CSharpClassTemplateModel(typeName, Settings, _resolver, schema, RootObject);
            CSharpCodeDomTemplate template = schema.TryGetUnionAdapterTag(out _)
                ? new CSharpUnionAdapterTemplate(model, _provider, _options, Settings)
                : new CSharpClassTemplate(model, _provider, _options, Settings);
            return new CSharpClassCodeArtifact(model, template);
        }

        private CodeArtifact GenerateClass(CSharpCodeDomTemplate template)
        {
            return new CodeArtifact(template.TypeName, CodeArtifactType.Class, CodeArtifactLanguage.CSharp, CodeArtifactCategory.Contract, template);
        }

        private CodeArtifact GenerateEnum(JsonSchema schema, string typeName)
        {
            var model = new EnumTemplateModel(typeName, schema, Settings);
            var template = new CSharpEnumTemplate(model, _provider, _options, Settings);
            return new CodeArtifact(typeName, CodeArtifactType.Enum, CodeArtifactLanguage.CSharp, CodeArtifactCategory.Contract, template);
        }

        public override IEnumerable<CodeArtifact> GenerateTypes()
        {
            if (RootObject is JsonSchema jsonSchema)
                _resolver.RegisterSchemaDefinitions(jsonSchema.Definitions);

            var types = base.GenerateTypes();
            var extraTypes = new List<CodeArtifact>();

            var schema = (JsonSchema)RootObject;
            var classTypes = (from type in types
                              let classType = type as CSharpClassCodeArtifact
                              where classType != null
                              select classType).ToList();
            var discriminatorTypes = classTypes.Where(modelType => modelType.Model.Schema.DiscriminatorObject != null).ToList();
            var serializableTypes = classTypes.Where(modelType => !modelType.Model.Schema.TryGetUnionAdapterTag(out _)).ToList();
            foreach (var type in discriminatorTypes)
            {
                var matchTemplate = new CSharpTypeMatchTemplate(type, _provider, _options, Settings);
                extraTypes.Add(GenerateClass(matchTemplate));
            }
            if (Settings.SerializerLibraries.HasFlag(SerializerLibraries.NewtonsoftJson) && serializableTypes.Count > 0)
            {
                var serializer = new CSharpJsonSerializerTemplate(serializableTypes, _provider, _options, Settings);
                var deserializer = new CSharpJsonDeserializerTemplate(schema, serializableTypes, _provider, _options, Settings);
                extraTypes.Add(GenerateClass(serializer));
                extraTypes.Add(GenerateClass(deserializer));
            }
            if (Settings.SerializerLibraries.HasFlag(SerializerLibraries.YamlDotNet) && serializableTypes.Count > 0)
            {
                var serializer = new CSharpYamlSerializerTemplate(serializableTypes, _provider, _options, Settings);
                var deserializer = new CSharpYamlDeserializerTemplate(schema, serializableTypes, _provider, _options, Settings);
                extraTypes.Add(GenerateClass(serializer));
                extraTypes.Add(GenerateClass(deserializer));
            }

            return types
                .Where(type => type.Type != CodeArtifactType.Undefined)
                .Concat(extraTypes);
        }
    }
}
