using System.ComponentModel;
using System.Linq.Expressions;
using System.Reactive.Linq;
using Bonsai.Expressions;
using YamlDotNet.Core;

namespace Bonsai.Sgen.Runtime.Yaml
{
    /// <summary>
    /// Provides an abstract base class for operators that deserialize a sequence of YAML strings
    /// into data model objects.
    /// </summary>
    [DefaultProperty(nameof(Type))]
    [WorkflowElementCategory(ElementCategory.Transform)]
    [Description("Deserializes a sequence of YAML strings into data model objects.")]
    public abstract class YamlDeserializerBase : SingleArgumentExpressionBuilder
    {
        /// <summary>
        /// Gets or sets the type of the data model objects into which YAML strings are deserialized.
        /// </summary>
        [Description("The type of the data model objects into which YAML strings are deserialized.")]
        public TypeMapping? Type { get; set; }

        /// <inheritdoc/>
        public override Expression Build(IEnumerable<Expression> arguments)
        {
            var typeMapping = Type ?? throw new InvalidOperationException("No data model type is selected.");
            var returnType = typeMapping.GetType().GetGenericArguments()[0];
            return Expression.Call(typeof(YamlDeserializerBase), nameof(Process), [returnType], arguments.Single());
        }

        static IObservable<T> Process<T>(IObservable<string> source)
        {
            return Observable.Defer(() =>
            {
                var deserializer = new YamlDotNet.Serialization.DeserializerBuilder().WithGeneratedTypes().Build();
                return source.Select(value =>
                {
                    var parser = new MergingParser(new Parser(new StringReader(value)));
                    return deserializer.Deserialize<T>(parser);
                });
            });
        }
    }
}
