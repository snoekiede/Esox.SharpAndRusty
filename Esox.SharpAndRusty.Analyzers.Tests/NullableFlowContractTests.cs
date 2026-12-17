using System.Collections.Immutable;
using Esox.SharpAndRusty.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Esox.SharpAndRusty.Analyzers.Tests;

public class NullableFlowContractTests
{
    [Fact]
    public void TryGet_RespectsGenericPayloadNullability()
    {
        const string source = """
            #nullable enable
            using Esox.SharpAndRusty.Types;
            class Consumer
            {
                void NonNullable(Result<string, string> r, ExtendedResult<string, string> e, Validation<string, string> v, Either<string, string> b)
                {
                    if (r.TryGetValue(out var a)) _ = a.Length;
                    if (r.TryGetError(out var c)) _ = c.Length;
                    if (e.TryGetValue(out var d)) _ = d.Length;
                    if (e.TryGetError(out var f)) _ = f.Length;
                    if (v.TryGetValue(out var g)) _ = g.Length;
                    if (b.TryGetLeft(out var h)) _ = h.Length;
                    if (b.TryGetRight(out var i)) _ = i.Length;
                }
                void Nullable(Result<string?, string?> r, ExtendedResult<string?, string?> e, Validation<string?, string> v, Either<string?, string?> b)
                {
                    if (r.TryGetValue(out var a)) _ = a.Length; // nullable
                    if (r.TryGetError(out var c)) _ = c.Length; // nullable
                    if (e.TryGetValue(out var d)) _ = d.Length; // nullable
                    if (e.TryGetError(out var f)) _ = f.Length; // nullable
                    if (v.TryGetValue(out var g)) _ = g.Length; // nullable
                    if (b.TryGetLeft(out var h)) _ = h.Length; // nullable
                    if (b.TryGetRight(out var i)) _ = i.Length; // nullable
                }
            }
            """;

        var platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        var references = platformAssemblies.Split(Path.PathSeparator)
            .Append(typeof(Result<,>).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var tree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create("NullableFlowConsumer", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var diagnostics = compilation.GetDiagnostics();
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var warnings = diagnostics.Where(diagnostic => diagnostic.Id == "CS8602").ToArray();
        Assert.Equal(7, warnings.Length);
        var lines = source.Split('\n');
        Assert.All(warnings, warning =>
            Assert.Contains("// nullable", lines[warning.Location.GetLineSpan().StartLinePosition.Line]));
    }
}
