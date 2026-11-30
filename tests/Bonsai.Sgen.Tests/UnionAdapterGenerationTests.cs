using System.Linq.Expressions;
using System.Reactive.Linq;
using Bonsai.Expressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NJsonSchema;

namespace Bonsai.Sgen.Tests
{
    [TestClass]
    public class UnionAdapterGenerationTests
    {
        const string SchemaNamespace = $"{nameof(TestHelper)}.Derived";

        const string ExternalCode = @"
namespace TestHelper.Base
{
    [System.Runtime.Serialization.DataContractAttribute]
    public class Hamster
    {
        public Hamster()
        {
            Kind = ""hamster"";
        }

        protected Hamster(Hamster other)
        {
            Kind = other.Kind;
            Name = other.Name;
        }

        [System.Runtime.Serialization.DataMemberAttribute(Name=""kind"")]
        public string Kind { get; set; }

        [System.Runtime.Serialization.DataMemberAttribute(Name=""name"")]
        public string Name { get; set; }

        protected virtual bool PrintMembers(System.Text.StringBuilder stringBuilder)
        {
            stringBuilder.Append(""Name = "" + Name);
            return true;
        }
    }
}
";

        static Task<JsonSchema> CreateExternalMemberSchema()
        {
            return SchemaTestHelper.FromJsonAsync(@"
{
  ""$defs"": {
    ""Hamster"": {
      ""properties"": {
        ""kind"": { ""const"": ""hamster"", ""default"": ""hamster"", ""type"": ""string"" },
        ""name"": { ""type"": ""string"" }
      },
      ""title"": ""Hamster"",
      ""type"": ""object"",
      ""x-sgen-typename"": ""TestHelper.Base.Hamster""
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
        ""mapping"": { ""dog"": ""#/$defs/Dog"", ""hamster"": ""#/$defs/Hamster"" },
        ""propertyName"": ""kind""
      },
      ""oneOf"": [ { ""$ref"": ""#/$defs/Dog"" }, { ""$ref"": ""#/$defs/Hamster"" } ],
      ""title"": ""Animal""
    }
  },
  ""properties"": { ""pet"": { ""$ref"": ""#/$defs/Animal"" } },
  ""title"": ""Container"",
  ""type"": ""object""
}
");
        }

        static Task<JsonSchema> CreateSharedMemberSchema()
        {
            return SchemaTestHelper.FromJsonAsync(@"
{
  ""$defs"": {
    ""Cat"": {
      ""properties"": {
        ""kind"": { ""const"": ""cat"", ""default"": ""cat"", ""type"": ""string"" },
        ""name"": { ""type"": ""string"" }
      },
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
    },
    ""Goose"": {
      ""properties"": {
        ""kind"": { ""const"": ""goose"", ""default"": ""goose"", ""type"": ""string"" },
        ""name"": { ""type"": ""string"" }
      },
      ""title"": ""Goose"",
      ""type"": ""object""
    },
    ""Guard"": {
      ""discriminator"": {
        ""mapping"": { ""dog"": ""#/$defs/Dog"", ""goose"": ""#/$defs/Goose"" },
        ""propertyName"": ""kind""
      },
      ""oneOf"": [ { ""$ref"": ""#/$defs/Dog"" }, { ""$ref"": ""#/$defs/Goose"" } ],
      ""title"": ""Guard""
    }
  },
  ""properties"": {
    ""pet"": { ""$ref"": ""#/$defs/Animal"" },
    ""guard"": { ""$ref"": ""#/$defs/Guard"" }
  },
  ""title"": ""Container"",
  ""type"": ""object""
}
");
        }

        static (KeyValuePair<string, JsonSchema> Cat, KeyValuePair<string, JsonSchema> Kitten) CreateMemberSubclasses()
        {
            var cat = SchemaTestHelper.CreateDerivedSchemas("kind", "Cat")[0];
            cat.Value.Properties.Add("name", new JsonSchemaProperty { Type = JsonObjectType.String });
            var kitten = SchemaTestHelper.CreateDerivedSchemas("kind", baseSchema: cat.Value, "Kitten")[0];
            kitten.Value.Properties.Add("whiskers", new JsonSchemaProperty { Type = JsonObjectType.Integer });
            return (cat, kitten);
        }

        static JsonSchema CreateMemberSubclassSchema()
        {
            var (cat, kitten) = CreateMemberSubclasses();
            var animal = SchemaTestHelper.CreateDiscriminatorSchema("kind", kitten, cat);
            var schema = SchemaTestHelper.CreateContainerSchema([new("Animal", animal), cat, kitten]);
            schema.Properties.Add("pet", new JsonSchemaProperty { Reference = animal });
            return schema;
        }

        static JsonSchema CreateInlineMemberSubclassSchema()
        {
            var (cat, kitten) = CreateMemberSubclasses();
            var schema = SchemaTestHelper.CreateContainerSchema([cat, kitten]);
            schema.Properties.Add("pet", SchemaTestHelper.CreateDiscriminatorSchema<JsonSchemaProperty>("kind", kitten, cat));
            return schema;
        }

        static JsonSchema CreateSharedMemberSubclassSchema(bool sharedUnionFirst)
        {
            var (cat, kitten) = CreateMemberSubclasses();
            var dog = SchemaTestHelper.CreateDerivedSchemas("kind", "Dog")[0];
            var animal = new KeyValuePair<string, JsonSchema>("Animal", SchemaTestHelper.CreateDiscriminatorSchema("kind", cat, dog));
            var litter = new KeyValuePair<string, JsonSchema>("Litter", SchemaTestHelper.CreateDiscriminatorSchema("kind", kitten, cat));
            KeyValuePair<string, JsonSchema>[] unions = sharedUnionFirst ? [animal, litter] : [litter, animal];
            var schema = SchemaTestHelper.CreateContainerSchema([.. unions, cat, kitten, dog]);
            foreach (var union in unions)
            {
                schema.Properties.Add(union.Key.ToLowerInvariant(), new JsonSchemaProperty { Reference = union.Value });
            }
            return schema;
        }

        static async Task<JsonSchema> CreateExternalMemberSubclassSchema()
        {
            var schema = await CreateExternalMemberSchema();
            var hamster = schema.Definitions["Hamster"];
            var dwarfHamster = new JsonSchema { Type = JsonObjectType.Object, Title = "DwarfHamster" };
            dwarfHamster.AllOf.Add(new JsonSchema { Reference = hamster });
            schema.Definitions["DwarfHamster"] = dwarfHamster;
            var animal = schema.Definitions["Animal"];
            animal.OneOf.Add(new JsonSchema { Reference = dwarfHamster });
            animal.DiscriminatorObject.Mapping["dwarf"] = new JsonSchema { Reference = dwarfHamster };
            return schema;
        }

        static JsonSchema CreateInheritedMemberSchema()
        {
            var mammal = new JsonSchema
            {
                Type = JsonObjectType.Object,
                Properties = { { "age", new JsonSchemaProperty { Type = JsonObjectType.Integer } } }
            };
            var members = SchemaTestHelper.CreateDerivedSchemas("kind", "Cat")
                .Concat(SchemaTestHelper.CreateDerivedSchemas("kind", baseSchema: mammal, "Dog"))
                .ToArray();
            var animal = SchemaTestHelper.CreateDiscriminatorSchema("kind", members);
            var schema = SchemaTestHelper.CreateContainerSchema(
                members.Prepend(new("Mammal", mammal)).Prepend(new("Animal", animal)));
            schema.Properties.Add("pet", new JsonSchemaProperty { Reference = animal });
            return schema;
        }

        static JsonSchema CreateCommonBaseMemberSchema(bool unionInheritsBase)
        {
            var mammal = new JsonSchema
            {
                Type = JsonObjectType.Object,
                Properties = { { "age", new JsonSchemaProperty { Type = JsonObjectType.Integer } } }
            };
            var members = SchemaTestHelper.CreateDerivedSchemas("kind", baseSchema: mammal, "Cat", "Dog");
            var animal = SchemaTestHelper.CreateDiscriminatorSchema("kind", members);
            if (unionInheritsBase) animal.AllOf.Add(new JsonSchema { Reference = mammal });
            var schema = SchemaTestHelper.CreateContainerSchema(
                members.Prepend(new("Mammal", mammal)).Prepend(new("Animal", animal)));
            schema.Properties.Add("pet", new JsonSchemaProperty { Reference = animal });
            return schema;
        }

        [TestMethod]
        public async Task GenerateWithExternalUnionMember_GenerateAdapterType()
        {
            var schema = await CreateExternalMemberSchema();
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            Assert.IsTrue(code.Contains("class Dog : Animal"), "Local member must inherit from union base type.");
            Assert.IsTrue(code.Contains("internal sealed partial class AnimalHamster : Animal, Bonsai.Sgen.Runtime.IUnionAdapter"), "Missing internal adapter type for external member.");
            Assert.IsTrue(code.Contains("Bonsai.Sgen.Runtime.IUnionAdapter<TestHelper.Base.Hamster>"), "Adapted values must be reachable through the typed adapter interface.");
            Assert.IsFalse(code.Contains("public AnimalHamster()"), "Adapter type must not be constructible as a workflow element.");
            Assert.IsTrue(code.Contains("public static implicit operator Animal(TestHelper.Base.Hamster value)"), "Missing conversion from external member to union.");
            Assert.IsTrue(code.Contains("TypeMapping<TestHelper.Base.Hamster>"), "Match operator must offer external member by its own type.");
            Assert.IsFalse(code.Contains("TypeMapping<AnimalHamster>"), "Deserializers must not offer adapter type.");
            Assert.IsFalse(code.Contains("IObservable<AnimalHamster>"), "Serializers must not offer adapter type.");
            Assert.IsFalse(code.Contains("public partial class Hamster"), "External member must not be generated.");
            CompilerTestHelper.CompileFromSource(ExternalCode, code);
        }

        [TestMethod]
        [DataRow(SerializerLibraries.NewtonsoftJson, "Json", @"{""pet"":{""kind"":""hamster"",""name"":""Sid""}}")]
        [DataRow(SerializerLibraries.YamlDotNet, "Yaml", "pet:\n  kind: hamster\n  name: Sid\n")]
        public async Task GenerateWithExternalUnionMember_RoundTripFlatFormat(SerializerLibraries serializerLibraries, string format, string text)
        {
            var schema = await CreateExternalMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(ExternalCode, CSharpCodeGenerator.GenerateFile(schema, SchemaNamespace, serializerLibraries));
            var containerType = SerializerTestHelper.GetGeneratedType(assembly, "Container");
            var container = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", containerType, text);
            var member = await WorkflowTestHelper.Select(container, "Pet");
            Assert.AreEqual("AnimalHamster", member.GetType().Name, "Tagged external member must deserialize as adapter type.");
            Assert.AreEqual("Sid", await WorkflowTestHelper.Select(member, "Value.Name"), "Adapter value must carry member properties.");

            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", containerType, container);
            StringAssert.Contains(output, "hamster", "Serialized adapter must carry its tag.");
            StringAssert.Contains(output, "Sid", "Serialized adapter must carry member properties.");
            Assert.IsFalse(output.Contains("Value"), "Serialized adapter must use the flat format.");
        }

        [TestMethod]
        public async Task GenerateWithExternalUnionMember_MatchOperatorSelectsAdaptedValue()
        {
            var schema = await CreateExternalMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(ExternalCode, TestHelper.GenerateFile(schema, SchemaNamespace));
            var externalType = SerializerTestHelper.GetGeneratedType(assembly, "Hamster");
            var unionType = SerializerTestHelper.GetGeneratedType(assembly, "Animal");
            var match = (ExpressionBuilder)Activator.CreateInstance(SerializerTestHelper.GetGeneratedType(assembly, "MatchAnimal"))!;
            WorkflowTestHelper.SetTypeMapping(match, "Hamster");

            var source = WorkflowTestHelper.Return(unionType, Expression.New(externalType));
            var result = await WorkflowTestHelper.BuildObservable<object>(source, match);
            Assert.AreEqual(externalType, result.GetType(), "Match operator must select the adapted value.");
        }

        [TestMethod]
        public async Task GenerateWithExternalUnionMember_MatchOperatorConvertsMemberToUnion()
        {
            var schema = await CreateExternalMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(ExternalCode, TestHelper.GenerateFile(schema, SchemaNamespace));
            var externalType = SerializerTestHelper.GetGeneratedType(assembly, "Hamster");
            var localType = SerializerTestHelper.GetGeneratedType(assembly, "Dog");
            var matchType = SerializerTestHelper.GetGeneratedType(assembly, "MatchAnimal");

            var externalSource = WorkflowTestHelper.Return(externalType, Expression.New(externalType));
            var externalMatch = (ExpressionBuilder)Activator.CreateInstance(matchType)!;
            var externalResult = await WorkflowTestHelper.BuildObservable<object>(externalSource, externalMatch);
            Assert.AreEqual("AnimalHamster", externalResult.GetType().Name, "Match operator with no type must convert external member to union.");

            var localSource = WorkflowTestHelper.Return(localType, Expression.New(localType));
            var localMatch = (ExpressionBuilder)Activator.CreateInstance(matchType)!;
            var localResult = await WorkflowTestHelper.BuildObservable<object>(localSource, localMatch);
            Assert.AreEqual(localType, localResult.GetType(), "Match operator with no type must pass local member unchanged.");
        }

        [TestMethod]
        [DataRow("Dog", "Dog")]
        [DataRow("Hamster", "Hamster,Hamster")]
        [DataRow(null, "Dog,AnimalHamster")]
        public async Task GenerateWithExternalUnionMember_MatchOperatorFiltersObjectSequence(string? typeName, string expectedTypeNames)
        {
            var schema = await CreateExternalMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(ExternalCode, TestHelper.GenerateFile(schema, SchemaNamespace));
            var externalType = SerializerTestHelper.GetGeneratedType(assembly, "Hamster");
            var localType = SerializerTestHelper.GetGeneratedType(assembly, "Dog");
            var unionType = SerializerTestHelper.GetGeneratedType(assembly, "Animal");
            var match = (ExpressionBuilder)Activator.CreateInstance(SerializerTestHelper.GetGeneratedType(assembly, "MatchAnimal"))!;
            if (typeName != null) WorkflowTestHelper.SetTypeMapping(match, typeName);

            var source = WorkflowTestHelper.ToObservable(
                typeof(object),
                Expression.New(localType),
                Expression.Convert(Expression.New(externalType), unionType),
                Expression.New(externalType),
                Expression.Constant("unrelated"));
            var result = await WorkflowTestHelper.BuildObservable<object>(source, match).ToArray();
            Assert.AreEqual(expectedTypeNames, string.Join(",", result.Select(value => value.GetType().Name)), "Match operator must keep only the elements matching its type.");
        }

        [TestMethod]
        [DataRow("Dog", "Dog")]
        [DataRow("Hamster", "Hamster")]
        [DataRow(null, "Dog,AnimalHamster")]
        public async Task GenerateWithExternalUnionMember_MatchOperatorConvertsUnrelatedSequence(string? typeName, string expectedTypeNames)
        {
            const string PayloadCode = @"
namespace TestHelper.Base
{
    public class Payload
    {
        private TestHelper.Derived.Animal _value;

        public static implicit operator Payload(TestHelper.Derived.Animal value)
        {
            return new Payload { _value = value };
        }

        public static explicit operator TestHelper.Derived.Animal(Payload payload)
        {
            return payload._value;
        }
    }
}
";
            var schema = await CreateExternalMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(ExternalCode, PayloadCode, TestHelper.GenerateFile(schema, SchemaNamespace));
            var externalType = SerializerTestHelper.GetGeneratedType(assembly, "Hamster");
            var localType = SerializerTestHelper.GetGeneratedType(assembly, "Dog");
            var unionType = SerializerTestHelper.GetGeneratedType(assembly, "Animal");
            var payloadType = SerializerTestHelper.GetGeneratedType(assembly, "Payload");
            var match = (ExpressionBuilder)Activator.CreateInstance(SerializerTestHelper.GetGeneratedType(assembly, "MatchAnimal"))!;
            if (typeName != null) WorkflowTestHelper.SetTypeMapping(match, typeName);

            var source = WorkflowTestHelper.ToObservable(
                payloadType,
                Expression.Convert(Expression.New(localType), unionType),
                Expression.Convert(Expression.New(externalType), unionType));
            var result = await WorkflowTestHelper.BuildObservable<object>(source, match).ToArray();
            Assert.AreEqual(expectedTypeNames, string.Join(",", result.Select(value => value.GetType().Name)), "Match operator must convert an unrelated sequence to the union before matching.");
        }

        [TestMethod]
        [DataRow("Dog", "String")]
        [DataRow("Hamster", "Dog")]
        [DataRow("Hamster", "Int32")]
        public async Task GenerateWithExternalUnionMember_MatchOperatorRejectsImpossibleMatch(string typeName, string inputTypeName)
        {
            var schema = await CreateExternalMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(ExternalCode, TestHelper.GenerateFile(schema, SchemaNamespace));
            var inputType = inputTypeName switch
            {
                nameof(Int32) => typeof(int),
                nameof(String) => typeof(string),
                _ => SerializerTestHelper.GetGeneratedType(assembly, inputTypeName)
            };
            var match = (ExpressionBuilder)Activator.CreateInstance(SerializerTestHelper.GetGeneratedType(assembly, "MatchAnimal"))!;
            WorkflowTestHelper.SetTypeMapping(match, typeName);

            var source = WorkflowTestHelper.Return(inputType, Expression.Default(inputType));
            var exception = Assert.ThrowsException<WorkflowBuildException>(
                () => WorkflowTestHelper.BuildObservable<object>(source, match));
            StringAssert.Contains(exception.GetBaseException().Message, inputType.Name, "Match operator must reject an input that cannot match its type.");
        }

        [TestMethod]
        public async Task GenerateWithMemberSharedByUnions_AdaptMemberToLaterUnion()
        {
            var schema = await CreateSharedMemberSchema();
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            Assert.IsTrue(code.Contains("class Dog : Animal"), "Shared member must inherit from first union base type.");
            Assert.IsTrue(code.Contains("class GuardDog : Guard, Bonsai.Sgen.Runtime.IUnionAdapter"), "Missing adapter type for shared member.");
            Assert.IsTrue(code.Contains("public Guard Guard"), "Second union property must reference its base type.");
            CompilerTestHelper.CompileFromSource(code);
        }

        [TestMethod]
        public async Task GenerateWithUnion_UnionBaseIsAbstract()
        {
            var schema = await CreateSharedMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(TestHelper.GenerateFile(schema, SchemaNamespace));
            foreach (var typeName in new[] { "Animal", "Guard" })
            {
                var unionType = SerializerTestHelper.GetGeneratedType(assembly, typeName);
                Assert.IsTrue(unionType.IsAbstract, $"Union base {typeName} must be abstract.");
                Assert.IsFalse(Attribute.IsDefined(unionType, typeof(CombinatorAttribute)), $"Union base {typeName} must not be an operator.");
            }
        }

        [TestMethod]
        [DataRow(SerializerLibraries.NewtonsoftJson, "Json", @"{""pet"":{""kind"":""dog"",""name"":""Rex""},""guard"":{""kind"":""dog"",""name"":""Fang""}}")]
        [DataRow(SerializerLibraries.YamlDotNet, "Yaml", "pet:\n  kind: dog\n  name: Rex\nguard:\n  kind: dog\n  name: Fang\n")]
        public async Task GenerateWithMemberSharedByUnions_RoundTripFlatFormat(SerializerLibraries serializerLibraries, string format, string text)
        {
            var schema = await CreateSharedMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(CSharpCodeGenerator.GenerateFile(schema, SchemaNamespace, serializerLibraries));
            var containerType = SerializerTestHelper.GetGeneratedType(assembly, "Container");
            var container = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", containerType, text);
            Assert.AreEqual("Dog", (await WorkflowTestHelper.Select(container, "Pet")).GetType().Name);
            Assert.AreEqual("GuardDog", (await WorkflowTestHelper.Select(container, "Guard")).GetType().Name);

            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", containerType, container);
            StringAssert.Contains(output, "Rex");
            StringAssert.Contains(output, "Fang");
            Assert.IsFalse(output.Contains("Value"), "Serialized adapter must use the flat format.");
        }

        [TestMethod]
        [DataRow(SerializerLibraries.NewtonsoftJson, "Json", @"{""guard"":{""name"":""Fang"",""kind"":""dog"",""toys"":[""ball"",""rope""],""collar"":{""size"":3},""friend"":{""kind"":""cat""}}}")]
        [DataRow(SerializerLibraries.YamlDotNet, "Yaml", "guard:\n  name: Fang\n  kind: dog\n  toys:\n  - ball\n  - rope\n  collar:\n    size: 3\n  friend:\n    kind: cat\n")]
        public async Task GenerateWithMemberSharedByUnions_RoundTripNestedValues(SerializerLibraries serializerLibraries, string format, string text)
        {
            var schema = await SchemaTestHelper.FromJsonAsync(@"
{
  ""$defs"": {
    ""Collar"": { ""properties"": { ""size"": { ""type"": ""integer"" } }, ""title"": ""Collar"", ""type"": ""object"" },
    ""Cat"": { ""properties"": { ""kind"": { ""const"": ""cat"", ""default"": ""cat"", ""type"": ""string"" } }, ""title"": ""Cat"", ""type"": ""object"" },
    ""Dog"": {
      ""properties"": {
        ""kind"": { ""const"": ""dog"", ""default"": ""dog"", ""type"": ""string"" },
        ""name"": { ""type"": ""string"" },
        ""toys"": { ""items"": { ""type"": ""string"" }, ""type"": ""array"" },
        ""collar"": { ""$ref"": ""#/$defs/Collar"" },
        ""friend"": { ""$ref"": ""#/$defs/Animal"" }
      },
      ""title"": ""Dog"",
      ""type"": ""object""
    },
    ""Goose"": { ""properties"": { ""kind"": { ""const"": ""goose"", ""default"": ""goose"", ""type"": ""string"" } }, ""title"": ""Goose"", ""type"": ""object"" },
    ""Animal"": {
      ""discriminator"": { ""mapping"": { ""cat"": ""#/$defs/Cat"", ""dog"": ""#/$defs/Dog"" }, ""propertyName"": ""kind"" },
      ""oneOf"": [ { ""$ref"": ""#/$defs/Cat"" }, { ""$ref"": ""#/$defs/Dog"" } ],
      ""title"": ""Animal""
    },
    ""Guard"": {
      ""discriminator"": { ""mapping"": { ""dog"": ""#/$defs/Dog"", ""goose"": ""#/$defs/Goose"" }, ""propertyName"": ""kind"" },
      ""oneOf"": [ { ""$ref"": ""#/$defs/Dog"" }, { ""$ref"": ""#/$defs/Goose"" } ],
      ""title"": ""Guard""
    }
  },
  ""properties"": { ""pet"": { ""$ref"": ""#/$defs/Animal"" }, ""guard"": { ""$ref"": ""#/$defs/Guard"" } },
  ""title"": ""Container"",
  ""type"": ""object""
}
");
            var assembly = CompilerTestHelper.CompileToAssembly(CSharpCodeGenerator.GenerateFile(schema, SchemaNamespace, serializerLibraries));
            var containerType = SerializerTestHelper.GetGeneratedType(assembly, "Container");
            var container = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", containerType, text);
            var guard = await WorkflowTestHelper.Select(container, "Guard");
            Assert.AreEqual("GuardDog", guard.GetType().Name);
            Assert.AreEqual("Fang", await WorkflowTestHelper.Select(guard, "Value.Name"));
            Assert.AreEqual(2, ((System.Collections.ICollection)await WorkflowTestHelper.Select(guard, "Value.Toys")).Count);
            Assert.AreEqual(3, await WorkflowTestHelper.Select(guard, "Value.Collar.Size"));
            Assert.AreEqual("Cat", (await WorkflowTestHelper.Select(guard, "Value.Friend")).GetType().Name, "Nested union member must keep its tag.");

            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", containerType, container);
            StringAssert.Contains(output, "rope");
            Assert.IsFalse(output.Contains("Value"), "Serialized adapter must use the flat format.");
        }

        [TestMethod]
        public async Task GenerateWithExternalUnionOfUnions_ThrowsRecommendingSingleUnion()
        {
            var schema = await SchemaTestHelper.FromJsonAsync(@"
{
  ""$defs"": {
    ""Cat"": {
      ""properties"": { ""kind"": { ""const"": ""cat"", ""default"": ""cat"", ""type"": ""string"" } },
      ""title"": ""Cat"",
      ""type"": ""object""
    },
    ""Dog"": {
      ""properties"": { ""kind"": { ""const"": ""dog"", ""default"": ""dog"", ""type"": ""string"" } },
      ""title"": ""Dog"",
      ""type"": ""object""
    },
    ""Bird"": {
      ""properties"": { ""kind"": { ""const"": ""bird"", ""default"": ""bird"", ""type"": ""string"" } },
      ""title"": ""Bird"",
      ""type"": ""object""
    },
    ""Pet"": {
      ""discriminator"": {
        ""mapping"": { ""bird"": ""#/$defs/Bird"", ""cat"": ""#/$defs/Cat"" },
        ""propertyName"": ""kind""
      },
      ""oneOf"": [ { ""$ref"": ""#/$defs/Bird"" }, { ""$ref"": ""#/$defs/Cat"" } ],
      ""title"": ""Pet"",
      ""x-sgen-typename"": ""TestHelper.Base.Pet""
    },
    ""Animal"": {
      ""discriminator"": {
        ""mapping"": { ""pet"": ""#/$defs/Pet"", ""dog"": ""#/$defs/Dog"" },
        ""propertyName"": ""kind""
      },
      ""oneOf"": [ { ""$ref"": ""#/$defs/Pet"" }, { ""$ref"": ""#/$defs/Dog"" } ],
      ""title"": ""Animal""
    }
  },
  ""properties"": { ""animal"": { ""$ref"": ""#/$defs/Animal"" } },
  ""title"": ""Container"",
  ""type"": ""object""
}
");
            var exception = Assert.ThrowsException<InvalidOperationException>(
                () => TestHelper.GenerateFile(schema, SchemaNamespace));
            StringAssert.Contains(exception.Message, "Animal");
            StringAssert.Contains(exception.Message, "Pet");
        }

        [TestMethod]
        public void GenerateWithMemberInheritingOtherType_AdaptMember()
        {
            var schema = CreateInheritedMemberSchema();
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            Assert.IsTrue(code.Contains("class Dog : Mammal"), "Member must keep its own base type.");
            Assert.IsTrue(code.Contains("class AnimalDog : Animal, Bonsai.Sgen.Runtime.IUnionAdapter"), "Missing adapter type for member with its own base type.");
            Assert.IsTrue(code.Contains("[Bonsai.Sgen.Runtime.UnionMemberAttribute(\"Dog\", typeof(AnimalDog))]"), "Union must map the member tag to its adapter type.");
            CompilerTestHelper.CompileFromSource(code);
        }

        [TestMethod]
        [DataRow(SerializerLibraries.NewtonsoftJson, "Json", @"{""pet"":{""kind"":""Dog"",""age"":3}}")]
        [DataRow(SerializerLibraries.YamlDotNet, "Yaml", "pet:\n  kind: Dog\n  age: 3\n")]
        public async Task GenerateWithMemberInheritingOtherType_RoundTripFlatFormat(SerializerLibraries serializerLibraries, string format, string text)
        {
            var schema = CreateInheritedMemberSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(CSharpCodeGenerator.GenerateFile(schema, SchemaNamespace, serializerLibraries));
            var containerType = SerializerTestHelper.GetGeneratedType(assembly, "Container");
            var container = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", containerType, text);
            var member = await WorkflowTestHelper.Select(container, "Pet");
            Assert.AreEqual("AnimalDog", member.GetType().Name, "Tagged member must deserialize as adapter type.");
            Assert.AreEqual(3, await WorkflowTestHelper.Select(member, "Value.Age"), "Adapter value must carry inherited properties.");

            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", containerType, container);
            StringAssert.Contains(output, "Dog", "Serialized adapter must carry its tag.");
            StringAssert.Contains(output, "3", "Serialized adapter must carry inherited properties.");
            Assert.IsFalse(output.Contains("Value"), "Serialized adapter must use the flat format.");
        }

        [TestMethod]
        public void GenerateWithMemberSubclass_InheritUnionThroughMember()
        {
            var schema = CreateMemberSubclassSchema();
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            Assert.IsTrue(code.Contains("class Cat : Animal"), "Member must inherit from union base type.");
            Assert.IsTrue(code.Contains("class Kitten : Cat"), "Member subclass must inherit the union through its base member.");
            Assert.IsFalse(code.Contains("AnimalKitten"), "Member subclass must not be adapted.");
            CompilerTestHelper.CompileFromSource(code);
        }

        [TestMethod]
        [DataRow(SerializerLibraries.NewtonsoftJson, "Json", @"{""pet"":{""kind"":""Kitten"",""name"":""Tom"",""whiskers"":12}}")]
        [DataRow(SerializerLibraries.YamlDotNet, "Yaml", "pet:\n  kind: Kitten\n  name: Tom\n  whiskers: 12\n")]
        public async Task GenerateWithMemberSubclass_RoundTripOwnTag(SerializerLibraries serializerLibraries, string format, string text)
        {
            var schema = CreateMemberSubclassSchema();
            var assembly = CompilerTestHelper.CompileToAssembly(CSharpCodeGenerator.GenerateFile(schema, SchemaNamespace, serializerLibraries));
            var containerType = SerializerTestHelper.GetGeneratedType(assembly, "Container");
            var container = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", containerType, text);
            var member = await WorkflowTestHelper.Select(container, "Pet");
            Assert.AreEqual("Kitten", member.GetType().Name, "Tagged member subclass must deserialize as its own type.");
            Assert.AreEqual(12, await WorkflowTestHelper.Select(member, "Whiskers"));

            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", containerType, container);
            StringAssert.Contains(output, "Kitten", "Serialized member subclass must carry its own tag.");
            Assert.IsFalse(output.Contains("\"Cat\"") || output.Contains("kind: Cat"), "Serialized member subclass must not carry the tag of its base member.");
        }

        [TestMethod]
        public void GenerateWithInlineMemberSubclass_TypePropertyAsUnion()
        {
            var schema = CreateInlineMemberSubclassSchema();
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            Assert.IsTrue(code.Contains("class Cat : Pet"), "Member must inherit from union base type.");
            Assert.IsTrue(code.Contains("class Kitten : Cat"), "Member subclass must inherit the union through its base member.");
            Assert.IsTrue(code.Contains("public Pet Pet"), "Inline union property must have the union base type.");
            CompilerTestHelper.CompileFromSource(code);
        }

        [TestMethod]
        [DataRow(false, "AnimalCat")]
        [DataRow(true, "LitterCat,LitterKitten")]
        public void GenerateWithSharedMemberSubclass_AdaptMemberToLaterUnion(bool sharedUnionFirst, string adapterTypeNames)
        {
            var schema = CreateSharedMemberSubclassSchema(sharedUnionFirst);
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            foreach (var adapterTypeName in adapterTypeNames.Split(','))
            {
                Assert.IsTrue(code.Contains($"class {adapterTypeName} :"), "Shared member must be adapted to the union resolved last.");
            }
            CompilerTestHelper.CompileFromSource(code);
        }

        [TestMethod]
        public async Task GenerateWithExternalMemberSubclass_AdaptMember()
        {
            var schema = await CreateExternalMemberSubclassSchema();
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            Assert.IsTrue(code.Contains("class DwarfHamster : TestHelper.Base.Hamster"), "Member subclass must keep its external base type.");
            Assert.IsTrue(code.Contains("class AnimalHamster : Animal, Bonsai.Sgen.Runtime.IUnionAdapter"), "Missing adapter type for external member.");
            Assert.IsTrue(code.Contains("class AnimalDwarf : Animal, Bonsai.Sgen.Runtime.IUnionAdapter"), "Missing adapter type for subclass of external member.");
            CompilerTestHelper.CompileFromSource(ExternalCode, code);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void GenerateWithMembersSharingBaseType_InheritBaseThroughUnion(bool unionInheritsBase)
        {
            var schema = CreateCommonBaseMemberSchema(unionInheritsBase);
            var code = TestHelper.GenerateFile(schema, SchemaNamespace);
            Assert.IsTrue(code.Contains("class Animal : Mammal"), "Union base must inherit the shared base type.");
            Assert.IsTrue(code.Contains("class Cat : Animal"), "Member must inherit from union base type.");
            Assert.IsTrue(code.Contains("class Dog : Animal"), "Member must inherit from union base type.");
            Assert.IsFalse(code.Contains(", Bonsai.Sgen.Runtime.IUnionAdapter<"), "Members sharing a base type must not be adapted.");
            CompilerTestHelper.CompileFromSource(code);
        }

        [TestMethod]
        [DataRow(SerializerLibraries.NewtonsoftJson, "Json", @"{""pet"":{""kind"":""Dog"",""age"":3}}")]
        [DataRow(SerializerLibraries.YamlDotNet, "Yaml", "pet:\n  kind: Dog\n  age: 3\n")]
        public async Task GenerateWithMembersSharingBaseType_RoundTripInheritedProperty(SerializerLibraries serializerLibraries, string format, string text)
        {
            var schema = CreateCommonBaseMemberSchema(unionInheritsBase: false);
            var assembly = CompilerTestHelper.CompileToAssembly(CSharpCodeGenerator.GenerateFile(schema, SchemaNamespace, serializerLibraries));
            var containerType = SerializerTestHelper.GetGeneratedType(assembly, "Container");
            var container = await SerializerTestHelper.Deserialize(assembly, $"DeserializeFrom{format}", containerType, text);
            var member = await WorkflowTestHelper.Select(container, "Pet");
            Assert.AreEqual("Dog", member.GetType().Name, "Tagged member must deserialize as its own type.");
            Assert.AreEqual(3, await WorkflowTestHelper.Select(member, "Age"), "Member must carry inherited properties.");

            var output = await SerializerTestHelper.Serialize(assembly, $"SerializeTo{format}", containerType, container);
            StringAssert.Contains(output, "Dog", "Serialized member must carry its tag.");
            StringAssert.Contains(output, "3", "Serialized member must carry inherited properties.");
        }

        [TestMethod]
        public async Task GenerateWithMemberDiscriminatorProperty_ThrowsNamingProperty()
        {
            var schema = await CreateExternalMemberSchema();
            schema.Definitions["Hamster"].ActualProperties["kind"].ExtensionData!.Remove("const");
            var exception = Assert.ThrowsException<InvalidOperationException>(
                () => TestHelper.GenerateFile(schema, SchemaNamespace));
            StringAssert.Contains(exception.Message, "hamster");
            StringAssert.Contains(exception.Message, "kind");
        }

        [TestMethod]
        public async Task GenerateWithAdapterNameClash_ThrowsNamingAdapter()
        {
            var schema = await CreateExternalMemberSchema();
            schema.Definitions["AnimalHamster"] = new JsonSchema { Type = JsonObjectType.Object };
            var exception = Assert.ThrowsException<InvalidOperationException>(
                () => TestHelper.GenerateFile(schema, SchemaNamespace));
            StringAssert.Contains(exception.Message, "AnimalHamster");
        }
    }
}
