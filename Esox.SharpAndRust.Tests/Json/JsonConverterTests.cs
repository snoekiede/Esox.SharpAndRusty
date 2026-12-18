using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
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
    public void Factory_RoundTripsExtendedResultAndConcreteCases()
    {
        var options = FactoryOptions();
        var success = ExtendedResult<int, string>.Ok(42);
        var failure = ExtendedResult<int, string>.Err("bad");
        Assert.Equal("{\"case\":\"ok\",\"value\":42}", JsonSerializer.Serialize(success, options));
        Assert.Equal("{\"case\":\"err\",\"value\":\"bad\"}", JsonSerializer.Serialize(failure, options));
        Assert.Equal(success, JsonSerializer.Deserialize<ExtendedResult<int, string>>(JsonSerializer.Serialize(success, options), options));
        Assert.Equal(failure, JsonSerializer.Deserialize<ExtendedResult<int, string>>(JsonSerializer.Serialize(failure, options), options));
        AssertCase<ExtendedResult<int, string>, ExtendedResult<int, string>.Success>(new(42), "{\"case\":\"ok\",\"value\":42}", options);
        AssertCase<ExtendedResult<int, string>, ExtendedResult<int, string>.Failure>(new("bad"), "{\"case\":\"err\",\"value\":\"bad\"}", options);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ExtendedResult<int, string>.Success>("{\"case\":\"err\",\"value\":\"bad\"}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ExtendedResult<int, string>.Failure>("{\"case\":\"ok\",\"value\":42}", options));
        Assert.Null(JsonSerializer.Deserialize<ExtendedResult<int, string>>("null", options));
        Assert.Equal("null", JsonSerializer.Serialize<ExtendedResult<int, string>?>(null, options));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"case\":\"ok\"}")]
    [InlineData("{\"case\":\"err\"}")]
    [InlineData("{\"case\":\"other\",\"value\":1}")]
    [InlineData("{\"case\":\"ok\",\"case\":\"err\",\"value\":1}")]
    [InlineData("{\"case\":\"ok\",\"value\":1,\"extra\":true}")]
    [InlineData("{\"case\":\"ok\",\"value\":\"not a number\"}")]
    public void ExtendedResult_InvalidJson_Throws(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ExtendedResult<int, string>>(json, FactoryOptions()));

    [Fact]
    public void ExtendedResult_PreservesNestedAndNullPayloadsAndOptions()
    {
        var options = FactoryOptions();
        options.NumberHandling = JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString;
        var nested = ExtendedResult<Option<int>, string>.Ok(new Option<int>.Some(42));
        var json = JsonSerializer.Serialize(nested, options);
        Assert.Equal("{\"case\":\"ok\",\"value\":{\"case\":\"some\",\"value\":\"42\"}}", json);
        Assert.Equal(nested, JsonSerializer.Deserialize<ExtendedResult<Option<int>, string>>(json, options));
        var success = ExtendedResult<string?, string?>.Ok(null);
        var failure = ExtendedResult<string?, string?>.Err(null);
        Assert.Equal("{\"case\":\"ok\",\"value\":null}", JsonSerializer.Serialize(success, options));
        Assert.Equal("{\"case\":\"err\",\"value\":null}", JsonSerializer.Serialize(failure, options));
        Assert.Equal(success, JsonSerializer.Deserialize<ExtendedResult<string?, string?>>(JsonSerializer.Serialize(success, options), options));
        Assert.Equal(failure, JsonSerializer.Deserialize<ExtendedResult<string?, string?>>(JsonSerializer.Serialize(failure, options), options));
        var error = Error.New("bad", ErrorKind.NotFound).WithMetadata("count", 3);
        var typedFailure = ExtendedResult<int, Error>.Err(error);
        Assert.Equal(typedFailure, JsonSerializer.Deserialize<ExtendedResult<int, Error>>(JsonSerializer.Serialize(typedFailure, options), options));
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
    public void Factory_ConcreteUnionCases_UseTaggedFormatAndRoundTrip()
    {
        var options = FactoryOptions();
        AssertCase<Option<int>, Option<int>.Some>(new(42), "{\"case\":\"some\",\"value\":42}", options);
        AssertCase<Option<int>, Option<int>.None>(new(), "{\"case\":\"none\"}", options);
        AssertCase<Either<int, string>, Either<int, string>.Left>(new(42), "{\"case\":\"left\",\"value\":42}", options);
        AssertCase<Either<int, string>, Either<int, string>.Right>(new("right"), "{\"case\":\"right\",\"value\":\"right\"}", options);
        AssertCase<Validation<int, string>, Validation<int, string>.Success>(new(42), "{\"case\":\"valid\",\"value\":42}", options);
        var failureJson = "{\"case\":\"invalid\",\"value\":[\"first\",\"second\"]}";
        var failure = new Validation<int, string>.Failure(new[] { "first", "second" });
        Assert.Equal(failureJson, JsonSerializer.Serialize(failure, options));
        var restoredFailure = JsonSerializer.Deserialize<Validation<int, string>.Failure>(failureJson, options);
        Assert.Equal(failure.Errors, restoredFailure!.Errors);
        Assert.IsType<Validation<int, string>.Failure>(JsonSerializer.Deserialize<Validation<int, string>>(failureJson, options));
    }

    private static void AssertCase<TUnion, TCase>(TCase value, string expected, JsonSerializerOptions options)
        where TCase : TUnion
    {
        var json = JsonSerializer.Serialize(value, options);
        Assert.Equal(expected, json);
        Assert.Equal(value, JsonSerializer.Deserialize<TCase>(json, options));
        Assert.Equal(value, JsonSerializer.Deserialize<TUnion>(json, options));
        Assert.Equal(expected, JsonSerializer.Serialize((object)value!, options));
    }

    [Fact]
    public void Factory_ConcreteCases_RejectOtherCasesAndRespectOptions()
    {
        var options = FactoryOptions();
        options.NumberHandling = JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString;
        var some = new Option<int>.Some(42);
        Assert.Equal("{\"case\":\"some\",\"value\":\"42\"}", JsonSerializer.Serialize(some, options));
        Assert.Equal(some, JsonSerializer.Deserialize<Option<int>.Some>("{\"case\":\"some\",\"value\":\"42\"}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>.Some>("{\"case\":\"none\"}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Option<int>.None>("{\"case\":\"some\",\"value\":1}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Either<int, string>.Left>("{\"case\":\"right\",\"value\":\"x\"}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Either<int, string>.Right>("{\"case\":\"left\",\"value\":1}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Validation<int, string>.Success>("{\"case\":\"invalid\",\"value\":[\"x\"]}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Validation<int, string>.Failure>("{\"case\":\"valid\",\"value\":1}", options));
        Assert.Null(JsonSerializer.Deserialize<Option<int>.Some>("null", options));
        Assert.Equal("null", JsonSerializer.Serialize<Option<int>.Some?>(null, options));
        Assert.Null(JsonSerializer.Deserialize<Option<string?>.Some>("{\"case\":\"some\",\"value\":null}", options)!.Value);
    }

    [Fact]
    public void Factory_ConcreteCasePropertiesAndNestedPayloads_RoundTrip()
    {
        var options = FactoryOptions();
        var value = new ConcreteCaseContainer(new Option<Either<int, string>.Right>.Some(new("nested")));
        var json = JsonSerializer.Serialize(value, options);
        Assert.Equal("{\"Choice\":{\"case\":\"some\",\"value\":{\"case\":\"right\",\"value\":\"nested\"}}}", json);
        Assert.Equal(value, JsonSerializer.Deserialize<ConcreteCaseContainer>(json, options));
    }

    private sealed record ConcreteCaseContainer(Option<Either<int, string>.Right>.Some Choice);

    [Fact]
    public void Factory_DoesNotClaimUnrelatedTypes()
    {
        var factory = new EsoxJsonConverterFactory();
        Assert.False(factory.CanConvert(typeof(string)));
        Assert.False(factory.CanConvert(typeof(List<int>)));
        Assert.Throws<NotSupportedException>(() => factory.CreateConverter(typeof(List<int>), FactoryOptions()));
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
        var options = new JsonSerializerOptions { Converters = { new EsoxJsonConverterFactory(includeStackTrace: true) } };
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Error_StackTraceIsOmittedByDefaultAndCanBeEnabled(bool useFactory, bool includeStackTrace)
    {
        var registrations = new Dictionary<string, System.Text.Json.Serialization.Metadata.JsonTypeInfo> { ["metadata-v1"] = TestJsonContext.Default.MetadataValue };
        JsonConverter converter = useFactory
            ? new EsoxJsonConverterFactory(registrations, includeStackTrace)
            : new ErrorJsonConverter(registrations, includeStackTrace);
        var options = new JsonSerializerOptions { Converters = { converter } };
        var original = Error.New("inner").CaptureStackTrace().WithMetadata("data", new MetadataValue(7)).WithContext("outer").CaptureStackTrace();
        Assert.False(string.IsNullOrEmpty(original.StackTrace));
        Assert.False(string.IsNullOrEmpty(original.Source!.StackTrace));
        var json = JsonSerializer.Serialize(original, options);
        var restored = JsonSerializer.Deserialize<Error>(json, options)!;
        Assert.Equal(includeStackTrace, json.Contains("\"stackTrace\""));
        Assert.Equal(includeStackTrace ? original.StackTrace : null, restored.StackTrace);
        Assert.Equal(includeStackTrace ? original.Source.StackTrace : null, restored.Source!.StackTrace);
        Assert.True(restored.Source.TryGetMetadata("data", out MetadataValue metadata));
        Assert.Equal(new MetadataValue(7), metadata);
    }

    [Fact]
    public void Error_DefaultConstructorsOmitStackTracesAndReadLegacyPayloads()
    {
        var original = Error.New("inner").CaptureStackTrace().WithContext("outer").CaptureStackTrace();
        var registrations = new Dictionary<string, System.Text.Json.Serialization.Metadata.JsonTypeInfo>();
        JsonConverter[] converters = [new ErrorJsonConverter(), new ErrorJsonConverter(registrations), new EsoxJsonConverterFactory(), new EsoxJsonConverterFactory(registrations)];
        foreach (var converter in converters)
        {
            var options = new JsonSerializerOptions { Converters = { converter } };
            var json = JsonSerializer.Serialize(original, options);
            Assert.DoesNotContain("stackTrace", json);
            var legacy = JsonSerializer.Deserialize<Error>("{\"message\":\"outer\",\"kind\":0,\"stackTrace\":\"outer trace\",\"source\":{\"message\":\"inner\",\"kind\":0,\"stackTrace\":\"inner trace\"}}", options)!;
            Assert.Equal("outer trace", legacy.StackTrace);
            Assert.Equal("inner trace", legacy.Source!.StackTrace);
        }
        var nestedJson = JsonSerializer.Serialize(Result<int, Error>.Err(original), FactoryOptions());
        Assert.DoesNotContain("stackTrace", nestedJson);
    }

    [Fact]
    public void Error_SourceGeneratedConverterCanIncludeStackTrace()
    {
        var options = new JsonSerializerOptions { Converters = { new ErrorJsonConverter(includeStackTrace: true) } };
        var context = new TestJsonContext(options);
        var error = Error.New("error").CaptureStackTrace();
        var json = JsonSerializer.Serialize(error, context.Error);
        Assert.Contains("\"stackTrace\"", json);
        Assert.Equal(error.StackTrace, JsonSerializer.Deserialize(json, context.Error)!.StackTrace);
    }

    [Fact]
    public void Error_RejectsUndefinedKindsInRootAndSource()
    {
        var options = FactoryOptions();
        foreach (var kind in Enum.GetValues<ErrorKind>())
        {
            var error = Error.New("valid", kind);
            Assert.Equal(kind, JsonSerializer.Deserialize<Error>(JsonSerializer.Serialize(error, options), options)!.Kind);
        }
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>("{\"message\":\"bad\",\"kind\":99999}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>("{\"message\":\"bad\",\"kind\":-1}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>("{\"message\":\"outer\",\"kind\":0,\"source\":{\"message\":\"inner\",\"kind\":99999}}", options));
        Assert.Throws<JsonException>(() => JsonSerializer.Serialize(Error.New("bad", (ErrorKind)99999), options));
        Assert.Throws<JsonException>(() => JsonSerializer.Serialize(Error.New("bad", (ErrorKind)99999).WithContext("outer"), options));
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

    [Fact]
    public void Factory_CustomMetadata_RoundTripsErrorsAndNestedErrors()
    {
        var registrations = new Dictionary<string, System.Text.Json.Serialization.Metadata.JsonTypeInfo>
        {
            ["metadata-v1"] = TestJsonContext.Default.MetadataValue
        };
        var factory = new EsoxJsonConverterFactory(registrations);
        registrations.Clear();
        var options = new JsonSerializerOptions { Converters = { factory } };
        var error = Error.New("cause").WithMetadata("data", new MetadataValue(7)).WithContext("outer").WithMetadata("count", 42);
        var json = JsonSerializer.Serialize(error, options);
        Assert.Contains("\"case\":\"metadata-v1\"", json);
        var restored = JsonSerializer.Deserialize<Error>(json, options)!;
        Assert.True(restored.Source!.TryGetMetadata("data", out MetadataValue metadata));
        Assert.Equal(new MetadataValue(7), metadata);
        Assert.True(restored.TryGetMetadata("count", out int count));
        Assert.Equal(42, count);
        var result = Result<int, Error>.Err(error);
        var nested = JsonSerializer.Deserialize<Result<int, Error>>(JsonSerializer.Serialize(result, options), options);
        Assert.True(nested.TryGetError(out var nestedError));
        Assert.True(nestedError.Source!.TryGetMetadata("data", out MetadataValue nestedMetadata));
        Assert.Equal(new MetadataValue(7), nestedMetadata);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Error>(json, FactoryOptions()));
        Assert.Throws<JsonException>(() => JsonSerializer.Serialize(error, FactoryOptions()));
    }

    [Fact]
    public void Factory_CustomMetadata_RejectsInvalidRegistrations()
    {
        Assert.Throws<ArgumentNullException>(() => new EsoxJsonConverterFactory(null!));
        Assert.Throws<ArgumentException>(() => new EsoxJsonConverterFactory(new Dictionary<string, System.Text.Json.Serialization.Metadata.JsonTypeInfo>
        {
            ["duplicate-int"] = TestJsonContext.Default.Int32
        }));
        Assert.Throws<ArgumentException>(() => new EsoxJsonConverterFactory(new Dictionary<string, System.Text.Json.Serialization.Metadata.JsonTypeInfo>
        {
            [""] = TestJsonContext.Default.MetadataValue
        }));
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
        options.Converters.Add(new ExtendedResultJsonConverter<Payload, string>());
        options.Converters.Add(new OptionJsonConverter<Payload>());
        options.Converters.Add(new ValidationJsonConverter<Payload, string>());
        options.Converters.Add(new EitherJsonConverter<Payload, string>());
        options.Converters.Add(new ErrorJsonConverter());
        var context = new TestJsonContext(options);
        var result = Result<Payload, string>.Ok(new Payload("hi"));
        var json = JsonSerializer.Serialize(result, context.ResultPayloadString);
        Assert.Contains("\"name\":\"hi\"", json);
        Assert.Equal(result, JsonSerializer.Deserialize(json, context.ResultPayloadString));
        var extendedSuccess = ExtendedResult<Payload, string>.Ok(new Payload("extended"));
        var extendedFailure = ExtendedResult<Payload, string>.Err("error");
        var extendedJson = JsonSerializer.Serialize(extendedSuccess, context.ExtendedResultPayloadString);
        Assert.Equal("{\"case\":\"ok\",\"value\":{\"name\":\"extended\"}}", extendedJson);
        Assert.Equal(extendedSuccess, JsonSerializer.Deserialize(extendedJson, context.ExtendedResultPayloadString));
        Assert.Equal(extendedFailure, JsonSerializer.Deserialize(JsonSerializer.Serialize(extendedFailure, context.ExtendedResultPayloadString), context.ExtendedResultPayloadString));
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
[JsonSerializable(typeof(ExtendedResult<Payload, string>))]
[JsonSerializable(typeof(Option<Payload>))]
[JsonSerializable(typeof(Either<Payload, string>))]
[JsonSerializable(typeof(Validation<Payload, string>))]
[JsonSerializable(typeof(Error))]
[JsonSerializable(typeof(Payload))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(MetadataValue))]
public partial class TestJsonContext : JsonSerializerContext;
