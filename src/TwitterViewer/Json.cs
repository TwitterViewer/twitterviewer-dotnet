using System.Text.Json;

namespace TwitterViewer;

internal static class Json
{
    /// <summary>camelCase names; unknown properties are ignored, so newer servers may add fields.</summary>
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    internal static T Read<T>(byte[] body)
        where T : class
    {
        T? value;
        try
        {
            value = JsonSerializer.Deserialize<T>(body, Options);
        }
        catch (JsonException e)
        {
            throw new TwitterViewerException($"Could not read the server response as {typeof(T).Name}.", e);
        }

        return value ?? throw new TwitterViewerException("The server response was empty.");
    }
}
