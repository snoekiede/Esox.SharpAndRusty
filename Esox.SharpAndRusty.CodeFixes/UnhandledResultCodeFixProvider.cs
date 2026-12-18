using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace Esox.SharpAndRusty.Analyzers;

/// <summary>Offers explicit discard and handling scaffolds for ignored results and options.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnhandledResultCodeFixProvider)), Shared]
public sealed class UnhandledResultCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create("ESOX1001", "ESOX1002");

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return;
        }

        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        var statement = node.FirstAncestorOrSelf<ExpressionStatementSyntax>();
        if (statement is null || !IsDiagnosticForStatement(node, statement))
        {
            return;
        }

        if (!model.LookupSymbols(statement.SpanStart, name: "_").Any())
        {
            context.RegisterCodeFix(CodeAction.Create("Explicitly discard result", cancellation =>
                    ReplaceAsync(context.Document, root, statement,
                        ((AssignmentExpressionSyntax)SyntaxFactory.ParseExpression("_ = default"))
                        .WithRight(statement.Expression.WithoutTrivia()), cancellation),
                "ExplicitDiscard"), diagnostic);
        }

        var type = model.GetTypeInfo(statement.Expression, context.CancellationToken).Type as INamedTypeSymbol;
        if (type?.ContainingNamespace.ToDisplayString() != "Esox.SharpAndRusty.Types")
        {
            return;
        }

        if (type.Name is not ("Result" or "ExtendedResult" or "Either" or "Validation" or "Option"))
        {
            return;
        }

        context.RegisterCodeFix(CodeAction.Create("Scaffold Match handling", cancellation =>
            ReplaceAsync(context.Document, root, statement, CreateMatch(statement.Expression, type, model, statement.SpanStart), cancellation),
            "ScaffoldMatch"), diagnostic);
    }

    private static bool IsDiagnosticForStatement(SyntaxNode node, ExpressionStatementSyntax statement)
    {
        static ExpressionSyntax Unwrap(ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax parentheses)
                expression = parentheses.Expression;
            return expression;
        }

        var expression = Unwrap(statement.Expression);
        if (expression == node)
            return true;

        if (expression is not AwaitExpressionSyntax awaitExpression)
            return false;

        var operand = Unwrap(awaitExpression.Expression);
        if (operand == node)
            return true;

        return operand is InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ConfigureAwait" } member
            } && Unwrap(member.Expression) == node;
    }

    private static ExpressionSyntax CreateMatch(ExpressionSyntax expression, INamedTypeSymbol type, SemanticModel model, int position)
    {
        var first = UniqueName(model, position, "value");
        var second = UniqueName(model, position, first == "error" ? "failure" : "error");
        var throwBody = SyntaxFactory.Block(SyntaxFactory.ThrowStatement(
            SyntaxFactory.ObjectCreationExpression(SyntaxFactory.ParseTypeName("global::System.NotImplementedException"))
                .WithArgumentList(SyntaxFactory.ArgumentList())));
        var firstLambda = SyntaxFactory.SimpleLambdaExpression(SyntaxFactory.Parameter(SyntaxFactory.Identifier(first)), throwBody);
        LambdaExpressionSyntax secondLambda = type.Name == "Option"
            ? SyntaxFactory.ParenthesizedLambdaExpression().WithBlock(throwBody)
            : SyntaxFactory.SimpleLambdaExpression(SyntaxFactory.Parameter(SyntaxFactory.Identifier(second)), throwBody);
        var receiver = SyntaxFactory.ParenthesizedExpression(expression.WithoutTrivia());
        var arguments = SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(new[]
        {
            SyntaxFactory.Argument(firstLambda), SyntaxFactory.Argument(secondLambda)
        }));
        if (type.Name == "Option")
        {
            var target = SyntaxFactory.ParseExpression("global::Esox.SharpAndRusty.Extensions.OptionExtensions.Match");
            arguments = arguments.WithArguments(arguments.Arguments.Insert(0, SyntaxFactory.Argument(receiver)));
            return SyntaxFactory.InvocationExpression(target, arguments);
        }
        SimpleNameSyntax matchName = type.Name == "Validation" && !HasValidationActionMatch(type, model.Compilation)
            ? SyntaxFactory.GenericName("Match").WithTypeArgumentList(SyntaxFactory.TypeArgumentList(
                SyntaxFactory.SingletonSeparatedList<TypeSyntax>(SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.IntKeyword)))))
            : SyntaxFactory.IdentifierName("Match");
        return SyntaxFactory.InvocationExpression(SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, receiver, matchName), arguments);
    }

    private static bool HasValidationActionMatch(INamedTypeSymbol type, Compilation compilation)
    {
        var action = compilation.GetTypeByMetadataName("System.Action`1");
        var list = compilation.GetTypeByMetadataName("System.Collections.Immutable.ImmutableList`1");
        if (action is null || list is null || type.TypeArguments.Length != 2)
        {
            return false;
        }

        var success = action.Construct(type.TypeArguments[0]);
        var failure = action.Construct(list.Construct(type.TypeArguments[1]));
        return type.GetMembers("Match").OfType<IMethodSymbol>().Any(method =>
            method.DeclaredAccessibility == Accessibility.Public && !method.IsStatic && !method.IsGenericMethod &&
            method.ReturnsVoid && method.Parameters.Length == 2 &&
            SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, success) &&
            SymbolEqualityComparer.Default.Equals(method.Parameters[1].Type, failure));
    }

    private static string UniqueName(SemanticModel model, int position, string name)
    {
        var candidate = name;
        var suffix = 1;
        while (model.LookupSymbols(position, name: candidate).Length != 0) candidate = name + suffix++;
        return candidate;
    }

    private static Task<Document> ReplaceAsync(Document document, SyntaxNode root, ExpressionStatementSyntax statement,
        ExpressionSyntax replacement, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var newStatement = statement.WithExpression(replacement.WithTriviaFrom(statement.Expression))
            .WithAdditionalAnnotations(Formatter.Annotation);
        return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(statement, newStatement)));
    }
}
