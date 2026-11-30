using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class TupleYamlConverter : IYamlTypeConverter
    {
        public bool Accepts(Type type)
        {
            return TupleTypes.IsTuple(type);
        }

        public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            var itemTypes = TupleTypes.GetItemTypes(type);
            var start = parser.Consume<SequenceStart>();
            var items = new List<object?>();
            while (!parser.TryConsume<SequenceEnd>(out _))
            {
                if (items.Count >= itemTypes.Count)
                    throw new YamlException(start.Start, start.End, $"Expected a sequence of {itemTypes.Count} items for {type}.");
                items.Add(rootDeserializer(itemTypes[items.Count]));
            }

            if (items.Count != itemTypes.Count)
                throw new YamlException(start.Start, start.End, $"Expected a sequence of {itemTypes.Count} items for {type}, but found {items.Count}.");
            return TupleTypes.Create(type, items);
        }

        public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer)
        {
            var itemTypes = TupleTypes.GetItemTypes(type);
            var items = TupleTypes.GetItems(value!);
            emitter.Emit(new SequenceStart(AnchorName.Empty, TagName.Empty, true, SequenceStyle.Any));
            for (int i = 0; i < items.Count; i++)
            {
                serializer(items[i], itemTypes[i]);
            }
            emitter.Emit(new SequenceEnd());
        }
    }
}
