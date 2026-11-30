using System.Reflection;
using System.Runtime.Serialization;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.TypeInspectors;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class GeneratedTypeInspector : ReflectionTypeInspector
    {
        readonly ITypeInspector innerTypeDescriptor;
        readonly bool acceptUnmappedDiscriminators;

        public GeneratedTypeInspector(ITypeInspector innerTypeDescriptor, bool acceptUnmappedDiscriminators)
        {
            this.innerTypeDescriptor = innerTypeDescriptor ?? throw new ArgumentNullException(nameof(innerTypeDescriptor));
            this.acceptUnmappedDiscriminators = acceptUnmappedDiscriminators;
        }

        public override IEnumerable<IPropertyDescriptor> GetProperties(Type type, object? container)
        {
            var discriminator = UnionTypes.GetDiscriminator(type);
            var valueType = UnionTypes.GetAdaptedType(type);
            var tag = discriminator is not null ? UnionTypes.GetTag(type) : null;
            if (discriminator is not null && valueType is not null && tag is not null)
            {
                var value = container is IUnionAdapter adapter ? adapter.Value : null;
                return GetDataMembers(valueType, value)
                    .Where(descriptor => descriptor.Name != discriminator)
                    .Select(descriptor => (IPropertyDescriptor)new UnionValuePropertyDescriptor(descriptor))
                    .Prepend(new DiscriminatorPropertyDescriptor(discriminator, tag));
            }

            var properties = GetDataMembers(type, container);
            if (discriminator is not null && (tag is not null || acceptUnmappedDiscriminators))
                return properties.Prepend(new DiscriminatorPropertyDescriptor(discriminator, tag));

            return properties;
        }

        public override string GetEnumName(Type enumType, string name)
        {
            foreach (var field in enumType.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.GetCustomAttribute<EnumMemberAttribute>()?.Value == name)
                    return field.Name;
            }

            return name;
        }

        public override string GetEnumValue(object enumValue)
        {
            var name = enumValue.ToString()!;
            var field = enumValue.GetType().GetField(name, BindingFlags.Public | BindingFlags.Static);
            return field?.GetCustomAttribute<EnumMemberAttribute>()?.Value ?? name;
        }

        IEnumerable<IPropertyDescriptor> GetDataMembers(Type type, object? container)
        {
            var properties = innerTypeDescriptor.GetProperties(type, container);
            if (!DataContractTypes.IsDataContract(type))
                return properties;

            var orderKeys = type
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .GroupBy(property => property.Name)
                .ToDictionary(group => group.Key, group => GetOrderKey(group.First()));
            return from descriptor in properties
                   let dataMember = descriptor.GetCustomAttribute<DataMemberAttribute>()
                   where dataMember is not null
                   let orderKey = orderKeys.TryGetValue(descriptor.Name, out var key) ? key : default
                   orderby orderKey.Depth, orderKey.Token
                   select dataMember.Name is null
                       ? descriptor
                       : new PropertyDescriptor(descriptor) { Name = dataMember.Name };
        }

        static (int Depth, int Token) GetOrderKey(PropertyInfo property)
        {
            return (DataContractTypes.GetInheritanceDepth(property.DeclaringType), property.MetadataToken);
        }
    }
}
