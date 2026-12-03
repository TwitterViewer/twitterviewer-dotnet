using System;
using System.Collections.Generic;

namespace TwitterViewer;

/// <summary>A long-form X article.</summary>
public sealed class Article
{
    /// <summary>Article id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Article body as Markdown; preview text when the body is not available.</summary>
    public string Markdown { get; init; } = string.Empty;

    /// <summary>Cover image.</summary>
    public string? CoverUrl { get; init; }

    /// <summary>Article address.</summary>
    public string Url { get; init; } = string.Empty;
}

/// <summary>A poll attached to a post.</summary>
public sealed class Poll
{
    /// <summary>Choices.</summary>
    public IReadOnlyList<PollOption> Options { get; init; } = Array.Empty<PollOption>();

    /// <summary>Total votes.</summary>
    public long? TotalVotes { get; init; }

    /// <summary>When voting ends.</summary>
    public DateTimeOffset? EndsAt { get; init; }

    /// <summary>Whether voting has ended.</summary>
    public bool Ended { get; init; }
}

/// <summary>One choice of a poll.</summary>
public sealed class PollOption
{
    /// <summary>Text of the choice.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Votes.</summary>
    public long? Votes { get; init; }
}

/// <summary>A link preview.</summary>
public sealed class Card
{
    /// <summary>Link.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Title.</summary>
    public string? Title { get; init; }

    /// <summary>Description.</summary>
    public string? Description { get; init; }

    /// <summary>Domain.</summary>
    public string? Domain { get; init; }

    /// <summary>Image.</summary>
    public string? ImageUrl { get; init; }
}
