using System.ComponentModel;
using System.Linq.Expressions;
using System.Reactive.Linq;
using Bonsai.Expressions;
using Newtonsoft.Json;

namespace Bonsai.Sgen.Runtime.Json
{
    /// <summary>
    /// Provides an abstract base class for operators that deserialize a sequence of JSON strings
    /// into data model objects.
    /// </summary>
    [DefaultProperty(nameof(Type))]
    [WorkflowElementCategory(ElementCategory.Transform)]
    [Description("Deserializes a sequence of JSON strings into data model objects.")]
    public abstract class JsonDeserializerBase : SingleArgumentExpressionBuilder
    {
        /// <summary>
        /// Gets or sets the type of the data model objects into which JSON strings are deserialized.
        /// </summary>
        [Description("The type of the data model objects into which JSON strings are deserialized.")]
        public TypeMapping? Type { get; set; }

        /// <inheritdoc/>
        public override Expression Build(IEnumerable<Expression> arguments)
        {
            var typeMapping = Type ?? throw new InvalidOperationException("No data model type is selected.");
            var returnType = typeMapping.GetType().GetGenericArguments()[0];
            return Expression.Call(typeof(JsonDeserializerBase), nameof(Process), [returnType], arguments.Single());
        }

        static IObservable<T> Process<T>(IObservable<string> source)
        {
            var settings = new JsonSerializerSettings { ContractResolver = new GeneratedTypeContractResolver() };
            return source.Select(value => JsonConvert.DeserializeObject<T>(value, settings)!);
        }
    }
}
