using System.CodeDom;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.Serialization;
using System.Text;
using System.Xml.Serialization;
using Bonsai.Sgen.Runtime;
using Newtonsoft.Json.Linq;
using NJsonSchema;
using NJsonSchema.CodeGeneration.CSharp.Models;

namespace Bonsai.Sgen.CodeGeneration
{
    internal class CSharpClassTemplate : CSharpCodeDomTemplate
    {
        public CSharpClassTemplate(
            CSharpClassTemplateModel model,
            CodeDomProvider provider,
            CodeGeneratorOptions options,
            CSharpCodeDomGeneratorSettings settings)
            : base(provider, options, settings)
        {
            Model = model;
        }

        public CSharpClassTemplateModel Model { get; }

        public override string TypeName => Model.ClassName;

        public override void BuildType(CodeTypeDeclaration type)
        {
            var serializable = Settings.SerializerLibraries != SerializerLibraries.None;
            if (Model.IsAbstract) type.TypeAttributes |= System.Reflection.TypeAttributes.Abstract;
            BuildUnionAdapterConversionOperators(type);
            if (serializable)
            {
                type.CustomAttributes.Add(new CodeAttributeDeclaration(
                    new CodeTypeReference(typeof(DataContractAttribute))));
            }

            if (Model.Schema.DiscriminatorObject is OpenApiDiscriminator discriminator)
            {
                if (serializable)
                {
                    type.CustomAttributes.Add(new CodeAttributeDeclaration(
                        new CodeTypeReference(typeof(DiscriminatedUnionAttribute)),
                        new CodeAttributeArgument(new CodePrimitiveExpression(discriminator.PropertyName))));

                    var derivedModels = discriminator.Mapping.Count > 0
                        ? Model.DerivedClasses.Where(derivedModel => discriminator.Mapping.ContainsKey(derivedModel.Discriminator))
                        : Model.DerivedClasses;
                    foreach (var derivedModel in derivedModels)
                    {
                        type.CustomAttributes.Add(new CodeAttributeDeclaration(
                            new CodeTypeReference(typeof(UnionMemberAttribute)),
                            new CodeAttributeArgument(new CodePrimitiveExpression(derivedModel.Discriminator)),
                            new CodeAttributeArgument(new CodeTypeOfExpression(derivedModel.ClassName))));
                    }
                }
            }

            if (Model.HasDescription)
            {
                type.Comments.Add(new CodeCommentStatement("<summary>", docComment: true));
                type.Comments.Add(new CodeCommentStatement(Model.Description, docComment: true));
                type.Comments.Add(new CodeCommentStatement("</summary>", docComment: true));
                type.CustomAttributes.Add(new CodeAttributeDeclaration(
                    new CodeTypeReference(typeof(DescriptionAttribute)),
                    new CodeAttributeArgument(new CodePrimitiveExpression(Model.Description))));
            }

            var propertyCount = 0;
            var defaultConstructor = new CodeConstructor { Attributes = Model.IsAbstract ? MemberAttributes.Family : MemberAttributes.Public };
            var modelSchemaProperties = Model.Schema.ActualProperties;
            foreach (var property in Model.Properties)
            {
                propertyCount++;
                modelSchemaProperties.TryGetValue(property.Name, out var propertySchema);
                var propertyType = ResolvePropertyType(property);
                var isPrimitive = PrimitiveTypes.TryGetValue(propertyType, out string? underlyingType);
                var isNullablePrimitive = IsNullablePrimitive(property);
                var format = propertySchema?.ActualTypeSchema.Format;
                var isDuration = format == "duration";
                var isDateTime = format == "date-time";
                var fieldDeclaration = new CodeMemberField(
                    isPrimitive ? underlyingType : propertyType,
                    property.FieldName);
                if (isDuration && propertySchema?.Default is string durationDefault)
                {
                    defaultConstructor.Statements.Add(new CodeAssignStatement(
                        new CodeVariableReferenceExpression(property.FieldName),
                        new CodeMethodInvokeExpression(
                            new CodeTypeReferenceExpression("System.Xml.XmlConvert"),
                            nameof(System.Xml.XmlConvert.ToTimeSpan),
                            new CodePrimitiveExpression(durationDefault))));
                }
                else if (isDateTime && propertySchema?.Default is DateTime or DateTimeOffset or string)
                {
                    defaultConstructor.Statements.Add(new CodeAssignStatement(
                        new CodeVariableReferenceExpression(property.FieldName),
                        new CodeMethodInvokeExpression(
                            new CodeTypeReferenceExpression("System.DateTimeOffset"),
                            nameof(DateTimeOffset.Parse),
                            new CodePrimitiveExpression(FormatDateTime(propertySchema.Default)))));
                }
                else if (propertySchema?.Default is JArray tupleDefault && IsTuple(propertySchema))
                {
                    var tupleValue = GetTupleValueExpression(propertySchema, fieldDeclaration.Type, tupleDefault);
                    if (tupleValue is not null)
                    {
                        defaultConstructor.Statements.Add(new CodeAssignStatement(
                            new CodeVariableReferenceExpression(property.FieldName),
                            tupleValue));
                    }
                }
                else if (propertySchema?.Default is JContainer defaultContainer)
                {
                    var fieldReference = new CodeVariableReferenceExpression(property.FieldName);
                    defaultConstructor.Statements.Add(new CodeAssignStatement(
                        fieldReference,
                        new CodeObjectCreateExpression(fieldDeclaration.Type)));
                    BuildDefaultValueInitializer(
                        defaultConstructor.Statements,
                        fieldReference,
                        propertySchema,
                        defaultContainer);
                }
                else if (property.HasDefaultValue && !(propertySchema is not null && IsTuple(propertySchema)))
                {
                    defaultConstructor.Statements.Add(new CodeAssignStatement(
                        new CodeVariableReferenceExpression(property.FieldName),
                        new CodeSnippetExpression(property.DefaultValue)));
                }
                else if (isNullablePrimitive && propertySchema?.Default is object defaultValue)
                {
                    defaultConstructor.Statements.Add(new CodeAssignStatement(
                        new CodeVariableReferenceExpression(property.FieldName),
                        new CodePrimitiveExpression(defaultValue)));
                }
                else if (propertySchema?.IsArray is true && !IsTuple(propertySchema))
                {
                    defaultConstructor.Statements.Add(new CodeAssignStatement(
                        new CodeVariableReferenceExpression(property.FieldName),
                        new CodeObjectCreateExpression(fieldDeclaration.Type)));
                }

                var propertyDeclaration = new CodeMemberProperty
                {
                    Name = property.PropertyName,
                    Attributes = MemberAttributes.Public | MemberAttributes.Final,
                    Type = new CodeTypeReference(isPrimitive ? underlyingType : propertyType),
                    GetStatements =
                    {
                        new CodeMethodReturnStatement(new CodeSnippetExpression(property.FieldName))
                    },
                    SetStatements =
                    {
                        new CodeAssignStatement(
                            new CodeVariableReferenceExpression(property.FieldName),
                            new CodeVariableReferenceExpression("value"))
                    }
                };

                var xmlSerializable = isPrimitive || isNullablePrimitive || propertySchema?.ActualTypeSchema.IsEnumeration is true;
                if (!xmlSerializable || propertyType == "object")
                {
                    propertyDeclaration.CustomAttributes.Add(new CodeAttributeDeclaration(
                        new CodeTypeReference(typeof(XmlIgnoreAttribute))));
                }

                if (serializable)
                {
                    var dataMember = new CodeAttributeDeclaration(
                        new CodeTypeReference(typeof(DataMemberAttribute)),
                        new CodeAttributeArgument(
                            nameof(DataMemberAttribute.Name),
                            new CodePrimitiveExpression(property.Name)));
                    if (property.IsRequired && Settings.RequiredPropertiesMustBeDefined)
                    {
                        dataMember.Arguments.Add(new CodeAttributeArgument(
                            nameof(DataMemberAttribute.IsRequired),
                            new CodePrimitiveExpression(true)));
                    }
                    propertyDeclaration.CustomAttributes.Add(dataMember);

                    var enumSchema = propertySchema?.ActualTypeSchema;
                    if (enumSchema?.IsEnumeration is true &&
                        enumSchema.Type.HasFlag(JsonObjectType.String) &&
                        enumSchema.TryGetExternalTypeName(out var enumTypeName) &&
                        !CSharpTypeNameGenerator.NamespaceEquals(enumTypeName, Settings.Namespace))
                    {
                        propertyDeclaration.CustomAttributes.Add(new CodeAttributeDeclaration(
                            new CodeTypeReference(typeof(StringEnumAttribute))));
                    }
                }

                if (property.HasDescription)
                {
                    propertyDeclaration.Comments.Add(new CodeCommentStatement("<summary>", docComment: true));
                    propertyDeclaration.Comments.Add(new CodeCommentStatement(property.Description, docComment: true));
                    propertyDeclaration.Comments.Add(new CodeCommentStatement("</summary>", docComment: true));
                    propertyDeclaration.CustomAttributes.Add(new CodeAttributeDeclaration(
                        new CodeTypeReference(typeof(DescriptionAttribute)),
                        new CodeAttributeArgument(new CodePrimitiveExpression(property.Description))));
                }

                type.Members.Add(fieldDeclaration);
                type.Members.Add(propertyDeclaration);

                const string ParseDuration = @"value.IndexOf('P') >= 0
                ? System.Xml.XmlConvert.ToTimeSpan(value)
                : System.TimeSpan.Parse(value, System.Globalization.CultureInfo.InvariantCulture)";
                var xmlPropertyDeclaration = format switch
                {
                    "date-time" => new CodeMemberProperty
                    {
                        GetStatements =
                        {
                            new CodeMethodReturnStatement(new CodeSnippetExpression(property.IsNullable
                                ? $"{property.FieldName}.HasValue ? {property.FieldName}.GetValueOrDefault().ToString(\"o\") : null"
                                : $"{property.FieldName}.ToString(\"o\")"))
                        },
                        SetStatements =
                        {
                            new CodeAssignStatement(
                                new CodeVariableReferenceExpression(property.FieldName),
                                new CodeSnippetExpression(property.IsNullable
                                    ? $"!string.IsNullOrEmpty(value) ? System.DateTimeOffset.Parse(value) : (System.DateTimeOffset?)null"
                                    : "System.DateTimeOffset.Parse(value)"))
                        }
                    },
                    "duration" => new CodeMemberProperty
                    {
                        GetStatements =
                        {
                            new CodeMethodReturnStatement(new CodeSnippetExpression(property.IsNullable
                                ? $"{property.FieldName}.HasValue ? System.Xml.XmlConvert.ToString({property.FieldName}.GetValueOrDefault()) : null"
                                : $"System.Xml.XmlConvert.ToString({property.FieldName})"))
                        },
                        SetStatements =
                        {
                            new CodeAssignStatement(
                                new CodeVariableReferenceExpression(property.FieldName),
                                new CodeSnippetExpression(property.IsNullable
                                    ? $"!string.IsNullOrEmpty(value) ? ({ParseDuration}) : (System.TimeSpan?)null"
                                    : ParseDuration))
                        }
                    },
                    _ => null
                };
                if (xmlPropertyDeclaration is not null)
                {
                    xmlPropertyDeclaration.Name = $"{property.PropertyName}Xml";
                    xmlPropertyDeclaration.Attributes = MemberAttributes.Public | MemberAttributes.Final;
                    xmlPropertyDeclaration.Type = new CodeTypeReference(typeof(string));
                    if (isDuration)
                        SerializeProxy<DataMemberAttribute>(propertyDeclaration, xmlPropertyDeclaration);
                    xmlPropertyDeclaration.CustomAttributes.Add(new(
                        new CodeTypeReference(typeof(BrowsableAttribute)),
                        new CodeAttributeArgument(new CodePrimitiveExpression(false))));
                    xmlPropertyDeclaration.CustomAttributes.Add(new(
                        new CodeTypeReference(typeof(EditorBrowsableAttribute)),
                        new CodeAttributeArgument(new CodeFieldReferenceExpression(
                            new CodeTypeReferenceExpression(typeof(EditorBrowsableState)),
                            nameof(EditorBrowsableState.Never)))));
                    xmlPropertyDeclaration.CustomAttributes.Add(new(
                        new CodeTypeReference(typeof(XmlElementAttribute)),
                        new CodeAttributeArgument(new CodePrimitiveExpression(property.PropertyName))));
                    type.Members.Add(xmlPropertyDeclaration);
                }
            }

            var copyConstructor = new CodeConstructor { Attributes = MemberAttributes.Family };
            var copyParameter = new CodeParameterDeclarationExpression(Model.ClassName, "other");
            copyConstructor.Parameters.Add(copyParameter);
            if (Model.BaseClass != null)
            {
                type.BaseTypes.Add(Model.BaseClassName);
                copyConstructor.BaseConstructorArgs.Add(new CodeVariableReferenceExpression(copyParameter.Name));
            }
            foreach (var property in Model.Properties)
            {
                copyConstructor.Statements.Add(new CodeAssignStatement(
                    new CodeVariableReferenceExpression(property.FieldName),
                    new CodeFieldReferenceExpression(new CodeVariableReferenceExpression(copyParameter.Name), property.FieldName)));
            }
            type.Members.Add(defaultConstructor);
            type.Members.Add(copyConstructor);

            if (Model.GenerateJsonMethods && !Model.IsAbstract)
            {
                const string CombinatorMethodName = "Generate";
                var combinatorMethod = new CodeMemberMethod
                {
                    Name = CombinatorMethodName,
                    Attributes = MemberAttributes.Public | MemberAttributes.Final,
                    ReturnType = new CodeTypeReference(typeof(IObservable<>))
                    {
                        TypeArguments = { new CodeTypeReference(Model.ClassName) }
                    }
                };
                combinatorMethod.Statements.Add(new CodeMethodReturnStatement(
                    new CodeMethodInvokeExpression(
                        new CodeMethodReferenceExpression(
                            new CodeTypeReferenceExpression("System.Reactive.Linq.Observable"),
                            "Defer"),
                        new CodeSnippetExpression(
                            @$"() => System.Reactive.Linq.Observable.Return(new {Model.ClassName}(this))"))));

                var genericTypeParameter = new CodeTypeParameter("TSource");
                var genericSourceParameter = new CodeParameterDeclarationExpression(new CodeTypeReference(typeof(IObservable<>))
                {
                    TypeArguments = { new CodeTypeReference(genericTypeParameter) }
                }, "source");
                var genericCombinatorMethod = new CodeMemberMethod
                {
                    Name = CombinatorMethodName,
                    Attributes = MemberAttributes.Public | MemberAttributes.Final,
                    TypeParameters = { genericTypeParameter },
                    Parameters = { genericSourceParameter },
                    ReturnType = new CodeTypeReference(typeof(IObservable<>))
                    {
                        TypeArguments = { new CodeTypeReference(Model.ClassName) }
                    }
                };
                genericCombinatorMethod.Statements.Add(new CodeMethodReturnStatement(
                    new CodeMethodInvokeExpression(
                        new CodeMethodReferenceExpression(
                            new CodeTypeReferenceExpression("System.Reactive.Linq.Observable"),
                            "Select"),
                        new CodeVariableReferenceExpression(genericSourceParameter.Name),
                        new CodeSnippetExpression(
                            @$"_ => new {Model.ClassName}(this)"))));

                type.Members.Add(combinatorMethod);
                type.Members.Add(genericCombinatorMethod);
                type.CustomAttributes.Add(new CodeAttributeDeclaration(
                    new CodeTypeReference("Bonsai.WorkflowElementCategoryAttribute"),
                    new CodeAttributeArgument(new CodeFieldReferenceExpression(
                        new CodeTypeReferenceExpression("Bonsai.ElementCategory"),
                        "Source"))));
                type.CustomAttributes.Add(new CodeAttributeDeclaration(
                    new CodeTypeReference("Bonsai.CombinatorAttribute"),
                    new CodeAttributeArgument("MethodName", new CodePrimitiveExpression(CombinatorMethodName))));
            }

            const string PrintMembersMethodName = "PrintMembers";
            const string AppendMethodName = nameof(StringBuilder.Append);
            var stringBuilderParameter = new CodeParameterDeclarationExpression(typeof(StringBuilder), "stringBuilder");
            var stringBuilderVariable = new CodeVariableReferenceExpression(stringBuilderParameter.Name);
            var printMembersMethod = new CodeMemberMethod
            {
                Name = PrintMembersMethodName,
                Attributes = Model.BaseClass != null
                    ? MemberAttributes.Family | MemberAttributes.Override
                    : MemberAttributes.Family,
                Parameters = { stringBuilderParameter },
                ReturnType = new CodeTypeReference(typeof(bool))
            };
            if (Model.BaseClass != null && propertyCount == 0)
            {
                printMembersMethod.Statements.Add(new CodeMethodReturnStatement(
                    new CodeMethodInvokeExpression(new CodeBaseReferenceExpression(), PrintMembersMethodName, stringBuilderVariable)));
            }
            else
            {
                if (Model.BaseClass != null)
                {
                    printMembersMethod.Statements.Add(new CodeConditionStatement(
                        new CodeMethodInvokeExpression(new CodeBaseReferenceExpression(), PrintMembersMethodName, stringBuilderVariable),
                        new CodeExpressionStatement(
                            new CodeMethodInvokeExpression(stringBuilderVariable, AppendMethodName, new CodePrimitiveExpression(", ")))));
                }

                var propertyIndex = 0;
                foreach (var property in Model.Properties)
                {
                    printMembersMethod.Statements.Add(new CodeMethodInvokeExpression(
                        stringBuilderVariable,
                        AppendMethodName,
                        new CodeSnippetExpression(
                            $"\"{property.PropertyName} = \" + {property.FieldName}" +
                            (++propertyIndex < propertyCount ? " + \", \"" : string.Empty))));
                }
                printMembersMethod.Statements.Add(new CodeMethodReturnStatement(new CodePrimitiveExpression(propertyCount > 0)));
            }

            type.Members.Add(printMembersMethod);
            if (Model.BaseClass == null)
            {
                var toStringMethod = new CodeMemberMethod
                {
                    Name = nameof(ToString),
                    Attributes = MemberAttributes.Public | MemberAttributes.Override,
                    ReturnType = new CodeTypeReference(typeof(string)),
                    Statements =
                    {
                        new CodeVariableDeclarationStatement(
                            stringBuilderParameter.Type,
                            stringBuilderParameter.Name,
                            new CodeObjectCreateExpression(stringBuilderParameter.Type)),
                        new CodeMethodInvokeExpression(
                            stringBuilderVariable,
                            AppendMethodName,
                            new CodePropertyReferenceExpression(
                                new CodeMethodInvokeExpression(null, nameof(GetType)),
                                nameof(Type.Name))),
                        new CodeMethodInvokeExpression(stringBuilderVariable, AppendMethodName, new CodePrimitiveExpression(" { ")),
                        new CodeConditionStatement(
                            new CodeMethodInvokeExpression(null, printMembersMethod.Name, stringBuilderVariable),
                            new CodeExpressionStatement(
                                new CodeMethodInvokeExpression(stringBuilderVariable, AppendMethodName, new CodePrimitiveExpression(" ")))),
                        new CodeMethodInvokeExpression(stringBuilderVariable, AppendMethodName, new CodePrimitiveExpression("}")),
                        new CodeMethodReturnStatement(
                            new CodeMethodInvokeExpression(stringBuilderVariable, nameof(ToString)))
                    }
                };
                type.Members.Add(toStringMethod);
            }
        }

