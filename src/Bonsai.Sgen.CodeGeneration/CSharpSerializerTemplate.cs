using System.CodeDom;
using System.CodeDom.Compiler;
using System.Xml.Serialization;
using NJsonSchema;

namespace Bonsai.Sgen.CodeGeneration
{
    internal abstract class CSharpSerializerTemplate : CSharpCodeDomTemplate
    {
        public CSharpSerializerTemplate(
            IEnumerable<CSharpClassCodeArtifact> modelTypes,
            CodeDomProvider provider,
            CodeGeneratorOptions options,
            CSharpCodeDomGeneratorSettings settings)
            : base(provider, options, settings)
        {
            ModelTypes = modelTypes;
        }

        public IEnumerable<CSharpClassCodeArtifact> ModelTypes { get; }

        public abstract string BaseTypeName { get; }

        public abstract string Summary { get; }

        public override void BuildType(CodeTypeDeclaration type)
        {
            type.Comments.Add(new CodeCommentStatement("<summary>", docComment: true));
            type.Comments.Add(new CodeCommentStatement(Summary, docComment: true));
            type.Comments.Add(new CodeCommentStatement("</summary>", docComment: true));
            type.BaseTypes.Add(new CodeTypeReference(BaseTypeName));
            type.Members.Add(new CodeSnippetTypeMember(string.Join(Environment.NewLine + Environment.NewLine,
                ModelTypes.Select(modelType =>
@$"    public System.IObservable<string> Process(System.IObservable<{modelType.TypeName}> source)
    {{
        return Process<{modelType.TypeName}>(source);
    }}"))));
        }
    }

    internal abstract class CSharpDeserializerTemplate : CSharpCodeDomTemplate
    {
        readonly JsonSchema _schema;

        public CSharpDeserializerTemplate(
            JsonSchema schema,
            IEnumerable<CSharpClassCodeArtifact> modelTypes,
            CodeDomProvider provider,
            CodeGeneratorOptions options,
            CSharpCodeDomGeneratorSettings settings)
            : base(provider, options, settings)
        {
            _schema = schema ?? throw new ArgumentNullException(nameof(schema));
            ModelTypes = modelTypes;
        }

        public IEnumerable<CSharpClassCodeArtifact> ModelTypes { get; }

        public abstract string BaseTypeName { get; }

        public abstract string Summary { get; }

        public override void BuildType(CodeTypeDeclaration type)
        {
            type.Comments.Add(new CodeCommentStatement("<summary>", docComment: true));
            type.Comments.Add(new CodeCommentStatement(Summary, docComment: true));
            type.Comments.Add(new CodeCommentStatement("</summary>", docComment: true));
            type.BaseTypes.Add(new CodeTypeReference(BaseTypeName));
            foreach (var modelType in ModelTypes)
            {
                type.CustomAttributes.Add(new CodeAttributeDeclaration(
                    new CodeTypeReference(typeof(XmlIncludeAttribute)),
                    new CodeAttributeArgument(new CodeTypeOfExpression(
                        new CodeTypeReference(
                            "Bonsai.Expressions.TypeMapping",
                            new CodeTypeReference(modelType.TypeName))))));
            }

            var defaultType = ModelTypes.FirstOrDefault(
                modelType => modelType.Model.Schema == _schema,
                ModelTypes.First());

            type.Members.Add(new CodeSnippetTypeMember(
@$"    public {TypeName}()
    {{
        Type = new Bonsai.Expressions.TypeMapping<{defaultType.TypeName}>();
    }}"));
        }
    }
}
