namespace Bonsai.Sgen.Runtime
{
    internal static class TupleTypes
    {
        const int RestPosition = 7;

        public static bool IsTuple(Type type)
        {
            return type.IsGenericType &&
                type.Namespace == nameof(System) &&
                type.Name.StartsWith(nameof(Tuple) + "`", StringComparison.Ordinal);
        }

        public static IReadOnlyList<Type> GetItemTypes(Type type)
        {
            var arguments = type.GetGenericArguments();
            if (arguments.Length <= RestPosition)
                return arguments;

            return arguments.Take(RestPosition).Concat(GetItemTypes(arguments[RestPosition])).ToList();
        }

        public static IReadOnlyList<object?> GetItems(object tuple)
        {
            var type = tuple.GetType();
            var arguments = type.GetGenericArguments();
            var items = new List<object?>();
            for (int i = 0; i < Math.Min(arguments.Length, RestPosition); i++)
            {
                items.Add(type.GetProperty($"Item{i + 1}")!.GetValue(tuple));
            }

            if (arguments.Length > RestPosition)
                items.AddRange(GetItems(type.GetProperty("Rest")!.GetValue(tuple)!));
            return items;
        }

        public static object Create(Type type, IReadOnlyList<object?> items)
        {
            var arguments = type.GetGenericArguments();
            var values = items.Take(Math.Min(arguments.Length, RestPosition)).ToList();
            if (arguments.Length > RestPosition)
                values.Add(Create(arguments[RestPosition], items.Skip(RestPosition).ToList()));
            return Activator.CreateInstance(type, values.ToArray())!;
        }
    }
}
