using System.CodeDom;
using System.CodeDom.Compiler;
using Bonsai.Sgen.Runtime;

namespace Bonsai.Sgen.CodeGeneration
{
    internal class CSharpUnionAdapterTemplate : CSharpCodeDomTemplate
    {
        public CSharpUnionAdapterTemplate(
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
            var valueSchema = Model.Schema.Properties[JsonSchemaExtensions.UnionAdapterValueProperty];
            var valueTypeName = Model.Resolver.Resolve(valueSchema, false, JsonSchemaExtensions.UnionAdapterValueProperty);
            type.TypeAttributes = (type.TypeAttributes & ~System.Reflection.TypeAttributes.VisibilityMask) |
                System.Reflection.TypeAttributes.NotPublic |
                System.Reflection.TypeAttributes.Sealed;
            type.BaseTypes.Add(Model.BaseClassName);
            type.BaseTypes.Add(new CodeTypeReference(typeof(IUnionAdapter<>).FullName!, new CodeTypeReference(valueTypeName)));

            type.Members.Add(new CodeSnippetTypeMember(
@$"    private {valueTypeName} _value;

    internal {TypeName}({valueTypeName} value)
    {{
        _value = value;
    }}

    public {valueTypeName} {JsonSchemaExtensions.UnionAdapterValueProperty}
    {{
        get {{ return _value; }}
    }}

    object {typeof(IUnionAdapter).FullName}.{JsonSchemaExtensions.UnionAdapterValueProperty}
    {{
        get {{ return _value; }}
    }}

    protected override bool PrintMembers(System.Text.StringBuilder stringBuilder)
    {{
        if (base.PrintMembers(stringBuilder))
        {{
            stringBuilder.Append("", "");
        }}
        stringBuilder.Append(""{JsonSchemaExtensions.UnionAdapterValueProperty} = "" + _value);
        return true;
    }}"));
        }
    }
}
