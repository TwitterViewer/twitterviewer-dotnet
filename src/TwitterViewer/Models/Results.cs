using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace TwitterViewer;

/// <summary>Credits of one request.</summary>
public sealed class Billing
{
    /// <summary>Credits charged.</summary>
    public long Charged { get; init; }

    /// <summary>Credits left; a very large fixed number for accounts without a credit limit.</summary>
    public long Remaining { get; init; }
}

/// <summary>A converted post, thread or profile.</summary>
public sealed class ConvertResult
{
    /// <summary><c>post</c>, <c>thread</c>, <c>conversation</c> or <c>profile</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Source address on X.</summary>
    public string SourceUrl { get; init; } = string.Empty;

    /// <summary>A <see cref="User"/> when the full profile is available.</summary>
    [JsonConverter(typeof(AuthorConverter))]
    public UserLite Author { get; init; } = new();

    /// <summary>The document as Markdown, or Obsidian Markdown when that format was requested.</summary>
    public string Markdown { get; init; } = string.Empty;

    /// <summary>The same content as plain text.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>The posts.</summary>
    public IReadOnlyList<Tweet> Posts { get; init; } = Array.Empty<Tweet>();

    /// <summary>Filled only for the conversation scope.</summary>
    public IReadOnlyList<Tweet> Replies { get; init; } = Array.Empty<Tweet>();

    /// <summary>Posts, replies and quoted posts in this result; the credit cost of a first request.</summary>
    public int PostsReturned { get; init; }

    /// <summary>Number of words.</summary>
    public int WordCount { get; init; }

    /// <summary>Credits of this request.</summary>
    public Billing Credits { get; init; } = new();
}

/// <summary>Replies under a post.</summary>
public sealed class RepliesResult
{
    /// <summary>Address of the post.</summary>
    public string SourceUrl { get; init; } = string.Empty;

    /// <summary>The replies.</summary>
    public IReadOnlyList<Tweet> Replies { get; init; } = Array.Empty<Tweet>();

    /// <summary>Number of <see cref="Replies"/>. Quoted posts are not counted here but are charged.</summary>
    public int PostsReturned { get; init; }

    /// <summary>Credits of this request.</summary>
    public Billing Credits { get; init; } = new();
}
