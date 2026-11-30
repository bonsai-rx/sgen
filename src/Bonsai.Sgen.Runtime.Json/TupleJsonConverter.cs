using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bonsai.Sgen.Runtime.Json
{
    internal class TupleJsonConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType)
        {
            return TupleTypes.IsTuple(objectType);
        }

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {
            if (value is null)
            {
                writer.WriteNull();
                return;
            }

            var itemTypes = TupleTypes.GetItemTypes(value.GetType());
            var items = TupleTypes.GetItems(value);
            writer.WriteStartArray();
            for (int i = 0; i < items.Count; i++)
            {
                serializer.Serialize(writer, items[i], itemTypes[i]);
            }
            writer.WriteEndArray();
        }

        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null)
                return null;

            var array = JArray.Load(reader);
            var itemTypes = TupleTypes.GetItemTypes(objectType);
            if (array.Count != itemTypes.Count)
                throw new JsonSerializationException($"Expected an array of {itemTypes.Count} items for {objectType}, but found {array.Count}.");

            var items = new object?[itemTypes.Count];
            for (int i = 0; i < items.Length; i++)
            {
                items[i] = array[i].ToObject(itemTypes[i], serializer);
            }
            return TupleTypes.Create(objectType, items);
        }
    }
}
