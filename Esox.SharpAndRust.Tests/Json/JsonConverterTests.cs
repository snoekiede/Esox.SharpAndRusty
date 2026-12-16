using System.Text.Json;
using System.Text.Json.Serialization;
using Esox.SharpAndRusty.Json;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Json;

public class JsonConverterTests
{
    private static JsonSerializerOptions FactoryOptions() => new() { Converters = { new EsoxJsonConverterFactory() } };

    [Fact]
    public void Factory_RoundTripsResultAndNestedOption()
    {
        var options = FactoryOptions();
        var ok = Result<Option<string?>, string>.Ok(new Option<string?>.Some(null));
        var json = JsonSerializer.Serialize(ok, options);
        Assert.Equal("{\"case\":\"ok\",\"value\":{\"case\":\"some\",\"value\":null}}", json);
        var restored = JsonSerializer.Deserialize<Result<Option<string?>, string>>(json, options);
        Assert.True(restored.TryGetValue(out var option));
        Assert.Null(Assert.IsType<Option<string?>.Some>(option).Value);

        var err = JsonSerializer.Deserialize<Result<int, string?>>("{\"value\":null,\"case\":\"err\"}", options);
        Assert.True(err.TryGetError(out var error));
        Assert.Null(error);
        Assert.Equal("{\"case\":\"none\"}", JsonSerializer.Serialize<Option<string>>(new Option<string>.None(), options));
        Assert.IsType<Option<string>.None>(JsonSerializer.Deserialize<Option<string>>("{\"case\":\"none\"}", options));
        Assert.Null(JsonSerializer.Deserialize<Option<string>>("null", options));
    }

    [Fact]
    public void Factory_RoundTripsEitherAndValidation()
    {
        var options = FactoryOptions();
        Either<int, string> left = new Either<int, string>.Left(42);
        Either<int, string> right = new Either<int, string>.Right("right");
        Assert.Equal(left, JsonSerializer.Deserialize<Either<int, string>>(JsonSerializer.Serialize(left, options), options));
        Assert.Equal(right, JsonSerializer.Deserialize<Either<int, string>>(JsonSerializer.Serialize(right, options), options));
        var valid = Validation<int, string>.Valid(42);
        Assert.Equal(valid, JsonSerializer.Deserialize<Validation<int, string>>(JsonSerializer.Serialize(valid, options), options));
        var invalid = Validation<int, string>.Invalid(new[] { "first", "second" });
        var restored = JsonSerializer.Deserialize<Validation<int, string>>(JsonSerializer.Serialize(invalid, options), options);
        Assert.True(restored!.TryGetErrors(out var errors));
        Assert.Equal(new[] { "first", "second" }, errors);
    }

    [Fact]
    public void PayloadSerialization_RespectsOptionsAndPreservesNullCases()
    {
        var options = FactoryOptions();
        options.NumberHandling = JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString;
        var json = JsonSerializer.Serialize(Result<int, string>.Ok(42), options);
        Assert.Equal("{\"case\":\"ok\",\"value\":\"42\"}", json);
        Assert.True(JsonSerializer.Deserialize<Result<int, string>>(json, options).TryGetValue(out var number));
        Assert.Equal(42, number);

        Either<string?, int> left = new Either<string?, int>.Left(null);
        var restoredLeft = JsonSerializer.Deserialize<Either<string?, int>>(JsonSerializer.Serialize(left, options), options);
        Assert.Null(Assert.IsType<Either<string?, int>.Left>(restoredLeft).Value);
        var valid = Validation<string?, string>.Valid(null);
        var restoredValidation = JsonSerializer.Deserialize<Validation<string?, string>>(JsonSerializer.Serialize(valid, options), options);
        Assert.Null(Assert.IsType<Validation<string?, string>.Success>(restoredValidation).Value);
    }

    [Fact]
    public void Error_RoundTripsChainStackTraceAndTypedMetadata()
    {
        var options = FactoryOptions();
        var cause = Error.New("cause", ErrorKind.NotFound).WithMetadata("number", 42).WithMetadata("when", new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        var original = cause.WithContext("outer").WithMetadata("flag", true).CaptureStackTrace();
        var restored = JsonSerializer.Deserialize<Error>(JsonSerializer.Serialize(original, options), options)!;
        Assert.Equal(original, restored);
        Assert.Equal(original.StackTrace, restored.StackTrace);
        Assert.True(restored.TryGetMetadata("flag", out bool flag));
        Assert.True(flag);
        Assert.True(restored.Source!.TryGetMetadata("number", out int number));
        Assert.Equal(42, number);
        Assert.True(restored.Source.TryGetMetadata("when", out DateTime when));
        Assert.Equal(new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc), when);
    }

