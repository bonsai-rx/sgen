using System.Reactive.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NJsonSchema;

namespace Bonsai.Sgen.Tests
{
    [TestClass]
    public class TupleGenerationTests
    {
        static Task<JsonSchema> CreateTupleSchema()
        {
            return SchemaTestHelper.FromJsonAsync(@"
{
  ""$defs"": {
    ""Collar"": { ""properties"": { ""size"": { ""type"": ""integer"" } }, ""title"": ""Collar"", ""type"": ""object"" }
  },
  ""properties"": {
    ""position"": {
      ""maxItems"": 2, ""minItems"": 2, ""type"": ""array"",
      ""prefixItems"": [{ ""type"": ""integer"" }, { ""type"": ""string"" }]
    },
    ""tag"": {
      ""maxItems"": 2, ""minItems"": 2, ""type"": ""array"",
      ""prefixItems"": [{ ""type"": ""string"" }, { ""$ref"": ""#/$defs/Collar"" }]
    },
    ""bounds"": {
      ""items"": {
        ""maxItems"": 2, ""minItems"": 2, ""type"": ""array"",
        ""prefixItems"": [{ ""type"": ""number"" }, { ""type"": ""number"" }]
      },
      ""type"": ""array""
    },
    ""origin"": {
      ""default"": [0, ""home""],
      ""maxItems"": 2, ""minItems"": 2, ""type"": ""array"",
      ""prefixItems"": [{ ""type"": ""integer"" }, { ""type"": ""string"" }]
    }
  },
  ""required"": [""position""],
  ""title"": ""Dog"",
  ""type"": ""object""
}
");
        }

        [TestMethod]
        public async Task GenerateFromPrefixItems_EnsureTupleItemTypes()
        {
            var schema = await CreateTupleSchema();
            var code = TestHelper.GenerateFile(schema);
            Assert.IsTrue(code.Contains("public System.Tuple<int, string> Position"), "Tuple must keep the types of its items.");
            Assert.IsTrue(code.Contains("public System.Tuple<string, Collar> Tag"), "Tuple must resolve referenced item types.");
            Assert.IsTrue(code.Contains("System.Collections.Generic.List<System.Tuple<double, double>> Bounds"), "Tuple items of a list must keep their types.");
            Assert.IsTrue(code.Contains("_origin = new System.Tuple<int, string>(0, \"home\")"), "Missing tuple default initializer.");
            Assert.IsFalse(code.Contains("new System.Tuple<int, string>()"), "Tuple has no parameterless constructor.");
            CompilerTestHelper.CompileFromSource(code);
        }

        [TestMethod]
        [DataRow(SerializerLibraries.NewtonsoftJson, "Json",
            @"{""position"":[1,""a""],""tag"":[""red"",{""size"":2}],""bounds"":[[0.5,1.5]],""origin"":[0,""home""]}")]
        [DataRow(SerializerLibraries.YamlDotNet, "Yaml",
            "position:\n- 1\n- a\ntag:\n- red\n- size: 2\nbounds:\n- - 0.5\n  - 1.5\norigin:\n- 0\n- home\n")]
        public async Task GenerateFromPrefixItems_RoundTripArray(SerializerLibraries serializerLibraries, string format, string text)
        {
            var schema = await CreateTupleSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(TestHelper.GenerateFile(schema, serializerLibraries));
            var dogType = SerializerTestHelper.GetGeneratedType(assembly, "Dog");
            var dog = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", dogType, text);
            Assert.AreEqual(Tuple.Create(1, "a"), await WorkflowTestHelper.Select(dog, "Position"));

            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", dogType, dog);
            Assert.AreEqual(text, output.Replace("\r\n", "\n"));
        }
    }
}
