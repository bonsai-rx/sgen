namespace Bonsai.Sgen.CodeGeneration
{
    /// <summary>
    /// Specifies the serializer libraries for which generated code includes operators.
    /// </summary>
    [Flags]
    public enum SerializerLibraries
    {
        /// <summary>
        /// Specifies that no serializer operators are generated.
        /// </summary>
        None = 0x0,

        /// <summary>
        /// Specifies that operators serializing to and from JSON with Newtonsoft.Json are generated.
        /// </summary>
        NewtonsoftJson = 0x1,

        /// <summary>
        /// Specifies that operators serializing to and from YAML with YamlDotNet are generated.
        /// </summary>
        YamlDotNet = 0x4
    }
}
