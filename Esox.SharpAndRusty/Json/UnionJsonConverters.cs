using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Json;

internal static class UnionJson
{
    internal static (string Case, JsonElement Value, bool HasValue) Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Expected a union object.");
        }

        string? kind = null;
        JsonElement value = default;
        var hasValue = false;
        foreach (var property in root.EnumerateObject())
        {
            switch (property.Name)
            {
                case "case" when kind is null && property.Value.ValueKind == JsonValueKind.String:
                    kind = property.Value.GetString();
                    break;
                case "value" when !hasValue:
                    value = property.Value;
                    hasValue = true;
                    break;
                default:
                    throw new JsonException($"Unexpected or duplicate property '{property.Name}'.");
            }
        }

        if (kind is null)
        {
            throw new JsonException("A string 'case' property is required.");
        }

        return (kind, value, hasValue);
    }

    internal static T ReadValue<T>(JsonElement element, JsonSerializerOptions options) =>
        element.Deserialize((JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)))!;

    internal static void WriteValue<T>(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));

    internal static void Start(Utf8JsonWriter writer, string kind)
    {
        writer.WriteStartObject();
        writer.WriteString("case", kind);
    }

    internal static JsonException InvalidCase() => new("Invalid union case or payload.");
}

internal sealed class UnionCaseJsonConverter<TUnion, TCase>(JsonConverter<TUnion> converter) : JsonConverter<TCase>
    where TUnion : class
    where TCase : TUnion
{
    public override TCase Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = converter.Read(ref reader, typeof(TUnion), options);
        return value is TCase result ? result : throw new JsonException($"The union case is not '{typeToConvert}'.");
    }

    public override void Write(Utf8JsonWriter writer, TCase value, JsonSerializerOptions options) =>
        converter.Write(writer, value, options);
}

/// <summary>Serializes a result as an object with a case and a value.</summary>
public sealed class ResultJsonConverter<T, E> : JsonConverter<Result<T, E>>
{
    /// <inheritdoc />
    public override Result<T, E> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        (var kind, var value, var hasValue) = UnionJson.Read(document.RootElement);
        return (kind, hasValue) switch
        {
            ("ok", true) => Result<T, E>.Ok(UnionJson.ReadValue<T>(value, options)),
            ("err", true) => Result<T, E>.Err(UnionJson.ReadValue<E>(value, options)),
            _ => throw UnionJson.InvalidCase()
        };
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Result<T, E> value, JsonSerializerOptions options)
    {
        if (value.TryGetValue(out var success))
        {
            UnionJson.Start(writer, "ok");
            writer.WritePropertyName("value");
            UnionJson.WriteValue(writer, success, options);
        }
        else if (value.TryGetError(out var error))
        {
            UnionJson.Start(writer, "err");
            writer.WritePropertyName("value");
            UnionJson.WriteValue(writer, error, options);
        }
        writer.WriteEndObject();
    }
}

/// <summary>Serializes an extended result as an object with a case and a value.</summary>
public sealed class ExtendedResultJsonConverter<T, TE> : JsonConverter<ExtendedResult<T, TE>>
{
    /// <inheritdoc />
    public override ExtendedResult<T, TE> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        (var kind, var value, var hasValue) = UnionJson.Read(document.RootElement);
        return (kind, hasValue) switch
        {
            ("ok", true) => ExtendedResult<T, TE>.Ok(UnionJson.ReadValue<T>(value, options)),
            ("err", true) => ExtendedResult<T, TE>.Err(UnionJson.ReadValue<TE>(value, options)),
            _ => throw UnionJson.InvalidCase()
        };
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, ExtendedResult<T, TE> value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case ExtendedResult<T, TE>.Success success:
                UnionJson.Start(writer, "ok");
                writer.WritePropertyName("value");
                UnionJson.WriteValue(writer, success.Value, options);
                break;
            case ExtendedResult<T, TE>.Failure failure:
                UnionJson.Start(writer, "err");
                writer.WritePropertyName("value");
                UnionJson.WriteValue(writer, failure.Error, options);
                break;
            default: throw UnionJson.InvalidCase();
        }
        writer.WriteEndObject();
    }
}

/// <summary>Serializes an option as a tagged object, preserving Some(null).</summary>
public sealed class OptionJsonConverter<T> : JsonConverter<Option<T>>
{
    /// <inheritdoc />
    public override Option<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        (var kind, var value, var hasValue) = UnionJson.Read(document.RootElement);
        return (kind, hasValue) switch
        {
            ("some", true) => new Option<T>.Some(UnionJson.ReadValue<T>(value, options)),
            ("none", false) => new Option<T>.None(),
            _ => throw UnionJson.InvalidCase()
        };
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Option<T> value, JsonSerializerOptions options)
    {
        if (value is Option<T>.Some some)
        {
            UnionJson.Start(writer, "some");
            writer.WritePropertyName("value");
            UnionJson.WriteValue(writer, some.Value, options);
        }
        else if (value is Option<T>.None)
        {
            UnionJson.Start(writer, "none");
        }
        else
        {
            throw UnionJson.InvalidCase();
        }

        writer.WriteEndObject();
    }
}

/// <summary>Serializes either side as a tagged object.</summary>
public sealed class EitherJsonConverter<L, R> : JsonConverter<Either<L, R>>
{
    /// <inheritdoc />
    public override Either<L, R> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        (var kind, var value, var hasValue) = UnionJson.Read(document.RootElement);
        return (kind, hasValue) switch
        {
            ("left", true) => new Either<L, R>.Left(UnionJson.ReadValue<L>(value, options)),
            ("right", true) => new Either<L, R>.Right(UnionJson.ReadValue<R>(value, options)),
            _ => throw UnionJson.InvalidCase()
        };
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Either<L, R> value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case Either<L, R>.Left left:
                UnionJson.Start(writer, "left");
                writer.WritePropertyName("value");
                UnionJson.WriteValue(writer, left.Value, options);
                break;
            case Either<L, R>.Right right:
                UnionJson.Start(writer, "right");
                writer.WritePropertyName("value");
                UnionJson.WriteValue(writer, right.Value, options);
                break;
            default: throw UnionJson.InvalidCase();
        }
        writer.WriteEndObject();
    }
}

/// <summary>Serializes validation success or its non-empty collection of errors.</summary>
public sealed class ValidationJsonConverter<T, E> : JsonConverter<Validation<T, E>>
{
    /// <inheritdoc />
    public override Validation<T, E> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        (var kind, var value, var hasValue) = UnionJson.Read(document.RootElement);
        if (kind == "valid" && hasValue)
        {
            return Validation<T, E>.Valid(UnionJson.ReadValue<T>(value, options));
        }

        if (kind != "invalid" || !hasValue || value.ValueKind != JsonValueKind.Array)
        {
            throw UnionJson.InvalidCase();
        }

        var errors = value.EnumerateArray().Select(item => UnionJson.ReadValue<E>(item, options)).ToList();
        if (errors.Count == 0)
        {
            throw new JsonException("A failed validation must contain at least one error.");
        }

        return Validation<T, E>.Invalid(errors);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Validation<T, E> value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case Validation<T, E>.Success success:
                UnionJson.Start(writer, "valid");
                writer.WritePropertyName("value");
                UnionJson.WriteValue(writer, success.Value, options);
                break;
            case Validation<T, E>.Failure failure:
                UnionJson.Start(writer, "invalid");
                writer.WriteStartArray("value");
                foreach (var error in failure.Errors) UnionJson.WriteValue(writer, error, options);
                writer.WriteEndArray();
                break;
            default: throw UnionJson.InvalidCase();
        }
        writer.WriteEndObject();
    }
}
