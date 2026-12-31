using System.Reflection;
using System.Runtime.Intrinsics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LookupNetworks.Compiler.Tests.Code;

internal delegate void Classify(ReadOnlySpan<Vector256<ulong>> inputs, Span<int> classes);

internal static class CSharpCompiler
{
    private static readonly MetadataReference[] References = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
        .ToArray();

    // Every warning counts as an error, because generated code should not add any to the project that uses it.
    internal static Classify Compile(string code, string typeName)
    {
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithOptimizationLevel(OptimizationLevel.Release)
            .WithGeneralDiagnosticOption(ReportDiagnostic.Error);
        var compilation = CSharpCompilation.Create(typeName, [CSharpSyntaxTree.ParseText(code)], References, options);
        using var assembly = new MemoryStream();
        var result = compilation.Emit(assembly);
        Assert.IsTrue(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        var type = Assembly.Load(assembly.ToArray()).GetType(typeName, throwOnError: true)!;
        return type.GetMethod(nameof(Classify))!.CreateDelegate<Classify>();
    }
}
