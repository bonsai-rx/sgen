using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Bonsai.Sgen.Runtime.Json
{
    internal class JsonInheritanceConverter : JsonConverter
    {
        [ThreadStatic]
        static bool isReading;

        [ThreadStatic]
        static bool isWriting;

        readonly string discriminatorName;

        public JsonInheritanceConverter(string discriminatorName)
        {
            this.discriminatorName = discriminatorName;
        }

        public override bool CanWrite
        {
            get
            {
                if (isWriting)
                {
                    isWriting = false;
                    return false;
                }
                return true;
            }
        }

        public override bool CanRead
        {
            get
            {
                if (isReading)
                {
                    isReading = false;
                    return false;
                }
                return true;
            }
        }

        public override bool CanConvert(Type objectType)
        {
            return true;
        }

        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {
            if (value is null)
            {
                writer.WriteNull();
                return;
            }

            try
            {
                isWriting = true;
                var jObject = JObject.FromObject(value, serializer);
                var objectType = value.GetType();
                jObject.AddFirst(new JProperty(discriminatorName, UnionTypes.GetTag(objectType) ?? objectType.Name));
                writer.WriteToken(jObject.CreateReader());
            }
            finally
            {
                isWriting = false;
            }
        }

        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            var jObject = serializer.Deserialize<JObject>(reader);
            if (jObject is null)
                return null;

            var discriminator = jObject.GetValue(discriminatorName)?.Value<string>();
            var subtype = UnionTypes.GetMemberType(objectType, discriminator);
            if (serializer.ContractResolver.ResolveContract(subtype) is not JsonObjectContract objectContract ||
                objectContract.Properties.All(property => property.PropertyName != discriminatorName))
            {
                jObject.Remove(discriminatorName);
            }

            try
            {
                isReading = true;
                return serializer.Deserialize(jObject.CreateReader(), subtype);
            }
            finally
            {
                isReading = false;
            }
        }
    }
}
