using YamlDotNet.Serialization;

namespace Bonsai.Sgen.Runtime.Yaml
{
    internal static class SerializerBuilderExtensions
    {
        public static SerializerBuilder WithGeneratedTypes(this SerializerBuilder builder)
        {
            return builder
                .WithTypeInspector(inspector => new GeneratedTypeInspector(inspector, false))
                .WithQuotingNecessaryStrings()
                .WithYamlFormatter(new YamlFormatter { PotentiallyQuoteEnums = _ => false })
                .WithTypeConverter(new DateTimeOffsetConverter())
                .WithTypeConverter(new TupleYamlConverter());
        }
    }
}
