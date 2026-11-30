using System.Reflection;
using Basic.Reference.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bonsai.Sgen.Tests
{
    internal static class CompilerTestHelper
    {
        public static byte[] CompileFromSource(params string[] code)
        {
            return CompileFromSource(nameof(CompilerTestHelper), code);
        }

        static byte[] CompileFromSource(string assemblyName, string[] code)
        {
            var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp5);
            var syntaxTrees = Array.ConvertAll(code, text => CSharpSyntaxTree.ParseText(text, options));
            var serializerDependencies = new[]
            {
                typeof(YamlDotNet.Core.Parser).Assembly.Location,
                typeof(Newtonsoft.Json.JsonConvert).Assembly.Location,
                typeof(System.Reactive.Linq.Observable).Assembly.Location,
                typeof(Combinator).Assembly.Location,
                typeof(Runtime.IUnionAdapter).Assembly.Location,
                typeof(Runtime.Json.JsonSerializerBase).Assembly.Location,
                typeof(Runtime.Yaml.YamlSerializerBase).Assembly.Location,
                typeof(CompilerTestHelper).Assembly.Location
            };
            var assemblyReferences = serializerDependencies.Select(path => MetadataReference.CreateFromFile(path)).ToList();
            assemblyReferences.AddRange(Net80.References.All);

            var compilation = CSharpCompilation.Create(
                assemblyName,
                syntaxTrees: syntaxTrees,
                references: assemblyReferences,
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            using var memoryStream = new MemoryStream();
            var result = compilation.Emit(memoryStream);
            if (!result.Success)
            {
                var errorMessages = (from diagnostic in result.Diagnostics
                                     where diagnostic.IsWarningAsError || diagnostic.Severity == DiagnosticSeverity.Error
                                     select $"{diagnostic.Id}: {diagnostic.GetMessage()}")
                                     .ToList();
                Assert.Fail(string.Join(Environment.NewLine, errorMessages));
            }
            return memoryStream.ToArray();
        }

        public static Assembly CompileToAssembly(params string[] code)
        {
            return Assembly.Load(CompileFromSource(code));
        }

        public static Assembly CompileToNamedAssembly(string assemblyName, params string[] code)
        {
            return Assembly.Load(CompileFromSource(assemblyName, code));
        }

        public static IDisposable ResolveAssembly(Assembly assembly)
        {
            var assemblyName = assembly.GetName().Name;
            Assembly? Resolve(object? sender, ResolveEventArgs e) =>
                new AssemblyName(e.Name).Name == assemblyName ? assembly : null;

            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            return System.Reactive.Disposables.Disposable.Create(() => AppDomain.CurrentDomain.AssemblyResolve -= Resolve);
        }
    }
}
