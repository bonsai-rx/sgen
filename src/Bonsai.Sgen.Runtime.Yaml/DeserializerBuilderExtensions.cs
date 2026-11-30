using YamlDotNet.Serialization;
using YamlDotNet.Serialization.BufferedDeserialization;
using YamlDotNet.Serialization.NodeDeserializers;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal static class DeserializerBuilderExtensions
    {
        public static DeserializerBuilder WithGeneratedTypes(this DeserializerBuilder builder)
        {
            ITypeDiscriminatingNodeDeserializerOptions? discriminators = null;
            return builder
                .WithTypeInspector(inspector => new GeneratedTypeInspector(inspector, true))
                .WithNodeDeserializer(new UnionAdapterNodeDeserializer(), syntax => syntax.Before<ObjectNodeDeserializer>())
                .WithTypeDiscriminatingNodeDeserializer(options => discriminators = options)
                .WithNodeDeserializer(
                    inner => new UnionNodeDeserializer(inner, discriminators!),
                    syntax => syntax.InsteadOf<TypeDiscriminatingNodeDeserializer>())
                .WithTypeConverter(new DateTimeOffsetConverter())
                .WithTypeConverter(new TupleYamlConverter());
        }
    }
}
