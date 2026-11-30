using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class UnionAdapterNodeDeserializer : INodeDeserializer
    {
        public bool Deserialize(
            IParser reader,
            Type expectedType,
            Func<IParser, Type, object?> nestedObjectDeserializer,
            out object? value,
            ObjectDeserializer rootDeserializer)
        {
            var valueType = UnionTypes.GetAdaptedType(expectedType);
            var discriminator = valueType is not null ? UnionTypes.GetDiscriminator(expectedType) : null;
            if (valueType is null || discriminator is null || !reader.Accept<MappingStart>(out _))
            {
                value = null;
                return false;
            }

            var events = new List<ParsingEvent> { reader.Consume<MappingStart>() };
            while (!reader.Accept<MappingEnd>(out _))
            {
                if (reader.Accept<Scalar>(out var key) && key.Value == discriminator)
                {
                    reader.SkipThisAndNestedEvents();
                    reader.SkipThisAndNestedEvents();
                    continue;
                }

                ReadNode(reader, events);
                ReadNode(reader, events);
            }

            events.Add(reader.Consume<MappingEnd>());
            var member = nestedObjectDeserializer(new ReplayParser(events), valueType);
            value = UnionTypes.CreateAdapter(expectedType, member);
            return true;
        }

        static void ReadNode(IParser reader, List<ParsingEvent> events)
        {
            var depth = 0;
            do
            {
                var current = reader.Consume<ParsingEvent>();
                depth += current.NestingIncrease;
                events.Add(current);
            }
            while (depth > 0);
        }
    }
}
