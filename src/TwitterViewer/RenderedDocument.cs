using System;
using System.Text;

namespace TwitterViewer;

/// <summary>A response body as the server sent it (Markdown, text, PDF or JSON) with the values of its headers.</summary>
public sealed class RenderedDocument
{
    internal RenderedDocument(byte[] content, string contentType)
    {
        Content = content;
        ContentType = contentType;
    }

    /// <summary>The raw body.</summary>
    public byte[] Content { get; }

    /// <summary>The <c>Content-Type</c> of the body.</summary>
    public string ContentType { get; }

    /// <summary>
    /// Suggested file name; only on PDF responses. Prefers <c>filename*</c>, which carries the title in its own script,
    /// over the ASCII fallback.
    /// </summary>
    public string? FileName { get; internal set; }

    /// <summary>Posts in the document, quoted posts included; only on Markdown and text bodies.</summary>
    public int? PostsReturned { get; internal set; }

    /// <summary>Credits charged by this request.</summary>
    public long? CreditsCharged { get; internal set; }

    /// <summary>Credits left after this request.</summary>
    public long? CreditsRemaining { get; internal set; }

    /// <summary>Requests left in the current minute; <see langword="null"/> for accounts without a limit.</summary>
    public int? RateLimitRemaining { get; internal set; }

    /// <summary>The body decoded as UTF-8. Not meaningful for PDF.</summary>
    public string AsString() => Encoding.UTF8.GetString(Content);

    /// <summary>Parses the body of a <see cref="ConvertFormat.Json"/> response.</summary>
    /// <exception cref="InvalidOperationException">The body is not JSON.</exception>
    public ConvertResult ToConvertResult()
    {
        if (!ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"The document is {ContentType}, not JSON; request ConvertFormat.Json.");
        }

        return Json.Read<ConvertResult>(Content);
    }
}
