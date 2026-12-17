using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Json;

/// <summary>Creates converters for Esox result, extended result, option, validation, either and error types.</summary>
/// <remarks>Uses runtime generic construction. For trimming or Native AOT, register closed generic converters instead.</remarks>
[RequiresDynamicCode("The factory creates closed generic converters at runtime. Register closed generic converters for Native AOT.")]
[RequiresUnreferencedCode("The factory creates converters using reflection. Register closed generic converters when trimming.")]
public sealed class EsoxJsonConverterFactory : JsonConverterFactory
{
    private readonly ErrorJsonConverter _errorConverter;

    /// <summary>Creates a factory with built-in error metadata types, omitting stack traces.</summary>
    public EsoxJsonConverterFactory() : this(false) { }

    /// <summary>Creates a factory with built-in error metadata types.</summary>
    /// <param name="includeStackTrace">Whether to include stack traces, which may contain sensitive details.</param>
    public EsoxJsonConverterFactory(bool includeStackTrace) => _errorConverter = new ErrorJsonConverter(includeStackTrace);

    /// <summary>Creates a factory with additional named error metadata types, omitting stack traces.</summary>
    /// <param name="errorMetadataTypes">Additional stable names and JSON contracts for error metadata.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="errorMetadataTypes" /> or a contract is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a name is empty or a name or type is already registered.</exception>
    public EsoxJsonConverterFactory(IReadOnlyDictionary<string, JsonTypeInfo> errorMetadataTypes) : this(errorMetadataTypes, false) { }

    /// <summary>Creates a factory with additional named error metadata types and configures stack trace serialization.</summary>
    /// <param name="errorMetadataTypes">Additional stable names and JSON contracts for error metadata.</param>
    /// <param name="includeStackTrace">Whether to include stack traces, which may contain sensitive details.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="errorMetadataTypes" /> or a contract is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a name is empty or a name or type is already registered.</exception>
    public EsoxJsonConverterFactory(IReadOnlyDictionary<string, JsonTypeInfo> errorMetadataTypes, bool includeStackTrace) =>
        _errorConverter = new ErrorJsonConverter(errorMetadataTypes, includeStackTrace);

    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert == typeof(Error) || GetUnionType(typeToConvert) is not null;

    /// <inheritdoc />
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeToConvert == typeof(Error))
        {
            return _errorConverter;
        }

        Type unionType = GetUnionType(typeToConvert) ??
                         throw new NotSupportedException($"Unsupported type '{typeToConvert}'.");
        Type definition = unionType.GetGenericTypeDefinition();
        Type converterType = definition == typeof(Result<,>) ? typeof(ResultJsonConverter<,>) :
            definition == typeof(ExtendedResult<,>) ? typeof(ExtendedResultJsonConverter<,>) :
            definition == typeof(Option<>) ? typeof(OptionJsonConverter<>) :
            definition == typeof(Validation<,>) ? typeof(ValidationJsonConverter<,>) :
            typeof(EitherJsonConverter<,>);
        JsonConverter converter = (JsonConverter)Activator.CreateInstance(converterType.MakeGenericType(unionType.GetGenericArguments()))!;
        if (typeToConvert == unionType)
        {
            return converter;
        }

        Type adapterType = typeof(UnionCaseJsonConverter<,>).MakeGenericType(unionType, typeToConvert);
        return (JsonConverter)Activator.CreateInstance(adapterType, converter)!;
    }

    private static Type? GetUnionType(Type type)
    {
        if (type.IsGenericType && IsUnionDefinition(type.GetGenericTypeDefinition()))
        {
            return type;
        }

        Type? baseType = type.BaseType;
        if (baseType is null || !baseType.IsGenericType || !type.IsSealed)
        {
            return null;
        }

        Type definition = baseType.GetGenericTypeDefinition();
        return definition != typeof(Result<,>) && IsUnionDefinition(definition) &&
               type.DeclaringType is { IsGenericType: true } declaringType &&
               declaringType.GetGenericTypeDefinition() == definition ? baseType : null;
    }

    private static bool IsUnionDefinition(Type definition) =>
        definition == typeof(Result<,>) || definition == typeof(ExtendedResult<,>) || definition == typeof(Option<>) ||
        definition == typeof(Validation<,>) || definition == typeof(Either<,>);
}
