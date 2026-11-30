using System.ComponentModel;
using System.Reactive.Linq;
using Newtonsoft.Json;

namespace Bonsai.Sgen.Runtime.Json
{
    /// <summary>
    /// Provides an abstract base class for operators that serialize a sequence of data model
    /// objects into JSON strings.
    /// </summary>
    [Combinator]
    [WorkflowElementCategory(ElementCategory.Transform)]
    [Description("Serializes a sequence of data model objects into JSON strings.")]
    public abstract class JsonSerializerBase
    {
        /// <summary>
        /// Gets or sets a value specifying the formatting of the output JSON strings.
        /// </summary>
        [Description("Specifies the formatting of the output JSON strings.")]
        public Formatting Formatting { get; set; }

        /// <summary>
        /// Serializes each data model object in an observable sequence into a JSON string.
        /// </summary>
        /// <typeparam name="T">The type of the data model objects in the sequence.</typeparam>
        /// <param name="source">The sequence of data model objects to serialize.</param>
        /// <returns>The sequence of JSON strings representing each data model object.</returns>
        protected IObservable<string> Process<T>(IObservable<T> source)
        {
            var formatting = Formatting;
            var settings = new JsonSerializerSettings { ContractResolver = new GeneratedTypeContractResolver() };
            return source.Select(value => JsonConvert.SerializeObject(value, formatting, settings));
        }
    }
}
