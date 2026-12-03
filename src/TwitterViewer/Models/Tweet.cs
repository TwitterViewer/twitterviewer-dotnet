using System;
using System.Collections.Generic;

namespace TwitterViewer;

/// <summary>A post.</summary>
public sealed class Tweet
{
    /// <summary>Post id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Post address.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Author.</summary>
    public UserLite Author { get; init; } = new();

    /// <summary>Post text.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Language.</summary>
    public string? Lang { get; init; }

    /// <summary>When it was posted.</summary>
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Replies.</summary>
    public long? ReplyCount { get; init; }

    /// <summary>Reposts.</summary>
    public long? RepostCount { get; init; }

    /// <summary>Likes.</summary>
    public long? LikeCount { get; init; }

    /// <summary>Quotes.</summary>
    public long? QuoteCount { get; init; }

    /// <summary>Bookmarks.</summary>
    public long? BookmarkCount { get; init; }

    /// <summary>Views.</summary>
    public long? ViewCount { get; init; }

    /// <summary>Attached media.</summary>
    public IReadOnlyList<Media> Media { get; init; } = Array.Empty<Media>();

    /// <summary>The quoted post.</summary>
    public Tweet? Quoted { get; init; }

    /// <summary>Who reposted it.</summary>
    public UserLite? RepostedBy { get; init; }

    /// <summary>The post it replies to.</summary>
    public ReplyTarget? InReplyTo { get; init; }

    /// <summary>Conversation id.</summary>
    public string? ConversationId { get; init; }

    /// <summary>Whether it is pinned.</summary>
    public bool Pinned { get; init; }

    /// <summary>Attached article.</summary>
    public Article? Article { get; init; }

    /// <summary>Attached poll.</summary>
    public Poll? Poll { get; init; }

    /// <summary>Link preview.</summary>
    public Card? Card { get; init; }

    /// <summary>Community note.</summary>
    public string? CommunityNote { get; init; }

    /// <summary>Marked as sensitive.</summary>
    public bool? Sensitive { get; init; }
}

/// <summary>The post being replied to.</summary>
public sealed class ReplyTarget
{
    /// <summary>Post id.</summary>
    public string TweetId { get; init; } = string.Empty;

    /// <summary>Author's username.</summary>
    public string Handle { get; init; } = string.Empty;
}
