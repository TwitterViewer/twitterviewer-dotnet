using System.Collections.Generic;

namespace TwitterViewer;

/// <summary>What to convert when the link points to a post. Profile links always return recent posts.</summary>
public enum ConvertScope
{
    /// <summary>The author's connected posts (server default).</summary>
    Thread,

    /// <summary>Only the linked post.</summary>
    Post,

    /// <summary>The thread plus the first page of replies.</summary>
    Conversation,
}

/// <summary>Output format of a conversion.</summary>
public enum ConvertFormat
{
    /// <summary>Markdown.</summary>
    Markdown,

    /// <summary>Obsidian Markdown with YAML front matter.</summary>
    Obsidian,

    /// <summary>Plain text.</summary>
    Text,

    /// <summary>JSON.</summary>
    Json,

    /// <summary>Server-side PDF.</summary>
    Pdf,
}

/// <summary>Which posts show engagement numbers in the rendered document. JSON posts always carry their counts.</summary>
public enum StatsMode
{
    /// <summary>Every post (server default).</summary>
    All,

    /// <summary>The first post only.</summary>
    Root,

    /// <summary>No numbers.</summary>
    Off,
}

/// <summary>Page size of a PDF.</summary>
public enum PaperSize
{
    /// <summary>A4 (server default).</summary>
    A4,

    /// <summary>US Letter.</summary>
    Letter,
}

/// <summary>Options of a conversion. Only the properties you set are sent; everything else uses the server default.</summary>
public sealed class ConvertOptions
{
    /// <summary>Post links only.</summary>
    public ConvertScope? Scope { get; set; }

    /// <summary>Output format.</summary>
    public ConvertFormat? Format { get; set; }

    /// <summary>Engagement numbers in the rendered document.</summary>
    public StatsMode? Stats { get; set; }

    /// <summary>Profile links only: how many recent posts, 1 to 200 (default 20). Fewer can come back.</summary>
    public int? Max { get; set; }

    /// <summary>Profile links only: include the account's replies.</summary>
    public bool? IncludeReplies { get; set; }

    /// <summary>Profile links only: include reposts.</summary>
    public bool? IncludeReposts { get; set; }

    /// <summary>Page size when the format is PDF.</summary>
    public PaperSize? Paper { get; set; }

    internal ConvertOptions WithFormat(ConvertFormat format)
    {
        var copy = (ConvertOptions)MemberwiseClone();
        copy.Format = format;
        return copy;
    }

    /// <summary>The options in API spelling. Values are strings, integers or booleans.</summary>
    internal List<KeyValuePair<string, object>> ToParameters()
    {
        var parameters = new List<KeyValuePair<string, object>>();
        void Add(string name, object? value)
        {
            if (value is not null)
            {
                parameters.Add(new KeyValuePair<string, object>(name, value));
            }
        }

        Add("scope", Scope is { } scope ? WireName(scope) : null);
        Add("format", Format is { } format ? WireName(format) : null);
        Add("stats", Stats is { } stats ? WireName(stats) : null);
        Add("max", Max);
        Add("replies", IncludeReplies);
        Add("reposts", IncludeReposts);
        Add("paper", Paper is { } paper ? WireName(paper) : null);
        return parameters;
    }

    /// <summary>Every API value is the lower-case member name.</summary>
    internal static string WireName<TEnum>(TEnum value)
        where TEnum : struct, System.Enum => value.ToString().ToLowerInvariant();
}
