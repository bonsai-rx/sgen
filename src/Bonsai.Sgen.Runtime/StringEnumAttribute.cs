namespace Bonsai.Sgen.Runtime
{
    /// <summary>
    /// Specifies that enumeration values are serialized as strings.
    /// </summary>
    [AttributeUsage(AttributeTargets.Enum | AttributeTargets.Property | AttributeTargets.Field)]
    public class StringEnumAttribute : Attribute
    {
    }
}
