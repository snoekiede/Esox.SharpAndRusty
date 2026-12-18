using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Esox.SharpAndRusty.Analyzers;

/// <summary>
///     Analyzer that flags unhandled Result and Option types, similar to Rust's #[must_use] attribute.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class UnhandledResultAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Diagnostic ID reported when a Result value is ignored.</summary>
    public const string DiagnosticIdResult = "ESOX1001";

    /// <summary>Diagnostic ID reported when an Option value is ignored.</summary>
    public const string DiagnosticIdOption = "ESOX1002";

    private const string Category = "Usage";

    /// <summary>Diagnostic ID reported when a Result is created via default or its parameterless constructor.</summary>
    public const string DiagnosticIdDefaultResult = "ESOX1003";

    /// <summary>Diagnostic ID for potentially throwing result extraction.</summary>
    public const string DiagnosticIdStrictUnwrap = "ESOX1004";

    private static readonly LocalizableString TitleResult = "Result value must be used";

    private static readonly LocalizableString MessageFormatResult =
        "{0}<{1}, {2}> returned by '{3}' must be used. Ignoring it may hide errors.";

    private static readonly LocalizableString DescriptionResult =
        "Methods returning Result<T, E>, ExtendedResult<T, TE>, Validation<T, E> or Either<L, R> must have their return value handled. This prevents accidentally ignoring potential errors, similar to Rust's behavior.";

    private static readonly LocalizableString TitleOption = "Option value must be used";

    private static readonly LocalizableString MessageFormatOption =
        "Option<{0}> returned by '{1}' must be used. Ignoring an Option may hide missing values.";

    private static readonly LocalizableString DescriptionOption =
        "Methods returning Option<T> must have their return value handled. This prevents accidentally ignoring missing values, similar to Rust's behavior.";

    private static readonly DiagnosticDescriptor RuleResult = new(
        DiagnosticIdResult,
        TitleResult,
        MessageFormatResult,
        Category,
        DiagnosticSeverity.Warning,
        true,
        DescriptionResult,
        "https://github.com/snoekiede/Esox.SharpAndRusty/wiki/ESOX1001");

    private static readonly DiagnosticDescriptor RuleOption = new(
        DiagnosticIdOption,
        TitleOption,
        MessageFormatOption,
        Category,
        DiagnosticSeverity.Warning,
        true,
        DescriptionOption,
        "https://github.com/snoekiede/Esox.SharpAndRusty/wiki/ESOX1002");

    private static readonly DiagnosticDescriptor RuleDefaultResult = new(
        DiagnosticIdDefaultResult,
        "Result must not be default-initialized",
        "default({0}) or new {0}() creates an uninitialized Result. Use Ok(...) or Err(...) instead.",
        Category,
        DiagnosticSeverity.Warning,
        true,
        "A default-initialized Result<T, E> does not represent an explicitly created success or failure. Create results with Result<T, E>.Ok or Result<T, E>.Err.",
        "https://github.com/snoekiede/Esox.SharpAndRusty/wiki/ESOX1003");

    private static readonly DiagnosticDescriptor RuleStrictUnwrap = new(
        DiagnosticIdStrictUnwrap,
        "Avoid throwing result extraction",
        "'{0}' can throw for a failed result; consider explicitly handling both cases",
        Category,
        DiagnosticSeverity.Warning,
        false,
        "Unwrap and Expect throw when a result is a failure. Enable this optional rule to identify potentially throwing extraction.",
        "https://github.com/snoekiede/Esox.SharpAndRusty/wiki/ESOX1004");

    /// <summary>
    /// Gets the diagnostics reported by this analyzer.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleResult, RuleOption, RuleDefaultResult, RuleStrictUnwrap);

    /// <summary>
    /// Registers the syntax analysis callbacks used to detect ignored Result and Option values.
    /// </summary>
    /// <param name="context">The analysis context provided by Roslyn.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        // Analyze invocation expressions (method calls)
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);

        // Analyze member access expressions (property access)
        context.RegisterSyntaxNodeAction(AnalyzeMemberAccess, SyntaxKind.SimpleMemberAccessExpression);
        context.RegisterSyntaxNodeAction(AnalyzeAwait, SyntaxKind.AwaitExpression);

        // Analyze default(Result<,>), default and new Result<,>()
        context.RegisterSyntaxNodeAction(AnalyzeDefaultResult,
            SyntaxKind.DefaultExpression,
            SyntaxKind.DefaultLiteralExpression,
            SyntaxKind.ObjectCreationExpression,
            SyntaxKind.ImplicitObjectCreationExpression);
    }

    private void AnalyzeDefaultResult(SyntaxNodeAnalysisContext context)
    {
        // new Result<T, E>(...) with arguments is not the parameterless constructor
        if (context.Node is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 0 })
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken).Type
                   ?? context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken).ConvertedType;
        if (type is not INamedTypeSymbol { TypeArguments.Length: 2 } named
            || GetFullTypeName(named) != "Esox.SharpAndRusty.Types.Result")
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(RuleDefaultResult, context.Node.GetLocation(), named.ToDisplayString()));
    }

    private void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        // Get the symbol for the method being invoked
        var symbolInfo = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken);
        if (symbolInfo.Symbol is not IMethodSymbol methodSymbol)
        {
            return;
        }

        AnalyzeStrictUnwrap(context, invocation, methodSymbol);

        if (!IsResultOrOptionType(methodSymbol.ReturnType, out var isResult, out var typeName, out var typeArgs))
        {
            return;
        }

        if (IsResultUsed(context, (ExpressionSyntax)SkipParentheses(invocation)))
        {
            return;
        }

        ReportDiagnostic(context, invocation.GetLocation(), isResult, typeName, typeArgs, methodSymbol.Name);
    }

    private void AnalyzeAwait(SyntaxNodeAnalysisContext context)
    {
        var expression = (AwaitExpressionSyntax)context.Node;
        if (IsResultUsed(context, (ExpressionSyntax)SkipParentheses(expression)))
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type;
        if (type is null || !IsResultOrOptionType(type, out var isResult, out var typeName, out var typeArgs))
        {
            return;
        }

        var operand = expression.Expression;
        while (operand is ParenthesizedExpressionSyntax parentheses) operand = parentheses.Expression;
        if (operand is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } configureAwait &&
            context.SemanticModel.GetSymbolInfo(configureAwait, context.CancellationToken).Symbol is IMethodSymbol
            { Name: "ConfigureAwait", ContainingType: { } awaitableType } &&
            awaitableType.ContainingNamespace.ToDisplayString() == "System.Threading.Tasks" &&
            awaitableType.Name is "Task" or "ValueTask")
        {
            operand = access.Expression;
            while (operand is ParenthesizedExpressionSyntax parentheses) operand = parentheses.Expression;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(operand, context.CancellationToken).Symbol;
        var name = symbol?.Name ?? operand.ToString();
        ReportDiagnostic(context, operand.GetLocation(), isResult, typeName, typeArgs, name);
    }

    private static void AnalyzeStrictUnwrap(SyntaxNodeAnalysisContext context, InvocationExpressionSyntax invocation, IMethodSymbol method)
    {
        if (method.Name is not ("Unwrap" or "Expect"))
        {
            return;
        }

        var original = method.ReducedFrom ?? method;
        var type = original.ContainingType;
        // C# 14 extension members are represented by a nested extension type in newer Roslyn versions.
        if (type.ContainingType is not null)
        {
            type = type.ContainingType;
        }

        if (type.ContainingNamespace.ToDisplayString() != "Esox.SharpAndRusty.Extensions" ||
            type.Name is not ("ResultExtensions" or "ExtendedResultExtensions"))
        {
            return;
        }

        var resultType = context.Compilation.GetTypeByMetadataName("Esox.SharpAndRusty.Types.Result`2");
        if (resultType is null || !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, resultType.ContainingAssembly))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(RuleStrictUnwrap, invocation.GetLocation(), method.Name));
    }

    private void AnalyzeMemberAccess(SyntaxNodeAnalysisContext context)
    {
        var memberAccess = (MemberAccessExpressionSyntax)context.Node;

        // Only analyze if this is a standalone expression statement
        if (memberAccess.Parent is InvocationExpressionSyntax)
        {
            return; // Handled by AnalyzeInvocation
        }

        if (memberAccess.Parent is not ExpressionStatementSyntax)
        {
            return;
        }

        // Get the symbol for the member being accessed
        var symbolInfo = context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken);
        if (symbolInfo.Symbol is not IPropertySymbol propertySymbol)
        {
            return;
        }

        // Check if return type is Result or Option
        var returnType = propertySymbol.Type;
        if (!IsResultOrOptionType(returnType, out var isResult, out var typeName, out var typeArgs))
        {
            return;
        }

        // Report diagnostic
        ReportDiagnostic(context, memberAccess.GetLocation(), isResult, typeName, typeArgs, propertySymbol.Name);
    }

    private static readonly ImmutableHashSet<string> TwoArgumentTypes = ImmutableHashSet.Create(
        "Esox.SharpAndRusty.Types.Result",
        "Esox.SharpAndRusty.Types.ExtendedResult",
        "Esox.SharpAndRusty.Types.Validation",
        "Esox.SharpAndRusty.Types.Either");

    private static SyntaxNode SkipParentheses(SyntaxNode node)
    {
        while (node.Parent is ParenthesizedExpressionSyntax parenthesized)
            node = parenthesized;
        return node;
    }

    private bool IsResultOrOptionType(ITypeSymbol type, out bool isResult, out string typeName,
        out ImmutableArray<ITypeSymbol> typeArguments)
    {
        isResult = false;
        typeName = string.Empty;
        typeArguments = ImmutableArray<ITypeSymbol>.Empty;

        if (type is not INamedTypeSymbol namedType)
        {
            return false;
        }

        var fullName = GetFullTypeName(namedType);

        // Check for Result<T, E>, ExtendedResult<T, TE>, Validation<T, E> and Either<L, R>
        if (TwoArgumentTypes.Contains(fullName) && namedType.TypeArguments.Length == 2)
        {
            isResult = true;
            typeName = namedType.Name;
            typeArguments = namedType.TypeArguments;
            return true;
        }

        // Check for Option<T>
        if (fullName == "Esox.SharpAndRusty.Types.Option" && namedType.TypeArguments.Length == 1)
        {
            isResult = false;
            typeName = namedType.Name;
            typeArguments = namedType.TypeArguments;
            return true;
        }

        return false;
    }

    private string GetFullTypeName(INamedTypeSymbol type)
    {
        if (type.ContainingNamespace == null || type.ContainingNamespace.IsGlobalNamespace)
        {
            return type.Name;
        }

        return $"{type.ContainingNamespace.ToDisplayString()}.{type.Name}";
    }

    private static bool IsResultUsed(SyntaxNodeAnalysisContext context, ExpressionSyntax expression)
    {
        var operation = context.SemanticModel.GetOperation(expression, context.CancellationToken);
        if (operation?.Parent is IExpressionStatementOperation)
        {
            return false;
        }

        var parent = expression.Parent;

        // Check various ways the result might be used
        return parent switch
        {
            // Assigned to a variable: var x = GetResult();
            EqualsValueClauseSyntax => true,

            // Used in a variable declaration: Result<int, string> x = GetResult();
            VariableDeclarationSyntax => true,

            // Returned from a method: return GetResult();
            ReturnStatementSyntax => true,

            // Used as an argument: DoSomething(GetResult());
            ArgumentSyntax => true,

            // Used in a binary expression: if (GetResult() == something)
            BinaryExpressionSyntax => true,

            // Used in pattern matching: if (GetResult() is Result<int, string>.Ok ok)
            IsPatternExpressionSyntax => true,

            // Used in switch expression: GetResult() switch { ... }
            SwitchExpressionSyntax => true,

            // Used in switch statement: switch (GetResult()) { ... }
            SwitchStatementSyntax => true,

            // Used with await: await GetResult();
            AwaitExpressionSyntax => true,

            // Used in member access: GetResult().Match(...)
            MemberAccessExpressionSyntax => true,

            // Used in array initializer: new[] { GetResult() }
            InitializerExpressionSyntax => true,

            // Used in collection expression: [GetResult()]
            CollectionExpressionSyntax => true,

            // Used in interpolation: $"{GetResult()}"
            InterpolationSyntax => true,

            // Used in conditional: condition ? GetResult() : other
            ConditionalExpressionSyntax => true,

            // Used in throw: throw new Exception(GetResult().ToString())
            ThrowStatementSyntax => true,
            ThrowExpressionSyntax => true,

            // Standalone expression statement: GetResult(); <- NOT USED
            ExpressionStatementSyntax => false,

            // Default case
            _ => true // Be conservative - assume it's used if we don't recognize the pattern
        };
    }

    private void ReportDiagnostic(
        SyntaxNodeAnalysisContext context,
        Location location,
        bool isResult,
        string typeName,
        ImmutableArray<ITypeSymbol> typeArgs,
        string memberName)
    {
        if (isResult && typeArgs.Length == 2)
        {
            var diagnostic = Diagnostic.Create(
                RuleResult,
                location,
                typeName,
                typeArgs[0].ToDisplayString(),
                typeArgs[1].ToDisplayString(),
                memberName);
            context.ReportDiagnostic(diagnostic);
        }
        else if (!isResult && typeArgs.Length == 1)
        {
            var diagnostic = Diagnostic.Create(
                RuleOption,
                location,
                typeArgs[0].ToDisplayString(),
                memberName);
            context.ReportDiagnostic(diagnostic);
        }
    }
}