namespace Bonsai.Sgen.Runtime
{
    /// <summary>
    /// Specifies that a type is the base type of a discriminated union, whose members are declared
    /// with <see cref="UnionMemberAttribute"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface)]
    public class DiscriminatedUnionAttribute : Attribute
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DiscriminatedUnionAttribute"/> class with
        /// the specified discriminator property name.
        /// </summary>
        /// <param name="discriminator">The name of the discriminator property.</param>
        public DiscriminatedUnionAttribute(string discriminator)
        {
            Discriminator = discriminator;
        }

        /// <summary>
        /// Gets the name of the discriminator property.
        /// </summary>
        public string Discriminator { get; }
    }
}
