using System.CodeDom.Compiler;
using NJsonSchema;

namespace Bonsai.Sgen.CodeGeneration
{
    internal class CSharpJsonSerializerTemplate : CSharpSerializerTemplate
    {
        public CSharpJsonSerializerTemplate(
            IEnumerable<CSharpClassCodeArtifact> modelTypes,
            CodeDomProvider provider,
            CodeGeneratorOptions options,
            CSharpCodeDomGeneratorSettings settings)
            : base(modelTypes, provider, options, settings)
        {
        }

        public override string TypeName => "SerializeToJson";

        public override string BaseTypeName => "Bonsai.Sgen.Runtime.Json.JsonSerializerBase";

        public override string Summary => "Represents an operator that serializes a sequence of data model objects into JSON strings.";
    }

    internal class CSharpJsonDeserializerTemplate : CSharpDeserializerTemplate
    {
        public CSharpJsonDeserializerTemplate(
            JsonSchema schema,
            IEnumerable<CSharpClassCodeArtifact> modelTypes,
            CodeDomProvider provider,
            CodeGeneratorOptions options,
            CSharpCodeDomGeneratorSettings settings)
            : base(schema, modelTypes, provider, options, settings)
        {
        }

        public override string TypeName => "DeserializeFromJson";

        public override string BaseTypeName => "Bonsai.Sgen.Runtime.Json.JsonDeserializerBase";

        public override string Summary => "Represents an operator that deserializes a sequence of JSON strings into data model objects.";
    }
}
