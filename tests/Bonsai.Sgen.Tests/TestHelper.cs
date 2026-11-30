using NJsonSchema;

namespace Bonsai.Sgen.Tests
{
    static class TestHelper
    {
        public static string GenerateFile(JsonSchema schema, string codeNamespace = nameof(TestHelper))
        {
            return CSharpCodeGenerator.GenerateFile(
                schema,
                codeNamespace,
                SerializerLibraries.NewtonsoftJson | SerializerLibraries.YamlDotNet);
        }

        public static string GenerateFile(JsonSchema schema, SerializerLibraries serializerLibraries)
        {
            return CSharpCodeGenerator.GenerateFile(schema, nameof(TestHelper), serializerLibraries);
        }
    }
}
