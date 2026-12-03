using System;
using System.Threading;
using System.Threading.Tasks;

namespace TwitterViewer;

/// <summary>Configuration of a <see cref="TwitterViewerClient"/>. Read once, when the client is created.</summary>
public sealed class TwitterViewerClientOptions
{
    /// <summary>API key. Defaults to the <c>TWITTERVIEWER_API_KEY</c> environment variable.</summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Address of the service. Defaults to the <c>BaseAddress</c> of a supplied <c>HttpClient</c>, then the
    /// <c>TWITTERVIEWER_BASE_URL</c> environment variable, then <c>https://twitterviewer.ai</c>.
    /// </summary>
    public Uri? BaseUrl { get; set; }

    /// <summary>
    /// Time limit of each attempt, response body included. Default 90 seconds: longer than the 60 seconds the server
    /// waits for an identical request in progress, and shorter than the 100 seconds after which the network edge gives
    /// up. A supplied <c>HttpClient</c> also applies its own <c>Timeout</c> (100 seconds unless changed).
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(90);

    /// <summary>Retries after the first attempt; 0 turns retries off. Default 2.</summary>
    public int MaxRetries { get; set; } = 2;

    internal Func<string, string?> Environment { get; set; } = System.Environment.GetEnvironmentVariable;

    internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = Task.Delay;
}
