using System.CodeDom.Compiler;
using NJsonSchema;

namespace Bonsai.Sgen.CodeGeneration
{
    internal class CSharpYamlSerializerTemplate : CSharpSerializerTemplate
    {
        public CSharpYamlSerializerTemplate(
            IEnumerable<CSharpClassCodeArtifact> modelTypes,
            CodeDomProvider provider,
            CodeGeneratorOptions options,
            CSharpCodeDomGeneratorSettings settings)
            : base(modelTypes, provider, options, settings)
        {
        }

        public override string TypeName => "SerializeToYaml";

        public override string BaseTypeName => "Bonsai.Sgen.Runtime.Yaml.YamlSerializerBase";

        public override string Summary => "Represents an operator that serializes a sequence of data model objects into YAML strings.";
    }

    internal class CSharpYamlDeserializerTemplate : CSharpDeserializerTemplate
    {
        public CSharpYamlDeserializerTemplate(
            JsonSchema schema,
            IEnumerable<CSharpClassCodeArtifact> modelTypes,
            CodeDomProvider provider,
            CodeGeneratorOptions options,
            CSharpCodeDomGeneratorSettings settings)
            : base(schema, modelTypes, provider, options, settings)
        {
        }

        public override string TypeName => "DeserializeFromYaml";

        public override string BaseTypeName => "Bonsai.Sgen.Runtime.Yaml.YamlDeserializerBase";

        public override string Summary => "Represents an operator that deserializes a sequence of YAML strings into data model objects.";
    }
}
