using System;
using System.Collections.Generic;

namespace TwitterViewer;

/// <summary>A photo, video or GIF.</summary>
public sealed class Media
{
    /// <summary>Media id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary><c>photo</c>, <c>video</c> or <c>gif</c>.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>Photo address; cover image for video and GIF.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Width in pixels.</summary>
    public int? Width { get; init; }

    /// <summary>Height in pixels.</summary>
    public int? Height { get; init; }

    /// <summary>Alternative text.</summary>
    public string? AltText { get; init; }

    /// <summary>Length in milliseconds.</summary>
    public double? DurationMs { get; init; }

    /// <summary>Video encodings.</summary>
    public IReadOnlyList<VideoVariant> Variants { get; init; } = Array.Empty<VideoVariant>();
}

/// <summary>One encoding of a video.</summary>
public sealed class VideoVariant
{
    /// <summary>Address.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary><c>video/mp4</c> or <c>application/x-mpegURL</c>.</summary>
    public string ContentType { get; init; } = string.Empty;

    /// <summary>Bits per second.</summary>
    public double? Bitrate { get; init; }

    /// <summary>Width in pixels.</summary>
    public int? Width { get; init; }

    /// <summary>Height in pixels.</summary>
    public int? Height { get; init; }
}
