using NJsonSchema;

namespace Bonsai.Sgen.CodeGeneration
{
    /// <summary>
    /// Provides methods for loading JSON Schema documents for code generation.
    /// </summary>
    public static class SgenSchema
    {
        /// <summary>
        /// Loads a JSON Schema document from a file or a URL.
        /// </summary>
        /// <param name="path">The path or URL of the schema document.</param>
        /// <param name="cancellationToken">
        /// The token to monitor for cancellation requests. The default value is <see cref="CancellationToken.None"/>.
        /// </param>
        /// <returns>
        /// A task that represents the asynchronous load operation. The value of the task is the loaded schema.
        /// </returns>
        public static Task<JsonSchema> LoadAsync(string path, CancellationToken cancellationToken = default)
        {
            var referenceResolverFactory = JsonSchemaExtensions.CreateJsonReferenceResolverFactory();
            return IsUrl(path)
                ? JsonSchema.FromUrlAsync(path, referenceResolverFactory, cancellationToken)
                : JsonSchema.FromFileAsync(Path.GetFullPath(path), referenceResolverFactory, cancellationToken);
        }

        /// <summary>
        /// Loads a JSON Schema document from a stream.
        /// </summary>
        /// <param name="stream">The stream containing the schema document.</param>
        /// <param name="cancellationToken">
        /// The token to monitor for cancellation requests. The default value is <see cref="CancellationToken.None"/>.
        /// </param>
        /// <returns>
        /// A task that represents the asynchronous load operation. The value of the task is the loaded schema.
        /// </returns>
        public static Task<JsonSchema> LoadAsync(Stream stream, CancellationToken cancellationToken = default)
        {
            var referenceResolverFactory = JsonSchemaExtensions.CreateJsonReferenceResolverFactory();
            return JsonSchema.FromJsonAsync(stream, documentPath: null, referenceResolverFactory, cancellationToken);
        }

        /// <summary>
        /// Parses a JSON Schema document from a string.
        /// </summary>
        /// <param name="json">The text of the schema document.</param>
        /// <param name="cancellationToken">
        /// The token to monitor for cancellation requests. The default value is <see cref="CancellationToken.None"/>.
        /// </param>
        /// <returns>
        /// A task that represents the asynchronous parse operation. The value of the task is the parsed schema.
        /// </returns>
        public static Task<JsonSchema> ParseAsync(string json, CancellationToken cancellationToken = default)
        {
            var referenceResolverFactory = JsonSchemaExtensions.CreateJsonReferenceResolverFactory();
            return JsonSchema.FromJsonAsync(json, documentPath: null, referenceResolverFactory, cancellationToken);
        }

        static bool IsUrl(string path)
        {
            return Uri.TryCreate(path, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }
    }
}
