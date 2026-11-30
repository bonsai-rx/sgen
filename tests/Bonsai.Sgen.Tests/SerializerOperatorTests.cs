using System.Linq.Expressions;
using System.Reactive.Linq;
using System.Reflection;
using Bonsai.Expressions;
using Bonsai.Sgen.Runtime.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bonsai.Sgen.Tests
{
    [TestClass]
    public class SerializerOperatorTests
    {
        const string ContainerSchema = @"
{
  ""$defs"": {
    ""Cat"": {
      ""properties"": { ""kind"": { ""const"": ""cat"", ""default"": ""cat"", ""type"": ""string"" } },
      ""title"": ""Cat"",
      ""type"": ""object""
    },
    ""Dog"": {
      ""properties"": {
        ""kind"": { ""const"": ""dog"", ""default"": ""dog"", ""type"": ""string"" },
        ""name"": { ""type"": ""string"" }
      },
      ""title"": ""Dog"",
      ""type"": ""object""
    },
    ""Animal"": {
      ""discriminator"": {
        ""mapping"": { ""cat"": ""#/$defs/Cat"", ""dog"": ""#/$defs/Dog"" },
        ""propertyName"": ""kind""
      },
      ""oneOf"": [ { ""$ref"": ""#/$defs/Cat"" }, { ""$ref"": ""#/$defs/Dog"" } ],
      ""title"": ""Animal""
    }
  },
  ""properties"": { ""pet"": { ""$ref"": ""#/$defs/Animal"" } },
  ""title"": ""Container"",
  ""type"": ""object""
}
";

        static async Task<Assembly> CompileContainer(string assemblyName, string schemaNamespace)
        {
            var schema = await SchemaTestHelper.FromJsonAsync(ContainerSchema);
            var code = TestHelper.GenerateFile(schema, schemaNamespace);
            return CompilerTestHelper.CompileToNamedAssembly(assemblyName, code);
        }

        [TestMethod]
        [DataRow("Json", @"{""kind"":""dog"",""name"":""Rex""}")]
        [DataRow("Yaml", "kind: dog\nname: Rex\n")]
        public async Task LoadWorkflow_RestoresDeserializerType(string format, string text)
        {
            var schemaNamespace = $"{nameof(TestHelper)}.Persistence{format}";
            var assemblyName = $"{nameof(SerializerOperatorTests)}{format}";
            var assembly = await CompileContainer(assemblyName, schemaNamespace);
            using var resolution = CompilerTestHelper.ResolveAssembly(assembly);
            var dogType = SerializerTestHelper.GetGeneratedType(assembly, "Dog");
            var deserializer = (ExpressionBuilder)Activator.CreateInstance(SerializerTestHelper.GetGeneratedType(assembly, $"DeserializeFrom{format}"))!;
            WorkflowTestHelper.SetTypeMapping(deserializer, dogType.Name);
            var serializer = new CombinatorBuilder { Combinator = Activator.CreateInstance(SerializerTestHelper.GetGeneratedType(assembly, $"SerializeTo{format}"))! };

            var xml = WorkflowTestHelper.SaveWorkflow(deserializer, serializer);
            StringAssert.Contains(xml, $"clr-namespace:{schemaNamespace};assembly={assemblyName}", "Workflow must declare the generated namespace.");
            var workflow = WorkflowTestHelper.LoadWorkflow(xml);
            Assert.AreSame(assembly, workflow[0].GetType().Assembly, "Deserializer must load from the generated assembly.");
            Assert.AreSame(dogType, WorkflowTestHelper.GetTypeMapping(workflow[0]), "Deserializer must restore its selected type.");

            var source = Expression.Constant(Observable.Return(text));
            var output = await WorkflowTestHelper.BuildObservable<string>(source, workflow);
            Assert.AreEqual(text, output.Replace("\r\n", "\n"));
        }

        [TestMethod]
        public async Task LoadWorkflow_ReadsPreviousOperatorProperties()
        {
            const string schemaNamespace = $"{nameof(TestHelper)}.Previous";
            const string assemblyName = $"{nameof(SerializerOperatorTests)}Previous";
            var assembly = await CompileContainer(assemblyName, schemaNamespace);
            using var resolution = CompilerTestHelper.ResolveAssembly(assembly);
            var xml = $@"<?xml version=""1.0"" encoding=""utf-8""?>
<WorkflowBuilder Version=""2.9.0""
                 xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance""
                 xmlns:p1=""clr-namespace:{schemaNamespace};assembly={assemblyName}""
                 xmlns=""https://bonsai-rx.org/2018/workflow"">
  <Workflow>
    <Nodes>
      <Expression xsi:type=""p1:DeserializeFromJson"">
        <p1:Type xsi:type=""TypeMapping"" TypeArguments=""p1:Dog"" />
      </Expression>
      <Expression xsi:type=""Combinator"">
        <Combinator xsi:type=""p1:SerializeToJson"">
          <p1:Formatting>Indented</p1:Formatting>
        </Combinator>
      </Expression>
    </Nodes>
    <Edges />
  </Workflow>
</WorkflowBuilder>";

            var workflow = WorkflowTestHelper.LoadWorkflow(xml);
            Assert.AreSame(SerializerTestHelper.GetGeneratedType(assembly, "Dog"), WorkflowTestHelper.GetTypeMapping(workflow[0]));
            var serializer = (JsonSerializerBase)ExpressionBuilder.GetWorkflowElement(workflow[1]);
            Assert.AreEqual(Newtonsoft.Json.Formatting.Indented, serializer.Formatting, "Serializer must read a property saved by the previous operators.");
        }
    }
}
