using Esox.SharpAndRusty.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Esox.SharpAndRusty.Analyzers.Tests;

public class UnionInheritanceContractTests
{
    [Theory]
    [InlineData("Option<int>", "new Option<int>.None()", "Some", "None")]
    [InlineData("ExtendedResult<int, string>", "new ExtendedResult<int, string>.Success(1)", "Success", "Failure")]
    [InlineData("Either<int, string>", "new Either<int, string>.Left(1)", "Left", "Right")]
    [InlineData("Validation<int, string>", "new Validation<int, string>.Success(1)", "Success", "Failure")]
    public void ExternalRecord_CanCallBaseCopyConstructor_AndSwitchIsNotExhaustive(
        string unionType, string existingCase, string firstCase, string secondCase)
    {
        var source = $$"""
            using Esox.SharpAndRusty.Types;
            public sealed record Unexpected : {{unionType}}
            {
                public Unexpected() : base({{existingCase}}) { }
            }
            public static class Consumer
            {
                public static int Match({{unionType}} value) => value switch
                {
                    {{unionType}}.{{firstCase}} => 1,
                    {{unionType}}.{{secondCase}} => 2
                };
            }
            """;

        var platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        var references = platformAssemblies.Split(Path.PathSeparator)
            .Append(typeof(Option<>).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("ExternalUnionConsumer",
            [CSharpSyntaxTree.ParseText(source)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var diagnostics = compilation.GetDiagnostics();
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "CS8509");
    }
}
