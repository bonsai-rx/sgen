using System.Runtime.Serialization;

namespace Bonsai.Sgen.Runtime
{
    internal static class DataContractTypes
    {
        public static bool IsDataContract(Type? type)
        {
            while (type is not null)
            {
                if (type.IsDefined(typeof(DataContractAttribute), false))
                    return true;

                type = type.BaseType;
            }

            return false;
        }

        public static int GetInheritanceDepth(Type? type)
        {
            var depth = 0;
            while (type?.BaseType is not null)
            {
                depth++;
                type = type.BaseType;
            }

            return depth;
        }
    }
}
