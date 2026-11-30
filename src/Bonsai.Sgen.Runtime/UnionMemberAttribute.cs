namespace Bonsai.Sgen.Runtime
{
    /// <summary>
    /// Specifies the discriminator value identifying a member type of a union.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true)]
    public class UnionMemberAttribute : Attribute
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="UnionMemberAttribute"/> class with the
        /// specified discriminator value and member type.
        /// </summary>
        /// <param name="tag">The discriminator value identifying the member type.</param>
        /// <param name="type">The member type identified by the discriminator value.</param>
        public UnionMemberAttribute(string tag, Type type)
        {
            Tag = tag;
            Type = type;
        }

        /// <summary>
        /// Gets the discriminator value identifying the member type.
        /// </summary>
        public string Tag { get; }

        /// <summary>
        /// Gets the member type identified by the discriminator value.
        /// </summary>
        public Type Type { get; }
    }
}