        private void BuildUnionAdapterConversionOperators(CodeTypeDeclaration type)
        {
            var conversions = Model.GetUnionAdapters().Select(adapter =>
@$"    public static implicit operator {Model.ClassName}({adapter.ValueTypeName} value)
    {{
        return new {adapter.TypeName}(value);
    }}").ToList();
            if (conversions.Count > 0)
            {
                var separator = Environment.NewLine + Environment.NewLine;
                type.Members.Add(new CodeSnippetTypeMember(string.Join(separator, conversions)));
            }
        }

        private void BuildDefaultValueInitializer(
            CodeStatementCollection statements,
            CodeExpression target,
            JsonSchema schema,
            JContainer value)
        {
            var actualSchema = schema.ActualTypeSchema;
            if (value is JArray items)
            {
                if (actualSchema.Item is not JsonSchema itemSchema)
                    return;

                var itemType = ResolveType(itemSchema);
                for (int i = 0; i < items.Count; i++)
                {
                    var itemTarget = actualSchema.UniqueItems
                        ? null
                        : new CodeIndexerExpression(target, new CodePrimitiveExpression(i));
                    BuildDefaultValue(statements, itemSchema, itemType, items[i], itemTarget, item =>
                        new CodeExpressionStatement(new CodeMethodInvokeExpression(target, "Add", item)));
                }
            }
            else if (value is JObject entries && actualSchema.IsDictionary)
            {
                if (actualSchema.AdditionalPropertiesSchema is not JsonSchema valueSchema)
                    return;

                var valueType = ResolveType(valueSchema);
                var keySchema = actualSchema.ExtensionData?.TryGetValue(
                    JsonSchemaExtensions.PropertyNamesSchema,
                    out var propertyNames) is true ? propertyNames as JsonSchema : null;
                foreach (var entry in entries.Properties())
                {
                    var key = keySchema is null
                        ? new CodePrimitiveExpression(entry.Name)
                        : GetDefaultValueExpression(keySchema, ResolveType(keySchema), entry.Name);
                    if (key is null)
                        continue;

                    var entryTarget = new CodeIndexerExpression(target, key);
                    BuildDefaultValue(statements, valueSchema, valueType, entry.Value, entryTarget, entryValue =>
                        new CodeExpressionStatement(new CodeMethodInvokeExpression(target, "Add", key, entryValue)));
                }
            }
            else if (value is JObject members)
            {
                var memberSchemaProperties = actualSchema.ActualProperties;
                foreach (var member in members.Properties())
                {
                    if (!memberSchemaProperties.TryGetValue(member.Name, out JsonSchemaProperty? memberSchema))
                        continue;

                    var memberProperty = new PropertyModel(Model, memberSchema, Model.Resolver, Settings);
                    var memberTarget = new CodePropertyReferenceExpression(target, memberProperty.PropertyName);
                    BuildDefaultValue(statements, memberSchema, memberProperty.Type, member.Value, memberTarget, memberValue =>
                        new CodeAssignStatement(memberTarget, memberValue));
                }
            }
        }

        private void BuildDefaultValue(
            CodeStatementCollection statements,
            JsonSchema schema,
            string type,
            JToken value,
            CodeExpression? target,
            Func<CodeExpression, CodeStatement> store)
        {
            if (value is JContainer container)
            {
                if (target is null)
                    return;

                statements.Add(store(new CodeObjectCreateExpression(type)));
                BuildDefaultValueInitializer(statements, target, schema, container);
            }
            else if (value is JValue jsonValue &&
                GetDefaultValueExpression(schema, type, jsonValue.Value) is CodeExpression defaultValue)
            {
                statements.Add(store(defaultValue));
            }
        }

        private CodeExpression? GetDefaultValueExpression(JsonSchema schema, string type, object? value)
        {
            if (value is null)
                return new CodePrimitiveExpression(null);

            var schemaDefault = schema.Default;
            try
            {
                schema.Default = value;
                var defaultValue = Settings.ValueGenerator.GetDefaultValue(
                    schema,
                    schema.IsNullable(Settings.SchemaType),
                    type,
                    string.Empty,
                    Settings.GenerateDefaultValues,
                    Model.Resolver);
                if (!string.IsNullOrEmpty(defaultValue))
                    return new CodeSnippetExpression(defaultValue);
            }
            finally { schema.Default = schemaDefault; }

            return IsNullablePrimitive(type) ? new CodePrimitiveExpression(value) : null;
        }

        private CodeExpression? GetTupleValueExpression(JsonSchema schema, CodeTypeReference type, JArray value)
        {
            var itemSchemas = schema.ActualTypeSchema.Items.ToList();
            if (value.Count != itemSchemas.Count)
                return null;

            var items = new CodeExpression[itemSchemas.Count];
            for (int i = 0; i < items.Length; i++)
            {
                if (value[i] is not JValue item ||
                    GetDefaultValueExpression(itemSchemas[i], ResolveType(itemSchemas[i]), item.Value) is not CodeExpression itemValue)
                    return null;
                items[i] = itemValue;
            }

            return new CodeObjectCreateExpression(type, items);
        }

        static bool IsTuple(JsonSchema schema)
        {
            return schema.ActualTypeSchema.Items.Count > 0;
        }

        private string ResolveType(JsonSchema schema)
        {
            return Model.Resolver.Resolve(schema, schema.IsNullable(Settings.SchemaType), string.Empty);
        }

        static void SerializeProxy<TAttribute>(CodeTypeMember property, CodeTypeMember proxy)
            where TAttribute : Attribute
        {
            var attributes = property.CustomAttributes;
            for (int i = 0; i < attributes.Count; i++)
            {
                if (attributes[i].AttributeType.BaseType == typeof(TAttribute).FullName)
                {
                    proxy.CustomAttributes.Add(attributes[i]);
                    attributes.RemoveAt(i);
                    return;
                }
            }
        }

        static string FormatDateTime(object value) => value switch
        {
            DateTime dateTime when dateTime.Kind == DateTimeKind.Local => dateTime.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
            DateTime dateTime => dateTime.ToString("o", CultureInfo.InvariantCulture),
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("o", CultureInfo.InvariantCulture),
            _ => (string)value
        };

        static bool IsNullablePrimitive(PropertyModel property)
        {
            return IsNullablePrimitive(ResolvePropertyType(property));
        }

        static bool IsNullablePrimitive(string propertyType)
        {
            return propertyType == "string" ||
                propertyType.EndsWith('?') && PrimitiveTypes.ContainsKey(propertyType.TrimEnd('?'));
        }

        static string ResolvePropertyType(PropertyModel property)
        {
            if (property.Type != "int")
                return property.Type;

            return property.Format switch
            {
                "uint8" => "byte",
                "int8" => "sbyte",
                "uint16" => "ushort",
                "int16" => "short",
                "uint32" => "uint",
                "int32" => "int",
                "uint64" => "ulong",
                "int64" => "long",
                _ => property.Type,
            };
        }

        static readonly Dictionary<string, string> PrimitiveTypes = new()
        {
            { "bool",    "System.Boolean" },
            { "byte",    "System.Byte" },
            { "sbyte",   "System.SByte" },
            { "char",    "System.Char" },
            { "decimal", "System.Decimal" },
            { "double",  "System.Double" },
            { "float",   "System.Single" },
            { "int",     "System.Int32" },
            { "uint",    "System.UInt32" },
            { "nint",    "System.IntPtr" },
            { "nuint",   "System.UIntPtr" },
            { "long",    "System.Int64" },
            { "ulong",   "System.UInt64" },
            { "short",   "System.Int16" },
            { "ushort",  "System.UInt16" },

            { "object",  "System.Object" },
            { "string",  "System.String" }
        };
    }
}
