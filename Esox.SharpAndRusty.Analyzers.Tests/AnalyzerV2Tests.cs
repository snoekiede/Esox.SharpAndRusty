using System.Collections.Immutable;
using Esox.SharpAndRusty.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Esox.SharpAndRusty.Analyzers.Tests;

public class AnalyzerV2Tests
{
    private const string Prefix = "using System; using System.Threading.Tasks; using Esox.SharpAndRusty.Types; ";

    [Theory]
    [InlineData("await task;", "task")]
    [InlineData("await Property;", "Property")]
    [InlineData("await (Get()).ConfigureAwait(false);", "Get")]
    [InlineData("await valueTask.ConfigureAwait(false);", "valueTask")]
    [InlineData("await custom;", "custom")]
    [InlineData("await custom.ConfigureAwait(false);", "ConfigureAwait")]
    public async Task AwaitedExpressions_ReportExactlyOnce(string statement, string name)
    {
        var source = Prefix + """
                              using System.Runtime.CompilerServices;
                              class C {
                                Task<Result<int,string>> Property => Get();
                                Task<Result<int,string>> Get() => Task.FromResult(Result<int,string>.Ok(1));
                                struct Custom {
                                  public TaskAwaiter<Result<int,string>> GetAwaiter() => Task.FromResult(Result<int,string>.Ok(1)).GetAwaiter();
                                  public Custom ConfigureAwait(bool flag) => this;
                                }
                                async Task Run(Task<Result<int,string>> task, ValueTask<Result<int,string>> valueTask, Custom custom) { STATEMENT }
                              }
                              """.Replace("STATEMENT", statement);
        var document = CreateDocument(source);
        var diagnostics = await Analyze(document);
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("ESOX1001", diagnostic.Id);
        Assert.Contains(name, diagnostic.GetMessage());
        Assert.Empty((await document.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public async Task AwaitedResultsThatAreUsed_DoNotReport()
    {
        var document = CreateDocument(Prefix + "class C { async Task Run(Task<Result<int,string>> task) { var x = await task; _ = await task; } }");
        Assert.Empty(await Analyze(document));
    }

    [Theory]
    [InlineData("Result<int,string>", "ESOX1001")]
    [InlineData("ExtendedResult<int,string>", "ESOX1001")]
    [InlineData("Validation<int,string>", "ESOX1001")]
    [InlineData("Either<int,string>", "ESOX1001")]
    [InlineData("Option<int>", "ESOX1002")]
    public async Task VoidExpressionBodies_ReportDiscardedResults(string type, string diagnosticId)
    {
        var source = Prefix + $$"""
                              using System.Collections.Generic;
                              class C {
                                {{type}} Get(int n) => throw new Exception();
                                C() => Get(4);
                                ~C() => Get(5);
                                int Property { set => Get(value); }
                                void Method() => Get(1);
                                void Run() {
                                  void Local() => Get(2);
                                  Action action = () => Get(3);
                                  Action<int> actionWithParameter = x => Get(x);
                                  new List<int>().ForEach(x => Get(x));
                                }
                              }
                              """;
        var document = CreateDocument(source);
        var compilation = (await document.Project.GetCompilationAsync())!;
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        var diagnostics = await Analyze(document);
        var expectedPositions = new[]
        {
            source.IndexOf("Get(1)", StringComparison.Ordinal),
            source.IndexOf("Get(2)", StringComparison.Ordinal),
            source.IndexOf("Get(3)", StringComparison.Ordinal),
            source.IndexOf("Get(4)", StringComparison.Ordinal),
            source.IndexOf("Get(5)", StringComparison.Ordinal),
            source.IndexOf("Get(value)", StringComparison.Ordinal),
            source.IndexOf("Get(x)", StringComparison.Ordinal),
            source.LastIndexOf("Get(x)", StringComparison.Ordinal)
        };
        Assert.Equal(expectedPositions.OrderBy(position => position), diagnostics.Select(d => d.Location.SourceSpan.Start).OrderBy(position => position));
        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal(diagnosticId, diagnostic.Id);
            Assert.StartsWith("Get(", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        });
    }

    [Fact]
    public async Task ValueReturningExpressionBodies_AreUsed()
    {
        var source = Prefix + """
                              using System.Linq.Expressions;
                              class C {
                                Result<int,string> Get() => Result<int,string>.Ok(1);
                                Result<int,string> Method() => Get();
                                Result<int,string> Property => Get();
                                void Run() {
                                  Result<int,string> Local() => Get();
                                  Func<Result<int,string>> value = () => Get();
                                  Expression<Func<Result<int,string>>> expression = () => Get();
                                  _ = Get();
                                }
                              }
                              """;
        var document = CreateDocument(source);
        Assert.Empty((await document.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await Analyze(document));
    }

    [Fact]
    public async Task AsyncExpressionBodies_ReportOnlyDiscardedAwaitedResults()
    {
        var source = Prefix + """
                              class C {
                                Task<Result<int,string>> Get() => Task.FromResult(Result<int,string>.Ok(1));
                                async Task Method() => await Get();
                                async void Event() => await Get().ConfigureAwait(false);
                                async Task<Result<int,string>> Returned() => await Get();
                                void Run() {
                                  Func<Task> ignored = async () => await Get();
                                  Action action = async () => await Get();
                                  Func<Task<Result<int,string>>> returned = async () => await Get();
                                }
                              }
                              """;
        var document = CreateDocument(source);
        Assert.Empty((await document.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        var diagnostics = await Analyze(document);
        var expectedPositions = new[]
        {
            source.IndexOf("async Task Method() => await Get()", StringComparison.Ordinal) + "async Task Method() => await ".Length,
            source.IndexOf("async void Event() => await Get()", StringComparison.Ordinal) + "async void Event() => await ".Length,
            source.IndexOf("Func<Task> ignored = async () => await Get()", StringComparison.Ordinal) + "Func<Task> ignored = async () => await ".Length,
            source.IndexOf("Action action = async () => await Get()", StringComparison.Ordinal) + "Action action = async () => await ".Length
        };
        Assert.Equal(expectedPositions.OrderBy(position => position), diagnostics.Select(d => d.Location.SourceSpan.Start).OrderBy(position => position));
        Assert.All(diagnostics, diagnostic =>
        {
            Assert.Equal("ESOX1001", diagnostic.Id);
            Assert.Equal("Get()", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        });
    }

    [Theory]
    [InlineData("new System.Collections.Generic.List<int>().ForEach(x => Get());")]
    [InlineData("Action action; action = () => Get();")]
    [InlineData("await Execute(async () => await GetAsync());")]
    public async Task ExpressionBodyDiagnostic_DoesNotOfferFixForEnclosingStatement(string body)
    {
        var source = Prefix + "class C { Result<int,string> Get() => Result<int,string>.Ok(1); Task<Result<int,string>> GetAsync() => Task.FromResult(Get()); Task Execute(Func<Task> action) => action(); async Task Run() { " + body + " } }";
        var document = CreateDocument(source);
        Assert.Empty((await document.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        var diagnostic = Assert.Single(await Analyze(document));
        Assert.Empty(await GetActions(document, diagnostic));
    }

    [Fact]
    public async Task StrictUnwrap_IsOptInAndTargetsLibraryMethods()
    {
        var source = Prefix + """
                              using Esox.SharpAndRusty.Extensions;
                              class C {
                                void M(Result<int,string> result, ExtendedResult<int,string> extended, Other other) {
                                  result.Unwrap(); result.Expect("message"); extended.Unwrap(); extended.Expect("message");
                                  ResultExtensions.Unwrap(result); ExtendedResultExtensions.Expect(extended, "message");
                                  other.Unwrap(); other.Expect("message");
                                }
                              }
                              class Other { public void Unwrap() {} public void Expect(string s) {} }
                              """;
        var disabled = CreateDocument(source);
        Assert.Empty(await Analyze(disabled));
        var enabled = CreateDocument(source, strict: true);
        var compilation = (await enabled.Project.GetCompilationAsync())!;
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        var diagnostics = await Analyze(enabled);
        Assert.Equal(6, diagnostics.Count(d => d.Id == "ESOX1004"));
        Assert.Equal(6, diagnostics.Length);
    }

    [Theory]
    [InlineData("Result<int,string>", "Result<int,string>.Ok(1)")]
    [InlineData("ExtendedResult<int,string>", "ExtendedResult<int,string>.Ok(1)")]
    [InlineData("Either<int,string>", "new Either<int,string>.Left(1)")]
    [InlineData("Validation<int,string>", "new Validation<int,string>.Success(1)")]
    [InlineData("Option<int>", "new Option<int>.Some(1)")]
    public async Task MatchFix_CompilesForEachType(string type, string value)
    {
        var source = Prefix + $"class C {{ {type} Get() => {value}; void Run() {{ Get(); }} }}";
        var document = CreateDocument(source);
        var diagnostic = Assert.Single(await Analyze(document));
        var fixedDocument = await ApplyFix(document, diagnostic, "Scaffold Match handling");
        var text = (await fixedDocument.GetTextAsync()).ToString();
        Assert.Contains("NotImplementedException", text);
        if (type.StartsWith("Validation", StringComparison.Ordinal))
        {
            Assert.Contains(".Match(", text);
            Assert.DoesNotContain(".Match<int>", text);
        }
        Assert.Empty((await fixedDocument.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await Analyze(fixedDocument));
    }

    [Fact]
    public async Task MatchFix_UsesGenericFallbackForOlderValidation()
    {
        var source = Prefix + """
                              namespace Esox.SharpAndRusty.Types {
                                public class Validation<T,E> {
                                  public TResult Match<TResult>(Func<T,TResult> success, Func<System.Collections.Immutable.ImmutableList<E>,TResult> failure) => throw new Exception();
                                }
                              }
                              class C { Validation<int,string> Get() => new(); void Run() { Get(); } }
                              """;
        var document = CreateDocument(source);
        var diagnostic = Assert.Single(await Analyze(document));
        var fixedDocument = await ApplyFix(document, diagnostic, "Scaffold Match handling");
        var text = (await fixedDocument.GetTextAsync()).ToString();
        Assert.Contains(".Match<int>", text);
        Assert.Empty((await fixedDocument.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await Analyze(fixedDocument));
    }

    [Fact]
    public async Task MatchFix_HandlesAwaitAndExistingNames()
    {
        var document = CreateDocument(Prefix + "class C { async Task Run(Task<Result<int,string>> task) { int value = 0, error = 0; await task; } }");
        var diagnostic = Assert.Single(await Analyze(document));
        var fixedDocument = await ApplyFix(document, diagnostic, "Scaffold Match handling");
        var text = (await fixedDocument.GetTextAsync()).ToString();
        Assert.Contains("await task", text);
        Assert.Contains("value1", text);
        Assert.Contains("error1", text);
        Assert.Empty((await fixedDocument.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await Analyze(fixedDocument));
    }

    [Fact]
    public async Task DiscardFix_PreservesAwaitAndComments()
    {
        var document = CreateDocument(Prefix + "class C { async Task Run(Task<Result<int,string>> task) { /* before */ await task.ConfigureAwait(false); // after\n } }");
        var diagnostic = Assert.Single(await Analyze(document));
        var fixedDocument = await ApplyFix(document, diagnostic, "Explicitly discard result");
        var text = (await fixedDocument.GetTextAsync()).ToString();
        Assert.Contains("/* before */", text);
        Assert.Contains("await task.ConfigureAwait(false)", text);
        Assert.Contains("// after", text);
        Assert.Empty((await fixedDocument.Project.GetCompilationAsync())!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(await Analyze(fixedDocument));
    }

    [Theory]
    [InlineData("int _ = 0; Get();")]
    [InlineData("Get(); int _ = 0;")]
    public async Task DiscardFix_IsNotOfferedWhenUnderscoreIsInScope(string body)
    {
        var document = CreateDocument(Prefix + $"class C {{ Result<int,string> Get() => Result<int,string>.Ok(1); void Run() {{ {body} }} }}");
        var diagnostic = Assert.Single(await Analyze(document));
        var actions = await GetActions(document, diagnostic);
        Assert.DoesNotContain(actions, action => action.Title == "Explicitly discard result");
    }

    private static Document CreateDocument(string source, bool strict = false)
    {
        var workspace = new AdhocWorkspace();
        var project = workspace.AddProject("Test", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.Preview))
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithSpecificDiagnosticOptions(strict ? ImmutableDictionary<string, ReportDiagnostic>.Empty.Add("ESOX1004", ReportDiagnostic.Warn) : ImmutableDictionary<string, ReportDiagnostic>.Empty));
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        project = project.AddMetadataReferences(paths.Select(path => MetadataReference.CreateFromFile(path)));
        project = project.AddMetadataReference(MetadataReference.CreateFromFile(typeof(Result<,>).Assembly.Location));
        return project.AddDocument("Test.cs", source);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(Document document) =>
        await (await document.Project.GetCompilationAsync())!.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new UnhandledResultAnalyzer())).GetAnalyzerDiagnosticsAsync();

    private static async Task<List<CodeAction>> GetActions(Document document, Diagnostic diagnostic)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
        await new UnhandledResultCodeFixProvider().RegisterCodeFixesAsync(context);
        return actions;
    }

    private static async Task<Document> ApplyFix(Document document, Diagnostic diagnostic, string title)
    {
        var action = Assert.Single(await GetActions(document, diagnostic), action => action.Title == title);
        var operation = Assert.Single((await action.GetOperationsAsync(CancellationToken.None)).OfType<ApplyChangesOperation>());
        return operation.ChangedSolution.GetDocument(document.Id)!;
    }
}
