using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Bonsai.Sgen.Runtime.Json
{
    internal class GeneratedTypeContractResolver : DefaultContractResolver
    {
        protected override JsonContract CreateContract(Type objectType)
        {
            var contract = base.CreateContract(objectType);
            contract.Converter ??= GetConverter(objectType);
            return contract;
        }

        protected override List<MemberInfo> GetSerializableMembers(Type objectType)
        {
            var members = base.GetSerializableMembers(objectType);
            if (!DataContractTypes.IsDataContract(objectType))
                return members;

            return members
                .OrderBy(member => DataContractTypes.GetInheritanceDepth(member.DeclaringType))
                .ThenBy(member => member.MetadataToken)
                .ToList();
        }

        protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
        {
            var property = base.CreateProperty(member, memberSerialization);
            if (DataContractTypes.IsDataContract(member.DeclaringType))
                property.ObjectCreationHandling ??= ObjectCreationHandling.Replace;
            if (member.IsDefined(typeof(StringEnumAttribute), true))
                property.Converter ??= new StringEnumConverter();
            return property;
        }

        static JsonConverter? GetConverter(Type objectType)
        {
            var type = Nullable.GetUnderlyingType(objectType) ?? objectType;
            if (TupleTypes.IsTuple(type))
                return new TupleJsonConverter();

            if (type.IsEnum)
            {
                return type.IsDefined(typeof(StringEnumAttribute), false) ? new StringEnumConverter() : null;
            }

            var discriminator = UnionTypes.GetDiscriminator(type);
            if (discriminator is null)
                return null;

            var valueType = UnionTypes.GetAdaptedType(type);
            if (valueType is not null && UnionTypes.GetTag(type) is string tag)
                return new JsonUnionAdapterConverter(valueType, discriminator, tag);

            return new JsonInheritanceConverter(discriminator);
        }
    }
}
