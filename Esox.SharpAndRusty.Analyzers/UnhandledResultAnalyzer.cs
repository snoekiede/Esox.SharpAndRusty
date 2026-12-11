using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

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

    /// <summary>
    /// Gets the diagnostics reported by this analyzer.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleResult, RuleOption, RuleDefaultResult);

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
            return;

        var type = context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken).Type
                   ?? context.SemanticModel.GetTypeInfo(context.Node, context.CancellationToken).ConvertedType;
        if (type is not INamedTypeSymbol { TypeArguments.Length: 2 } named
            || GetFullTypeName(named) != "Esox.SharpAndRusty.Types.Result")
            return;

        context.ReportDiagnostic(Diagnostic.Create(RuleDefaultResult, context.Node.GetLocation(), named.ToDisplayString()));
    }

    private void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;

        // Get the symbol for the method being invoked
        var symbolInfo = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken);
        if (symbolInfo.Symbol is not IMethodSymbol methodSymbol)
            return;

        // Check if return type is Result or Option
        var returnType = methodSymbol.ReturnType;
        ExpressionSyntax usageNode = invocation;
        if (TryUnwrapTask(returnType, out var innerType))
        {
            returnType = innerType;

            // A non-awaited Task is not an ignored Result; only analyze awaited calls
            if (!TryGetAwaitExpression(invocation, out var awaitExpression))
                return;
            usageNode = awaitExpression;
        }

        if (!IsResultOrOptionType(returnType, out var isResult, out var typeName, out var typeArgs))
            return;

        // Check if the result is being used
        if (usageNode is AwaitExpressionSyntax
                ? IsAwaitedResultUsed((AwaitExpressionSyntax)usageNode)
                : IsResultUsed(usageNode))
            return;

        // Report diagnostic
        ReportDiagnostic(context, invocation.GetLocation(), isResult, typeName, typeArgs, methodSymbol.Name);
    }

    private void AnalyzeMemberAccess(SyntaxNodeAnalysisContext context)
    {
        var memberAccess = (MemberAccessExpressionSyntax)context.Node;

        // Only analyze if this is a standalone expression statement
        if (memberAccess.Parent is InvocationExpressionSyntax)
            return; // Handled by AnalyzeInvocation

        if (memberAccess.Parent is not ExpressionStatementSyntax)
            return;

        // Get the symbol for the member being accessed
        var symbolInfo = context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken);
        if (symbolInfo.Symbol is not IPropertySymbol propertySymbol)
            return;

        // Check if return type is Result or Option
        var returnType = propertySymbol.Type;
        if (!IsResultOrOptionType(returnType, out var isResult, out var typeName, out var typeArgs))
            return;

        // Report diagnostic
        ReportDiagnostic(context, memberAccess.GetLocation(), isResult, typeName, typeArgs, propertySymbol.Name);
    }

    private static readonly ImmutableHashSet<string> TwoArgumentTypes = ImmutableHashSet.Create(
        "Esox.SharpAndRusty.Types.Result",
        "Esox.SharpAndRusty.Types.ExtendedResult",
        "Esox.SharpAndRusty.Types.Validation",
        "Esox.SharpAndRusty.Types.Either");

    private static bool TryUnwrapTask(ITypeSymbol type, out ITypeSymbol inner)
    {
        inner = type;
        if (type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named
            && named.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks"
            && named.Name is "Task" or "ValueTask")
        {
            inner = named.TypeArguments[0];
            return true;
        }

        return false;
    }

    // Finds the await expression for a call, looking through .ConfigureAwait(...)
    private static bool TryGetAwaitExpression(InvocationExpressionSyntax invocation,
        out AwaitExpressionSyntax awaitExpression)
    {
        SyntaxNode current = SkipParentheses(invocation);
        if (current.Parent is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ConfigureAwait" } access
            && access.Parent is InvocationExpressionSyntax configure)
            current = SkipParentheses(configure);

        awaitExpression = current.Parent as AwaitExpressionSyntax;
        return awaitExpression != null;
    }

    private static SyntaxNode SkipParentheses(SyntaxNode node)
    {
        while (node.Parent is ParenthesizedExpressionSyntax parenthesized)
            node = parenthesized;
        return node;
    }

    private bool IsAwaitedResultUsed(AwaitExpressionSyntax awaitExpression)
    {
        return SkipParentheses(awaitExpression).Parent is not ExpressionStatementSyntax;
    }

    private bool IsResultOrOptionType(ITypeSymbol type, out bool isResult, out string typeName,
        out ImmutableArray<ITypeSymbol> typeArguments)
    {
        isResult = false;
        typeName = string.Empty;
        typeArguments = ImmutableArray<ITypeSymbol>.Empty;

        if (type is not INamedTypeSymbol namedType)
            return false;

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
            return type.Name;

        return $"{type.ContainingNamespace.ToDisplayString()}.{type.Name}";
    }

    private bool IsResultUsed(ExpressionSyntax expression)
    {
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