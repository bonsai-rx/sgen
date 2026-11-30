using NJsonSchema;
using NJsonSchema.CodeGeneration.CSharp;
using NJsonSchema.CodeGeneration.CSharp.Models;

namespace Bonsai.Sgen.CodeGeneration
{
    internal class CSharpClassTemplateModel : ClassTemplateModel
    {
        public CSharpClassTemplateModel(
            string typeName,
            CSharpGeneratorSettings settings,
            CSharpTypeResolver resolver,
            JsonSchema schema,
            object rootObject)
            : base(typeName, settings, resolver, schema, rootObject)
        {
            Schema = schema;
            Resolver = resolver;
            RootObject = rootObject;
        }

        public JsonSchema Schema { get; }

        public new bool IsAbstract => Schema.ActualSchema.IsAbstract;

        public CSharpTypeResolver Resolver { get; }

        public object RootObject { get; }

        public IEnumerable<UnionAdapterModel> GetUnionAdapters()
        {
            if (Schema.DiscriminatorObject == null || RootObject is not JsonSchema rootSchema)
                yield break;

            foreach (var definition in rootSchema.Definitions)
            {
                var adapterSchema = definition.Value.ActualSchema;
                if (!adapterSchema.TryGetUnionAdapterTag(out _) ||
                    adapterSchema.InheritedSchema?.ActualSchema != Schema.ActualSchema)
                    continue;

                var valueSchema = adapterSchema.Properties[JsonSchemaExtensions.UnionAdapterValueProperty];
                yield return new UnionAdapterModel(
                    Resolver.GetOrGenerateTypeName(adapterSchema, definition.Key),
                    Resolver.Resolve(valueSchema, false, JsonSchemaExtensions.UnionAdapterValueProperty));
            }
        }
    }

    internal record UnionAdapterModel(string TypeName, string ValueTypeName);
}
