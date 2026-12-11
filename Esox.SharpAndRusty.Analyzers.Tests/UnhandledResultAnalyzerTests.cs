using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Testing.Verifiers;
using Esox.SharpAndRusty.Analyzers;

namespace Esox.SharpAndRusty.Analyzers.Tests
{
    public class UnhandledResultAnalyzerTests
    {
        [Fact]
        public async Task UnhandledResult_ReportsDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public void TestMethod()
    {
        {|#0:GetResult()|};
    }
}";

            var expected = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Result", "int", "string", "GetResult");

            await VerifyAnalyzerAsync(test, expected);
        }

        [Theory]
        [InlineData("ExtendedResult<int, string>", "ExtendedResult", "int", "string")]
        [InlineData("Validation<int, string>", "Validation", "int", "string")]
        [InlineData("Either<int, string>", "Either", "int", "string")]
        public async Task UnhandledResultLikeType_ReportsDiagnostic(string type, string name, string a1, string a2)
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public " + type + @" GetValue() => default!;

    public void TestMethod()
    {
        {|#0:GetValue()|};
    }
}";

            var expected = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments(name, a1, a2, "GetValue");

            await VerifyAnalyzerAsync(test, expected);
        }

        [Fact]
        public async Task UnhandledOption_ReportsDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Option<int> GetOption() => new Option<int>.Some(42);

    public void TestMethod()
    {
        {|#0:GetOption()|};
    }
}";

            var expected = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdOption, DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("int", "GetOption");

            await VerifyAnalyzerAsync(test, expected);
        }

        [Fact]
        public async Task ResultAssignedToVariable_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public void TestMethod()
    {
        var result = GetResult();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task ResultReturned_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public Result<int, string> TestMethod()
    {
        return GetResult();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task ResultUsedInMatch_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public void TestMethod()
    {
        GetResult().Match(
            ok => System.Console.WriteLine(ok),
            err => System.Console.WriteLine(err));
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task ResultUsedAsArgument_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public void UseResult(Result<int, string> result) { }

    public void TestMethod()
    {
        UseResult(GetResult());
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task ResultUsedInPatternMatching_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public void TestMethod()
    {
        if (GetResult().TryGetValue(out var value))
        {
            System.Console.WriteLine(value);
        }
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task ResultUsedInSwitchExpression_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public void TestMethod()
    {
        var message = GetResult().IsSuccess ? ""Success"" : ""Failure"";
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task ResultExplicitlyDiscarded_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);

    public void TestMethod()
    {
        _ = GetResult();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task MultipleUnhandledResults_ReportsMultipleDiagnostics()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> GetResult() => Result<int, string>.Ok(42);
    public Option<string> GetOption() => new Option<string>.Some(""test"");

    public void TestMethod()
    {
        {|#0:GetResult()|};
        {|#1:GetOption()|};
    }
}";

            var expected1 = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Result", "int", "string", "GetResult");

            var expected2 = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdOption, DiagnosticSeverity.Warning)
                .WithLocation(1)
                .WithArguments("string", "GetOption");

            await VerifyAnalyzerAsync(test, expected1, expected2);
        }

        [Fact]
        public async Task ResultUsedInAwaitExpression_NoDiagnostic()
        {
            var test = @"
using System.Threading.Tasks;
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Task<Result<int, string>> GetResultAsync() => 
        Task.FromResult(Result<int, string>.Ok(42));

    public async Task TestMethod()
    {
        var result = await GetResultAsync();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Theory]
        [InlineData("Task")]
        [InlineData("ValueTask")]
        public async Task DiscardedAwaitedResult_ReportsDiagnostic(string taskType)
        {
            var test = @"
using System.Threading.Tasks;
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public " + taskType + @"<Result<int, string>> GetUserAsync() => default;

    public async Task TestMethod()
    {
        {|#0:GetUserAsync()|};
    }
}".Replace("{|#0:GetUserAsync()|};", "await {|#0:GetUserAsync()|};");

            var expected = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Result", "int", "string", "GetUserAsync");

            await VerifyAnalyzerAsync(test, expected);
        }

        [Fact]
        public async Task DiscardedAwaitedResultWithConfigureAwait_ReportsDiagnostic()
        {
            var test = @"
using System.Threading.Tasks;
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Task<Result<int, string>> GetUserAsync() => default!;

    public async Task TestMethod()
    {
        await {|#0:GetUserAsync()|}.ConfigureAwait(false);
    }
}";

            var expected = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Result", "int", "string", "GetUserAsync");

            await VerifyAnalyzerAsync(test, expected);
        }

        [Fact]
        public async Task ParenthesizedAwaitedResults_ReportsDiagnostics()
        {
            var test = @"
using System.Threading.Tasks;
using Esox.SharpAndRusty.Types;
public class TestClass
{
    public Task<Result<int, string>> GetUserAsync() => default!;
    public async Task TestMethod()
    {
        await ({|#0:GetUserAsync()|});
        await (({|#1:GetUserAsync()|}).ConfigureAwait(false));
        var used = await (GetUserAsync());
        _ = await (GetUserAsync());
    }
}";

            var expected = Enumerable.Range(0, 2).Select(i =>
                new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                    .WithLocation(i).WithArguments("Result", "int", "string", "GetUserAsync")).ToArray();
            await VerifyAnalyzerAsync(test, expected);
        }

        [Fact]
        public async Task UnrelatedResultType_DoesNotReportDiagnostic()
        {
            var test = @"
namespace OtherLibrary
{
    public class Result<T, E> { }
}

public class TestClass
{
    public OtherLibrary.Result<int, string> GetResult() => new();

    public void TestMethod()
    {
        GetResult();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Theory]
        [InlineData("ExtendedResult<int, string>")]
        [InlineData("Validation<int, string>")]
        [InlineData("Either<int, string>")]
        public async Task ResultLikeTypeAssignedToVariable_NoDiagnostic(string type)
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public " + type + @" GetValue() => default!;

    public void TestMethod()
    {
        var value = GetValue();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Theory]
        [InlineData("ExtendedResult<int, string>")]
        [InlineData("Validation<int, string>")]
        [InlineData("Either<int, string>")]
        public async Task ResultLikeTypeReturned_NoDiagnostic(string type)
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public " + type + @" GetValue() => default!;

    public " + type + @" TestMethod()
    {
        return GetValue();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Theory]
        [InlineData("ExtendedResult<int, string>")]
        [InlineData("Validation<int, string>")]
        [InlineData("Either<int, string>")]
        public async Task ResultLikeTypeUsedWithMatch_NoDiagnostic(string type)
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public " + type + @" GetValue() => default!;

    public void TestMethod()
    {
        GetValue().ToString();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Theory]
        [InlineData("ExtendedResult")]
        [InlineData("Validation")]
        [InlineData("Either")]
        public async Task UnrelatedResultLikeType_DoesNotReportDiagnostic(string type)
        {
            var test = @"
namespace OtherLibrary
{
    public class " + type + @"<T, E> { }
}

public class TestClass
{
    public OtherLibrary." + type + @"<int, string> GetValue() => new();

    public void TestMethod()
    {
        GetValue();
    }
}";

            await VerifyAnalyzerAsync(test);
        }

        [Fact]
        public async Task MultipleUnhandledResultLikeTypes_ReportsMultipleDiagnostics()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public ExtendedResult<int, string> GetExtended() => default!;
    public Validation<int, string> GetValidation() => default!;
    public Either<int, string> GetEither() => default!;

    public void TestMethod()
    {
        {|#0:GetExtended()|};
        {|#1:GetValidation()|};
        {|#2:GetEither()|};
    }
}";

            var expected0 = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("ExtendedResult", "int", "string", "GetExtended");
            var expected1 = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(1)
                .WithArguments("Validation", "int", "string", "GetValidation");
            var expected2 = new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdResult, DiagnosticSeverity.Warning)
                .WithLocation(2)
                .WithArguments("Either", "int", "string", "GetEither");

            await VerifyAnalyzerAsync(test, expected0, expected1, expected2);
        }

        [Fact]
        public async Task DefaultResult_ReportsDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public Result<int, string> A() => {|#0:default(Result<int, string>)|};
    public Result<int, string> B() => {|#1:default|};
    public Result<int, string> C() => {|#2:new Result<int, string>()|};
    public Result<int, string> D() => {|#3:new()|};
    public Result<int, string> E() => Result<int, string>.Ok(1);
}";

            var expected = Enumerable.Range(0, 4).Select(i =>
                new DiagnosticResult(UnhandledResultAnalyzer.DiagnosticIdDefaultResult, DiagnosticSeverity.Warning)
                    .WithLocation(i)
                    .WithArguments("Esox.SharpAndRusty.Types.Result<int, string>")).ToArray();

            await VerifyAnalyzerAsync(test, expected);
        }

        [Fact]
        public async Task DefaultOfOtherTypes_NoDiagnostic()
        {
            var test = @"
using Esox.SharpAndRusty.Types;

public class TestClass
{
    public int A() => default;
    public string? B() => default(string);
    public Option<int> C() => default!;
    public Result<int, string> D() => Result<int, string>.Err(""x"");
}";

            await VerifyAnalyzerAsync(test);
        }

        private static async Task VerifyAnalyzerAsync(string source, params DiagnosticResult[] expected)
        {
            var test = new CSharpAnalyzerTest<UnhandledResultAnalyzer, DefaultVerifier>
            {
                TestCode = source,
                ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            };

            // Add reference to Esox.SharpAndRusty
            test.TestState.AdditionalReferences.Add(typeof(Esox.SharpAndRusty.Types.Result<,>).Assembly);

            test.ExpectedDiagnostics.AddRange(expected);

            await test.RunAsync();
        }
    }
}

