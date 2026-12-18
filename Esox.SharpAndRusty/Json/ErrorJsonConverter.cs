using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Json;

/// <summary>Serializes error messages, kinds, source chains, optional stack traces and typed metadata.</summary>
public sealed class ErrorJsonConverter : JsonConverter<Error>
{
    private readonly Dictionary<string, JsonTypeInfo> _byName;
    private readonly Dictionary<Type, string> _byType;
    private readonly bool _includeStackTrace;

    /// <summary>Creates a converter with built-in metadata types, omitting stack traces.</summary>
    public ErrorJsonConverter() : this(false) { }

    /// <summary>Creates a converter with built-in metadata types.</summary>
    /// <param name="includeStackTrace">Whether to include stack traces, which may contain sensitive details.</param>
    public ErrorJsonConverter(bool includeStackTrace) : this(new Dictionary<string, JsonTypeInfo>(), includeStackTrace) { }

    /// <summary>Adds explicitly registered metadata types and omits stack traces.</summary>
    /// <param name="metadataTypes">Additional type names and source-generated JSON contracts.</param>
    public ErrorJsonConverter(IReadOnlyDictionary<string, JsonTypeInfo> metadataTypes) : this(metadataTypes, false) { }

    /// <summary>Adds explicitly registered metadata types and configures stack trace serialization.</summary>
    /// <param name="metadataTypes">Additional type names and source-generated JSON contracts.</param>
    /// <param name="includeStackTrace">Whether to include stack traces, which may contain sensitive details.</param>
    public ErrorJsonConverter(IReadOnlyDictionary<string, JsonTypeInfo> metadataTypes, bool includeStackTrace)
    {
        ArgumentNullException.ThrowIfNull(metadataTypes);
        _includeStackTrace = includeStackTrace;
        _byName = new Dictionary<string, JsonTypeInfo>(StringComparer.Ordinal);
        _byType = new Dictionary<Type, string>();
        ErrorMetadataJsonContext context = ErrorMetadataJsonContext.Default;
        foreach (Type type in new[] { typeof(string), typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal), typeof(char), typeof(DateTime), typeof(DateTimeOffset), typeof(TimeSpan), typeof(Guid) })
            Add(type.FullName!, context.GetTypeInfo(type)!);
        foreach (KeyValuePair<string, JsonTypeInfo> pair in metadataTypes) Add(pair.Key, pair.Value);
    }

    private void Add(string name, JsonTypeInfo typeInfo)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(typeInfo);
        if (_byName.ContainsKey(name) || _byType.ContainsKey(typeInfo.Type))
        {
            throw new ArgumentException($"Duplicate metadata type registration: '{name}'.", nameof(typeInfo));
        }

        _byName.Add(name, typeInfo);
        _byType.Add(typeInfo.Type, name);
    }

    /// <inheritdoc />
    public override Error Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return ReadError(document.RootElement);
    }

    private Error ReadError(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Expected an error object.");
        }

        string? message = null;
        ErrorKind? kind = null;
        Error? source = null;
        string? stackTrace = null;
        ImmutableDictionary<string, object>? metadata = null;
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                throw new JsonException($"Duplicate error property '{property.Name}'.");
            }

            switch (property.Name)
            {
                case "message" when property.Value.ValueKind == JsonValueKind.String:
                    message = property.Value.GetString();
                    break;
                case "kind" when property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out int number)
                                 && Enum.IsDefined(typeof(ErrorKind), number):
                    kind = (ErrorKind)number;
                    break;
                case "source" when property.Value.ValueKind == JsonValueKind.Null:
                    break;
                case "source":
                    source = ReadError(property.Value);
                    break;
                case "stackTrace" when property.Value.ValueKind == JsonValueKind.Null:
                    break;
                case "stackTrace" when property.Value.ValueKind == JsonValueKind.String:
                    stackTrace = property.Value.GetString();
                    break;
                case "metadata":
                    metadata = ReadMetadata(property.Value);
                    break;
                default: throw new JsonException($"Unexpected or invalid error property '{property.Name}'.");
            }
        }
        if (message is null || kind is null)
        {
            throw new JsonException("An error requires a message and kind.");
        }

        return new Error(message, kind.Value, source, stackTrace, metadata);
    }

    private ImmutableDictionary<string, object> ReadMetadata(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Metadata must be an object.");
        }

        ImmutableDictionary<string, object>.Builder builder = ImmutableDictionary.CreateBuilder<string, object>(StringComparer.Ordinal);
        foreach (JsonProperty entry in root.EnumerateObject())
        {
            if (builder.ContainsKey(entry.Name))
            {
                throw new JsonException($"Duplicate metadata key '{entry.Name}'.");
            }

            (string name, JsonElement value, bool hasValue) = UnionJson.Read(entry.Value);
            if (!hasValue || !_byName.TryGetValue(name, out JsonTypeInfo? typeInfo))
            {
                throw new JsonException($"Unregistered or invalid metadata type '{name}'.");
            }

            object deserialized = value.Deserialize(typeInfo) ?? throw new JsonException("Metadata values cannot be null.");
            if (deserialized.GetType() != typeInfo.Type)
            {
                throw new JsonException($"Metadata value does not match registered type '{name}'.");
            }

            builder.Add(entry.Name, deserialized);
        }
        return builder.ToImmutable();
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Error value, JsonSerializerOptions options) => WriteError(writer, value);

    private void WriteError(Utf8JsonWriter writer, Error error)
    {
        if (!Enum.IsDefined(typeof(ErrorKind), error.Kind))
        {
            throw new JsonException($"Invalid error kind '{error.Kind}'.");
        }

        writer.WriteStartObject();
        writer.WriteString("message", error.Message);
        writer.WriteNumber("kind", (int)error.Kind);
        writer.WritePropertyName("source");
        if (error.Source is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            WriteError(writer, error.Source);
        }

        if (_includeStackTrace)
        {
            writer.WriteString("stackTrace", error.StackTrace);
        }

        writer.WriteStartObject("metadata");
        if (error.Metadata is not null)
        {
            foreach (KeyValuePair<string, object> entry in error.Metadata)
            {
                if (!_byType.TryGetValue(entry.Value.GetType(), out string? name))
                {
                    throw new JsonException($"Metadata type '{entry.Value.GetType()}' is not registered.");
                }

                writer.WritePropertyName(entry.Key);
                UnionJson.Start(writer, name);
                writer.WritePropertyName("value");
                JsonSerializer.Serialize(writer, entry.Value, _byName[name]);
                writer.WriteEndObject();
            }
        }
        writer.WriteEndObject();
        writer.WriteEndObject();
    }
}

[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(byte))]
[JsonSerializable(typeof(sbyte))]
[JsonSerializable(typeof(short))]
[JsonSerializable(typeof(ushort))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(uint))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(ulong))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(char))]
[JsonSerializable(typeof(DateTime))]
[JsonSerializable(typeof(DateTimeOffset))]
[JsonSerializable(typeof(TimeSpan))]
[JsonSerializable(typeof(Guid))]
internal partial class ErrorMetadataJsonContext : JsonSerializerContext;
