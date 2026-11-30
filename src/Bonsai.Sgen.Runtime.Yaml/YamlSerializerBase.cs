using System.ComponentModel;
using System.Reactive.Linq;
using YamlDotNet.Serialization;

namespace Bonsai.Sgen.Runtime.Yaml
{
    /// <summary>
    /// Provides an abstract base class for operators that serialize a sequence of data model
    /// objects into YAML strings.
    /// </summary>
    [Combinator]
    [WorkflowElementCategory(ElementCategory.Transform)]
    [Description("Serializes a sequence of data model objects into YAML strings.")]
    public abstract class YamlSerializerBase
    {
        /// <summary>
        /// Serializes each data model object in an observable sequence into a YAML string.
        /// </summary>
        /// <typeparam name="T">The type of the data model objects in the sequence.</typeparam>
        /// <param name="source">The sequence of data model objects to serialize.</param>
        /// <returns>The sequence of YAML strings representing each data model object.</returns>
        protected IObservable<string> Process<T>(IObservable<T> source)
        {
            return Observable.Defer(() =>
            {
                var serializer = new SerializerBuilder().WithGeneratedTypes().Build();
                return source.Select(value => serializer.Serialize(value));
            });
        }
    }
}
