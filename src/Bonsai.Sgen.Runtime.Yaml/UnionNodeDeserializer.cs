using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.BufferedDeserialization;
using YamlDotNet.Serialization.BufferedDeserialization.TypeDiscriminators;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class UnionNodeDeserializer : INodeDeserializer
    {
        readonly INodeDeserializer innerDeserializer;
        readonly ITypeDiscriminatingNodeDeserializerOptions options;
        readonly HashSet<Type> unionTypes = new();

        public UnionNodeDeserializer(INodeDeserializer innerDeserializer, ITypeDiscriminatingNodeDeserializerOptions options)
        {
            this.innerDeserializer = innerDeserializer;
            this.options = options;
        }

        public bool Deserialize(
            IParser reader,
            Type expectedType,
            Func<IParser, Type, object?> nestedObjectDeserializer,
            out object? value,
            ObjectDeserializer rootDeserializer)
        {
            if (!Attribute.IsDefined(expectedType, typeof(DiscriminatedUnionAttribute), false))
            {
                value = null;
                return false;
            }

            if (unionTypes.Add(expectedType))
            {
                var discriminator = UnionTypes.GetDiscriminator(expectedType)!;
                var memberTypes = UnionTypes.GetMemberTypes(expectedType);
                options.AddTypeDiscriminator(new KeyValueTypeDiscriminator(expectedType, discriminator, memberTypes));
            }

            return innerDeserializer.Deserialize(reader, expectedType, nestedObjectDeserializer, out value, rootDeserializer);
        }
    }
}
