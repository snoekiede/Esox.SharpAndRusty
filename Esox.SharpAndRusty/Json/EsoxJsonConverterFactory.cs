using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Json;

/// <summary>Creates converters for Esox result, option, validation, either and error types.</summary>
/// <remarks>Uses runtime generic construction. For trimming or Native AOT, register closed generic converters instead.</remarks>
[RequiresDynamicCode("The factory creates closed generic converters at runtime. Register closed generic converters for Native AOT.")]
[RequiresUnreferencedCode("The factory creates converters using reflection. Register closed generic converters when trimming.")]
public sealed class EsoxJsonConverterFactory : JsonConverterFactory
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        if (typeToConvert == typeof(Error)) return true;
        if (!typeToConvert.IsGenericType) return false;
        var definition = typeToConvert.GetGenericTypeDefinition();
        return definition == typeof(Result<,>) || definition == typeof(Option<>) ||
               definition == typeof(Validation<,>) || definition == typeof(Either<,>);
    }

    /// <inheritdoc />
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeToConvert == typeof(Error)) return new ErrorJsonConverter();
        if (!typeToConvert.IsGenericType) throw new NotSupportedException($"Unsupported type '{typeToConvert}'.");
        var definition = typeToConvert.GetGenericTypeDefinition();
        var converter = definition == typeof(Result<,>) ? typeof(ResultJsonConverter<,>) :
            definition == typeof(Option<>) ? typeof(OptionJsonConverter<>) :
            definition == typeof(Validation<,>) ? typeof(ValidationJsonConverter<,>) :
            definition == typeof(Either<,>) ? typeof(EitherJsonConverter<,>) :
            throw new NotSupportedException($"Unsupported type '{typeToConvert}'.");
        return (JsonConverter)Activator.CreateInstance(converter.MakeGenericType(typeToConvert.GetGenericArguments()))!;
    }
}
