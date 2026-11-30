namespace Bonsai.Sgen.Runtime
{
    /// <summary>
    /// Provides access to the value held by a generated adapter of a union member whose type
    /// does not derive from the union base type.
    /// </summary>
    public interface IUnionAdapter
    {
        /// <summary>
        /// Gets the union member value held by the adapter.
        /// </summary>
        object Value { get; }
    }

    /// <summary>
    /// Provides typed access to the value held by a generated adapter of a union member whose
    /// type does not derive from the union base type.
    /// </summary>
    /// <typeparam name="T">The type of the union member held by the adapter.</typeparam>
    public interface IUnionAdapter<out T> : IUnionAdapter
    {
        /// <summary>
        /// Gets the union member value held by the adapter.
        /// </summary>
        new T Value { get; }
    }
}
