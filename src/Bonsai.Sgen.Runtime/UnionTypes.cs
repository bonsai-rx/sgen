using System.Reflection;

namespace Bonsai.Sgen.Runtime
{
    internal static class UnionTypes
    {
        public static string? GetDiscriminator(Type type)
        {
            return type.GetCustomAttribute<DiscriminatedUnionAttribute>(true)?.Discriminator;
        }

        public static string? GetTag(Type type)
        {
            var members = type.GetCustomAttributes<UnionMemberAttribute>(true).ToList();
            var match = members.Find(member => member.Type == type)
                ?? members.Find(member => member.Type.IsAssignableFrom(type));
            return match?.Tag;
        }

        public static Type GetMemberType(Type baseType, string? tag)
        {
            foreach (var member in baseType.GetCustomAttributes<UnionMemberAttribute>(false))
            {
                if (member.Tag == tag)
                    return member.Type;
            }

            return baseType;
        }

        public static IDictionary<string, Type> GetMemberTypes(Type baseType)
        {
            return baseType
                .GetCustomAttributes<UnionMemberAttribute>(false)
                .ToDictionary(member => member.Tag, member => member.Type);
        }

        public static Type? GetAdaptedType(Type type)
        {
            if (!typeof(IUnionAdapter).IsAssignableFrom(type))
                return null;

            return type
                .GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IUnionAdapter<>))?
                .GetGenericArguments()[0];
        }

        public static IUnionAdapter CreateAdapter(Type adapterType, object? value)
        {
            var valueType = GetAdaptedType(adapterType)
                ?? throw new ArgumentException($"The type {adapterType} is not a union adapter.", nameof(adapterType));
            var constructor = adapterType.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                [valueType],
                null)
                ?? throw new MissingMethodException($"The union adapter {adapterType} has no constructor taking its value.");
            return (IUnionAdapter)constructor.Invoke([value]);
        }
    }
}
