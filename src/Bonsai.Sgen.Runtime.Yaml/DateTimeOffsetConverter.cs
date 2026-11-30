using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class DateTimeOffsetConverter : IYamlTypeConverter
    {
        static readonly TagName NullTag = new("tag:yaml.org,2002:null");

        public bool Accepts(Type type)
        {
            return type == typeof(DateTimeOffset) || type == typeof(DateTimeOffset?);
        }

        public object? ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            var scalar = parser.Consume<Scalar>();
            if (type == typeof(DateTimeOffset?) && scalar.Style == ScalarStyle.Plain &&
                scalar.Value is "" or "~" or "null" or "Null" or "NULL")
                return null;

            return DateTimeOffset.Parse(scalar.Value, CultureInfo.InvariantCulture);
        }

        public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer)
        {
            if (value is DateTimeOffset dateTime)
                emitter.Emit(new Scalar(dateTime.ToString("o", CultureInfo.InvariantCulture)));
            else
                emitter.Emit(new Scalar(AnchorName.Empty, NullTag, string.Empty, ScalarStyle.Plain, true, false));
        }
    }
}
