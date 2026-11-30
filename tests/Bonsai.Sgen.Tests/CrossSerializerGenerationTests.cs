using System.Reactive.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NJsonSchema;

namespace Bonsai.Sgen.Tests
{
    [TestClass]
    public class CrossSerializerGenerationTests
    {
        const string BaseNamespace = $"{nameof(TestHelper)}.Base";

        static string CreateDefinitions(bool external)
        {
            string TypeName(string name) => external ? $@", ""x-sgen-typename"": ""{BaseNamespace}.{name}""" : string.Empty;
            return $@"
    ""Mood"": {{ ""enum"": [""very happy"", ""sad""], ""title"": ""Mood"", ""type"": ""string""{TypeName("Mood")} }},
    ""Cat"": {{
      ""properties"": {{ ""kind"": {{ ""const"": ""cat"", ""default"": ""cat"", ""type"": ""string"" }} }},
      ""title"": ""Cat"",
      ""type"": ""object""{TypeName("Cat")}
    }},
    ""Dog"": {{
      ""properties"": {{
        ""kind"": {{ ""const"": ""dog"", ""default"": ""dog"", ""type"": ""string"" }},
        ""name"": {{ ""type"": ""string"" }},
        ""mood"": {{ ""$ref"": ""#/$defs/Mood"" }},
        ""nap"": {{ ""format"": ""duration"", ""type"": ""string"" }}
      }},
      ""required"": [""name""],
      ""title"": ""Dog"",
      ""type"": ""object""{TypeName("Dog")}
    }},
    ""Animal"": {{
      ""discriminator"": {{
        ""mapping"": {{ ""cat"": ""#/$defs/Cat"", ""dog"": ""#/$defs/Dog"" }},
        ""propertyName"": ""kind""
      }},
      ""oneOf"": [ {{ ""$ref"": ""#/$defs/Cat"" }}, {{ ""$ref"": ""#/$defs/Dog"" }} ],
      ""title"": ""Animal""{TypeName("Animal")}
    }}";
        }

        static Task<JsonSchema> CreateBaseSchema()
        {
            return SchemaTestHelper.FromJsonAsync($@"
{{
  ""$defs"": {{{CreateDefinitions(external: false)}
  }},
  ""properties"": {{ ""resident"": {{ ""$ref"": ""#/$defs/Animal"" }} }},
  ""title"": ""Shelter"",
  ""type"": ""object""
}}
");
        }

        static Task<JsonSchema> CreateDerivedSchema()
        {
            return SchemaTestHelper.FromJsonAsync($@"
{{
  ""$defs"": {{{CreateDefinitions(external: true)}
  }},
  ""properties"": {{
    ""name"": {{ ""type"": ""string"" }},
    ""mood"": {{ ""$ref"": ""#/$defs/Mood"" }},
    ""dog"": {{ ""$ref"": ""#/$defs/Dog"" }},
    ""pet"": {{ ""$ref"": ""#/$defs/Animal"" }}
  }},
  ""title"": ""Owner"",
  ""type"": ""object""
}}
");
        }

        [TestMethod]
        [DataRow(SerializerLibraries.YamlDotNet, SerializerLibraries.NewtonsoftJson, "Json",
            @"{""name"":""Avery"",""mood"":""very happy"",""dog"":{""kind"":""dog"",""name"":""Rex"",""mood"":""sad"",""nap"":""PT1M30S""},""pet"":{""kind"":""cat""}}")]
        [DataRow(SerializerLibraries.NewtonsoftJson, SerializerLibraries.YamlDotNet, "Yaml",
            "name: Avery\nmood: very happy\ndog:\n  kind: dog\n  name: Rex\n  mood: sad\n  nap: PT1M30S\npet:\n  kind: cat\n")]
        public async Task GenerateWithExternalTypesForOtherSerializer_RoundTripDocument(
            SerializerLibraries baseSerializer,
            SerializerLibraries derivedSerializer,
            string format,
            string text)
        {
            var codeA = CSharpCodeGenerator.GenerateFile(await CreateBaseSchema(), BaseNamespace, baseSerializer);
            var codeB = CSharpCodeGenerator.GenerateFile(await CreateDerivedSchema(), $"{nameof(TestHelper)}.Derived", derivedSerializer);
            Assert.IsFalse(codeB.Contains("class Dog"), "External types must not be generated.");

            var assembly = CompilerTestHelper.CompileToAssembly(codeA, codeB);
            var ownerType = SerializerTestHelper.GetGeneratedType(assembly, "Owner");
            var owner = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", ownerType, text);
            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", ownerType, owner);
            Assert.AreEqual(text, output.Replace("\r\n", "\n"));
        }
    }
}
