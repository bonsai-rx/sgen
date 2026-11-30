using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class UnionValuePropertyDescriptor : IPropertyDescriptor
    {
        readonly IPropertyDescriptor innerDescriptor;

        public UnionValuePropertyDescriptor(IPropertyDescriptor innerDescriptor)
        {
            this.innerDescriptor = innerDescriptor;
        }

        public string Name => innerDescriptor.Name;

        public bool Required => innerDescriptor.Required;

        public bool CanWrite => false;

        public Type Type => innerDescriptor.Type;

        public Type? TypeOverride
        {
            get => innerDescriptor.TypeOverride;
            set => innerDescriptor.TypeOverride = value;
        }

        public Type? ConverterType => innerDescriptor.ConverterType;

        public bool AllowNulls => innerDescriptor.AllowNulls;

        public int Order
        {
            get => innerDescriptor.Order;
            set => innerDescriptor.Order = value;
        }

        public ScalarStyle ScalarStyle
        {
            get => innerDescriptor.ScalarStyle;
            set => innerDescriptor.ScalarStyle = value;
        }

        public T? GetCustomAttribute<T>() where T : Attribute
        {
            return innerDescriptor.GetCustomAttribute<T>();
        }

        public IObjectDescriptor Read(object target)
        {
            return innerDescriptor.Read(((IUnionAdapter)target).Value);
        }

        public void Write(object target, object? value)
        {
            throw new NotSupportedException();
        }
    }
}
