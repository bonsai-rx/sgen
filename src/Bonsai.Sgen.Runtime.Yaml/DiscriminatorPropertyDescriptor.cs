using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal class DiscriminatorPropertyDescriptor : IPropertyDescriptor
    {
        readonly string? key;

        public DiscriminatorPropertyDescriptor(string discriminator, string? value)
        {
            ScalarStyle = ScalarStyle.Plain;
            Name = discriminator;
            key = value;
        }

        public string Name { get; }

        public bool Required => true;

        public bool CanWrite => true;

        public Type Type => typeof(string);

        public Type? TypeOverride { get; set; }

        public Type? ConverterType => null;

        public bool AllowNulls => false;

        public int Order { get; set; }

        public ScalarStyle ScalarStyle { get; set; }

        public T? GetCustomAttribute<T>() where T : Attribute
        {
            return null;
        }

        public IObjectDescriptor Read(object target)
        {
            return new ObjectDescriptor(key, Type, Type, ScalarStyle);
        }

        public void Write(object target, object? value)
        {
        }
    }
}
