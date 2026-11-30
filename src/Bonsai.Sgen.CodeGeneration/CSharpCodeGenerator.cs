using NJsonSchema;

namespace Bonsai.Sgen.CodeGeneration
{
    /// <summary>
    /// Provides methods for generating C# serialization classes from JSON Schema documents.
    /// </summary>
    public static class CSharpCodeGenerator
    {
        /// <summary>
        /// Converts a name, such as the name of a schema file, into a valid namespace for generated code.
        /// </summary>
        /// <param name="name">The name to convert, with parts separated by periods.</param>
        /// <returns>The namespace, with each part converted to a valid PascalCase identifier.</returns>
        public static string GenerateNamespace(string name)
        {
            var settings = new CSharpCodeDomGeneratorSettings();
            var nameGenerator = (CSharpTypeNameGenerator)settings.TypeNameGenerator;
            return nameGenerator.GenerateNamespace(new JsonSchema(), name);
        }

        /// <summary>
        /// Generates the C# serialization classes described by a JSON Schema document.
        /// </summary>
        /// <param name="schema">The schema describing the types for which to generate classes.</param>
        /// <param name="codeNamespace">The namespace of the generated classes.</param>
        /// <param name="serializerLibraries">The serializer libraries for which to generate operators.</param>
        /// <param name="rootTypeName">
        /// The type name of the schema root, or <see langword="null"/> to use the title of the schema.
        /// </param>
        /// <returns>The source code of the generated classes.</returns>
        public static string GenerateFile(
            JsonSchema schema,
            string codeNamespace,
            SerializerLibraries serializerLibraries,
            string? rootTypeName = null)
        {
            var settings = new CSharpCodeDomGeneratorSettings();
            var nameGenerator = (CSharpTypeNameGenerator)settings.TypeNameGenerator;
            settings.SerializerLibraries = serializerLibraries;
            settings.Namespace = codeNamespace;
            schema = schema.WithCompatibleDefinitions(nameGenerator)
                           .WithResolvedAnyOfNullableProperty()
                           .WithResolvedDiscriminatorInheritance(settings);
            var generator = new CSharpCodeDomGenerator(schema, settings);
            if (string.IsNullOrEmpty(rootTypeName) && schema.HasTypeNameTitle)
            {
                rootTypeName = schema.Title;
            }

            return generator.GenerateFile(rootTypeName);
        }
    }
}
