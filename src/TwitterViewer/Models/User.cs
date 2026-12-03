using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace TwitterViewer;

/// <summary>The author fields every post carries.</summary>
public class UserLite
{
    /// <summary>User id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Username without <c>@</c>.</summary>
    public string Handle { get; init; } = string.Empty;

    /// <summary>Display name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Avatar address.</summary>
    public string? AvatarUrl { get; init; }

    /// <summary>Whether the account is verified.</summary>
    public bool Verified { get; init; }

    /// <summary><c>blue</c>, <c>business</c> or <c>government</c>.</summary>
    public string? VerifiedType { get; init; }

    /// <summary>Whether the account is protected.</summary>
    [JsonPropertyName("protected")]
    public bool IsProtected { get; init; }
}

/// <summary>A full profile.</summary>
public sealed class User : UserLite
{
    /// <summary>Banner address.</summary>
    public string? BannerUrl { get; init; }

    /// <summary>Profile description.</summary>
    public string Bio { get; init; } = string.Empty;

    /// <summary>Location.</summary>
    public string? Location { get; init; }

    /// <summary>Website.</summary>
    public string? Website { get; init; }

    /// <summary>Follower count.</summary>
    public long? Followers { get; init; }

    /// <summary>Following count.</summary>
    public long? Following { get; init; }

    /// <summary>Number of posts.</summary>
    public long? PostsCount { get; init; }

    /// <summary>Number of likes.</summary>
    public long? LikesCount { get; init; }

    /// <summary>Number of media.</summary>
    public long? MediaCount { get; init; }

    /// <summary>When the account was created.</summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>Ids of pinned posts.</summary>
    public IReadOnlyList<string> PinnedTweetIds { get; init; } = Array.Empty<string>();
}
