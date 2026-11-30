using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bonsai.Sgen.Runtime.Json
{
    internal class JsonUnionAdapterConverter : JsonConverter
    {
        readonly Type valueType;
        readonly string discriminatorName;
        readonly string discriminatorValue;

        public JsonUnionAdapterConverter(Type valueType, string discriminatorName, string discriminatorValue)
        {
            this.valueType = valueType;
            this.discriminatorName = discriminatorName;
            this.discriminatorValue = discriminatorValue;
        }

        public override bool CanConvert(Type objectType)
        {
            return true;
        }

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {
            var adapter = (IUnionAdapter)value!;
            var jObject = JObject.FromObject(adapter.Value, serializer);
            jObject.Remove(discriminatorName);
            jObject.AddFirst(new JProperty(discriminatorName, discriminatorValue));
            jObject.WriteTo(writer);
        }

        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            var jObject = JObject.Load(reader);
            jObject[discriminatorName] = discriminatorValue;
            return UnionTypes.CreateAdapter(objectType, jObject.ToObject(valueType, serializer));
        }
    }
}