    [Fact]
    public void Error_CustomMetadataRequiresExplicitRegistration()
    {
        var original = Error.New("bad").WithMetadata("data", new MetadataValue(7));
        Assert.Throws<JsonException>(() => JsonSerializer.Serialize(original, FactoryOptions()));
        var options = new JsonSerializerOptions();
        options.Converters.Add(new ErrorJsonConverter(new Dictionary<string, System.Text.Json.Serialization.Metadata.JsonTypeInfo> { ["metadata-v1"] = TestJsonContext.Default.MetadataValue }));
        var json = JsonSerializer.Serialize(original, options);
        var restored = JsonSerializer.Deserialize<Error>(json, options)!;
        Assert.True(restored.TryGetMetadata("data", out MetadataValue metadata));
        Assert.Equal(new MetadataValue(7), metadata);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>(json, FactoryOptions()));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"case\":\"some\"}")]
    [InlineData("{\"case\":\"none\",\"value\":null}")]
    [InlineData("{\"case\":\"other\"}")]
    [InlineData("{\"case\":\"none\",\"case\":\"some\",\"value\":1}")]
    [InlineData("{\"case\":\"some\",\"value\":1,\"extra\":true}")]
    public void Option_InvalidJson_Throws(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>>(json, FactoryOptions()));

    [Fact]
    public void InvalidStatesAndPayloads_AreRejected()
    {
        var options = FactoryOptions();
        Assert.Throws<InvalidOperationException>(() => JsonSerializer.Serialize(default(Result<int, string>), options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Result<int, string>>("{\"case\":\"ok\"}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Either<int, string>>("{\"case\":\"right\"}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Validation<int, string>>("{\"case\":\"invalid\",\"value\":[]}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>("{\"message\":\"error\"}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>("{\"message\":\"error\",\"kind\":0,\"metadata\":{\"a\":{\"case\":\"unknown\",\"value\":1}}}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>("{\"message\":\"one\",\"message\":\"two\",\"kind\":0}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>("{\"message\":\"error\",\"kind\":0,\"metadata\":{\"a\":{\"case\":\"System.Int32\",\"value\":1},\"a\":{\"case\":\"System.Int32\",\"value\":2}}}", options));
    }

    [Fact]
    public void SourceGeneratedContext_UsesClosedConvertersWithoutReflection()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        options.Converters.Add(new ResultJsonConverter<Payload, string>());
        options.Converters.Add(new OptionJsonConverter<Payload>());
        options.Converters.Add(new ValidationJsonConverter<Payload, string>());
        options.Converters.Add(new EitherJsonConverter<Payload, string>());
        options.Converters.Add(new ErrorJsonConverter());
        var context = new TestJsonContext(options);
        var result = Result<Payload, string>.Ok(new Payload("hi"));
        var json = JsonSerializer.Serialize(result, context.ResultPayloadString);
        Assert.Contains("\"name\":\"hi\"", json);
        Assert.Equal(result, JsonSerializer.Deserialize(json, context.ResultPayloadString));
        var option = (Option<Payload>)new Option<Payload>.Some(new Payload("some"));
        Assert.Equal(option, JsonSerializer.Deserialize(JsonSerializer.Serialize(option, context.OptionPayload), context.OptionPayload));
        var either = (Either<Payload, string>)new Either<Payload, string>.Left(new Payload("left"));
        Assert.Equal(either, JsonSerializer.Deserialize(JsonSerializer.Serialize(either, context.EitherPayloadString), context.EitherPayloadString));
        var validation = Validation<Payload, string>.Invalid("error");
        var restored = JsonSerializer.Deserialize(JsonSerializer.Serialize(validation, context.ValidationPayloadString), context.ValidationPayloadString);
        Assert.True(restored!.TryGetErrors(out var errors));
        Assert.Equal("error", Assert.Single(errors));
        var error = Error.New("error").WithMetadata("count", 3);
        Assert.Equal(error, JsonSerializer.Deserialize(JsonSerializer.Serialize(error, context.Error), context.Error));
    }
}

public sealed record Payload(string Name);
public readonly record struct MetadataValue(int Number);

[JsonSerializable(typeof(Result<Payload, string>))]
[JsonSerializable(typeof(Option<Payload>))]
[JsonSerializable(typeof(Either<Payload, string>))]
[JsonSerializable(typeof(Validation<Payload, string>))]
[JsonSerializable(typeof(Error))]
[JsonSerializable(typeof(Payload))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(MetadataValue))]
public partial class TestJsonContext : JsonSerializerContext;
