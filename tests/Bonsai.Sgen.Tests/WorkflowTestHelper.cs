using System.ComponentModel;
using System.Globalization;
using System.Linq.Expressions;
using System.Reactive.Linq;
using System.Xml;
using Bonsai.Expressions;

namespace Bonsai.Sgen.Tests
{
    static class WorkflowTestHelper
    {
        public static Expression Return(Type type, Expression value)
        {
            return Expression.Call(typeof(Observable), nameof(Observable.Return), [type], Expression.Convert(value, type));
        }

        public static Expression ToObservable(Type type, params Expression[] values)
        {
            var array = Expression.NewArrayInit(type, values.Select(value => Expression.Convert(value, type)));
            return Expression.Call(typeof(Observable), nameof(Observable.ToObservable), [type], array);
        }

        public static void SetTypeMapping(ExpressionBuilder builder, string typeName)
        {
            var property = TypeDescriptor.GetProperties(builder)["Type"]!;
            var context = new PropertyDescriptorContext(builder, property);
            property.SetValue(builder, property.Converter.ConvertFrom(context, CultureInfo.InvariantCulture, typeName));
        }

        public static Type GetTypeMapping(ExpressionBuilder builder)
        {
            var mapping = TypeDescriptor.GetProperties(builder)["Type"]!.GetValue(builder)!;
            return mapping.GetType().GetGenericArguments()[0];
        }

        public static IObservable<object> Select(object value, string selector)
        {
            var source = Return(value.GetType(), Expression.Constant(value));
            return BuildObservable<object>(source, new MemberSelectorBuilder { Selector = selector });
        }

        public static IObservable<TResult> BuildObservable<TResult>(Expression source, params ExpressionBuilder[] builders)
        {
            var workflow = new ExpressionBuilderGraph();
            var node = workflow.Add(new SourceExpressionBuilder(source));
            foreach (var builder in builders.Append(new WorkflowOutputBuilder()))
            {
                var successor = workflow.Add(builder);
                workflow.AddEdge(node, successor, new ExpressionBuilderArgument());
                node = successor;
            }
            return workflow.BuildObservable<TResult>();
        }

        public static string SaveWorkflow(params ExpressionBuilder[] builders)
        {
            var workflowBuilder = new WorkflowBuilder();
            foreach (var builder in builders)
            {
                workflowBuilder.Workflow.Add(builder);
            }

            using var writer = new StringWriter();
            WorkflowBuilder.Serializer.Serialize(writer, workflowBuilder);
            return writer.ToString();
        }

        public static ExpressionBuilder[] LoadWorkflow(string xml)
        {
            using var reader = XmlReader.Create(new StringReader(xml));
            reader.MoveToContent();
            var workflowBuilder = (WorkflowBuilder)WorkflowBuilder.Serializer.Deserialize(reader)!;
            return workflowBuilder.Workflow.Select(node => node.Value).ToArray();
        }

        class SourceExpressionBuilder(Expression expression) : ZeroArgumentExpressionBuilder
        {
            public override Expression Build(IEnumerable<Expression> arguments)
            {
                return expression;
            }
        }

        class PropertyDescriptorContext(object instance, PropertyDescriptor property) : ITypeDescriptorContext
        {
            public IContainer? Container => null;

            public object Instance => instance;

            public PropertyDescriptor PropertyDescriptor => property;

            public object? GetService(Type serviceType)
            {
                return null;
            }

            public bool OnComponentChanging()
            {
                return true;
            }

            public void OnComponentChanged()
            {
            }
        }
    }
}
