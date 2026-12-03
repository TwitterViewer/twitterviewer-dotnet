using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TwitterViewer;

/// <summary>Reads an author as a <see cref="User"/> when the JSON holds the full profile.</summary>
internal sealed class AuthorConverter : JsonConverter<UserLite>
{
    public override UserLite? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var author = document.RootElement;
        return author.TryGetProperty("bio", out _)
            ? author.Deserialize<User>(options)
            : author.Deserialize<UserLite>(options);
    }

    public override void Write(Utf8JsonWriter writer, UserLite value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, value.GetType(), options);
}
