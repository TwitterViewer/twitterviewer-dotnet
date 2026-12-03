using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TwitterViewer;

/// <summary>
/// Client of the TwitterViewer API. Thread-safe; create one and reuse it.
/// </summary>
/// <remarks>
/// <para>
/// Methods throw <see cref="TwitterViewerApiException"/> when the server answers with an error,
/// <see cref="TwitterViewerConnectionException"/> when no response arrives and
/// <see cref="OperationCanceledException"/> when you cancel.
/// </para>
/// <para>
/// The API needs a Plus plan: without it every call throws <see cref="TwitterViewerApiException"/> with status 402,
/// code <c>LIMIT_REACHED</c> and reason <c>PLUS_REQUIRED</c>.
/// </para>
/// <para>
/// Connection failures, timeouts, dropped connections, 429 and 5xx responses are retried up to
/// <see cref="TwitterViewerClientOptions.MaxRetries"/> times. Retrying is safe: a request repeated within 10 minutes
/// returns the first result and is not charged again. 501 and every other 4xx, including 402, are never retried.
/// Neither is a response asking to wait longer than <see cref="MaxRetryAfter"/>.
/// </para>
/// </remarks>
public class TwitterViewerClient
{
    private const string DefaultBaseUrl = "https://twitterviewer.ai";
    private const string ApiKeyVariable = "TWITTERVIEWER_API_KEY";
    private const string BaseUrlVariable = "TWITTERVIEWER_BASE_URL";
    private const string JsonType = "application/json";
    private const double BackoffBaseMilliseconds = 500;
    private const double BackoffMaxMilliseconds = 8_000;

    /// <summary>A longer <c>retryAfterSec</c> than this is reported to the caller instead of waited out.</summary>
    public static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(120);

    private static readonly Regex HandlePattern = new(@"\A@?[A-Za-z0-9_]{1,15}\z", RegexOptions.CultureInvariant);
    private static readonly Regex PostIdPattern = new(@"\A[0-9]{1,25}\z", RegexOptions.CultureInvariant);
    private static readonly Lazy<HttpClient> SharedHttpClient = new(CreateSharedHttpClient);
    private static readonly string UserAgent =
        "twitterviewer-dotnet/" + typeof(TwitterViewerClient).Assembly.GetName().Version!.ToString(3);

    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly string _baseUrl;
    private readonly TimeSpan _timeout;
    private readonly int _maxRetries;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    /// <summary>A client configured from the environment variables.</summary>
    public TwitterViewerClient()
        : this(new TwitterViewerClientOptions())
    {
    }

    /// <summary>A client with the given API key.</summary>
    public TwitterViewerClient(string apiKey)
        : this(new TwitterViewerClientOptions { ApiKey = apiKey })
    {
    }

    /// <summary>A client with the given options.</summary>
    public TwitterViewerClient(TwitterViewerClientOptions options)
        : this(SharedHttpClient.Value, options ?? throw new ArgumentNullException(nameof(options)))
    {
    }

    /// <summary>
    /// A client that sends through your <see cref="HttpClient"/>, for example one from <c>IHttpClientFactory</c>. The
    /// client is not modified and not disposed.
    /// </summary>
    public TwitterViewerClient(HttpClient httpClient, TwitterViewerClientOptions? options = null)
    {
        _http = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        options ??= new TwitterViewerClientOptions();

        _apiKey = FirstNonBlank(options.ApiKey, options.Environment(ApiKeyVariable))
            ?? throw new ArgumentException(
                $"No API key. Set TwitterViewerClientOptions.ApiKey or {ApiKeyVariable}. Create one at {DefaultBaseUrl}/account/api",
                nameof(options));

        var configured = options.BaseUrl ?? httpClient.BaseAddress;
        var baseUrl = configured?.OriginalString
            ?? FirstNonBlank(options.Environment(BaseUrlVariable), DefaultBaseUrl)!;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var parsed)
            || (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException($"The base URL must be an http(s) address: {baseUrl}", nameof(options));
        }

        _baseUrl = baseUrl.TrimEnd('/');

        if (options.Timeout <= TimeSpan.Zero && options.Timeout != System.Threading.Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Timeout must be positive.");
        }

        if (options.MaxRetries < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxRetries must not be negative.");
        }

        _timeout = options.Timeout;
        _maxRetries = options.MaxRetries;
        _delay = options.Delay;
    }

    /// <summary>The base URL requests are sent to, without a trailing slash.</summary>
    public string BaseUrl => _baseUrl;

    /// <summary>Converts a post, thread or profile (<c>POST /api/v1/convert</c>).</summary>
    /// <param name="url">A link to an X post or profile, or an <c>@handle</c>.</param>
    /// <param name="options">Any format except <see cref="ConvertFormat.Pdf"/>; use <see cref="ConvertPdfAsync"/> for that.</param>
    /// <param name="cancellationToken">Stops the request and its retries.</param>
    public Task<ConvertResult> ConvertAsync(
        string url, ConvertOptions? options = null, CancellationToken cancellationToken = default)
    {
        var body = ToBody(ConvertParameters(url, JsonCapable(options)));
        return SendJsonAsync<ConvertResult>(HttpMethod.Post, "/api/v1/convert", body, cancellationToken);
    }

    /// <summary>Same as <see cref="ConvertAsync"/>, sent as <c>GET /api/v1/convert</c>.</summary>
    public Task<ConvertResult> ConvertByQueryAsync(
        string url, ConvertOptions? options = null, CancellationToken cancellationToken = default)
    {
        var path = "/api/v1/convert" + Query(ConvertParameters(url, JsonCapable(options)));
        return SendJsonAsync<ConvertResult>(HttpMethod.Get, path, null, cancellationToken);
    }

    /// <summary>
    /// Converts a link and returns the document body itself: Markdown (default), Obsidian Markdown, plain text or PDF,
    /// depending on <see cref="ConvertOptions.Format"/>.
    /// </summary>
    public Task<RenderedDocument> ConvertDocumentAsync(
        string url, ConvertOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new ConvertOptions();
        var format = options.Format ?? ConvertFormat.Markdown;
        if (format == ConvertFormat.Json)
        {
            throw new ArgumentException("Use ConvertAsync for ConvertFormat.Json.", nameof(options));
        }

        var accept = format switch
        {
            ConvertFormat.Pdf => "application/pdf",
            ConvertFormat.Text => "text/plain",
            _ => "text/markdown",
        };
        var body = ToBody(ConvertParameters(url, options.WithFormat(format)));
        return SendAsync(HttpMethod.Post, "/api/v1/convert", body, accept, ToDocument, cancellationToken);
    }

    /// <summary>
    /// Converts a link to a PDF rendered by the server. <see cref="ConvertOptions.Format"/> is ignored.
    /// </summary>
    public Task<RenderedDocument> ConvertPdfAsync(
        string url, ConvertOptions? options = null, CancellationToken cancellationToken = default) =>
        ConvertDocumentAsync(url, (options ?? new ConvertOptions()).WithFormat(ConvertFormat.Pdf), cancellationToken);

    /// <summary>Reads the replies under a post.</summary>
    /// <param name="postUrl">A link to an X post.</param>
    /// <param name="max">1 to 100 (default 20); fewer can come back.</param>
    /// <param name="cancellationToken">Stops the request and its retries.</param>
    public Task<RepliesResult> GetRepliesAsync(
        string postUrl, int? max = null, CancellationToken cancellationToken = default)
    {
        var path = "/api/v1/replies" + Query(WithMax("url", postUrl ?? throw new ArgumentNullException(nameof(postUrl)), max));
        return SendJsonAsync<RepliesResult>(HttpMethod.Get, path, null, cancellationToken);
    }

    /// <summary>The credit balance. Costs no credits, but counts toward the rate limit.</summary>
    public Task<CreditBalance> GetCreditsAsync(CancellationToken cancellationToken = default) =>
        SendJsonAsync<CreditBalance>(HttpMethod.Get, "/api/v1/credits", null, cancellationToken);

    /// <summary>Recent posts of a profile (<c>GET /api/v1/swap/{handle}</c>).</summary>
    /// <param name="handle">X username, with or without <c>@</c>.</param>
    /// <param name="options">
    /// Markdown unless a format is set; for <see cref="ConvertFormat.Json"/> call
    /// <see cref="RenderedDocument.ToConvertResult"/>.
    /// </param>
    /// <param name="cancellationToken">Stops the request and its retries.</param>
    public Task<RenderedDocument> SwapProfileAsync(
        string handle, ConvertOptions? options = null, CancellationToken cancellationToken = default) =>
        SwapAsync("/api/v1/swap/" + HandleSegment(handle), options, cancellationToken);

    /// <summary>A post or thread (<c>GET /api/v1/swap/{handle}/status/{id}</c>).</summary>
    /// <param name="handle">X username, with or without <c>@</c>.</param>
    /// <param name="id">Post id.</param>
    /// <param name="options">Markdown unless a format is set.</param>
    /// <param name="cancellationToken">Stops the request and its retries.</param>
    public Task<RenderedDocument> SwapPostAsync(
        string handle, string id, ConvertOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (id is null || !PostIdPattern.IsMatch(id))
        {
            throw new ArgumentException($"Not a post id: {id}", nameof(id));
        }

        return SwapAsync($"/api/v1/swap/{HandleSegment(handle)}/status/{id}", options, cancellationToken);
    }

    private Task<RenderedDocument> SwapAsync(string path, ConvertOptions? options, CancellationToken cancellationToken)
    {
        // The Accept header must not contain text/html; the format comes from the query string.
        const string accept = "text/markdown, text/plain, application/pdf, application/json";
        var query = Query((options ?? new ConvertOptions()).ToParameters());
        return SendAsync(HttpMethod.Get, path + query, null, accept, ToDocument, cancellationToken);
    }

    private static string HandleSegment(string handle) =>
        handle is not null && HandlePattern.IsMatch(handle)
            ? handle.TrimStart('@')
            : throw new ArgumentException($"Not an X username: {handle}", nameof(handle));

    private static ConvertOptions JsonCapable(ConvertOptions? options) =>
        options?.Format == ConvertFormat.Pdf
            ? throw new ArgumentException("A PDF is not a ConvertResult; use ConvertPdfAsync.", nameof(options))
            : options ?? new ConvertOptions();

    private static List<KeyValuePair<string, object>> ConvertParameters(string url, ConvertOptions options)
    {
        var parameters = options.ToParameters();
        parameters.Insert(0, new KeyValuePair<string, object>("url", url ?? throw new ArgumentNullException(nameof(url))));
        return parameters;
    }

    private static List<KeyValuePair<string, object>> WithMax(string name, string value, int? max)
    {
        var parameters = new List<KeyValuePair<string, object>> { new(name, value) };
        if (max is { } limit)
        {
            parameters.Add(new KeyValuePair<string, object>("max", limit));
        }

        return parameters;
    }

    private static byte[] ToBody(List<KeyValuePair<string, object>> parameters) =>
        JsonSerializer.SerializeToUtf8Bytes(parameters.ToDictionary(p => p.Key, p => p.Value), Json.Options);

    private static string Query(List<KeyValuePair<string, object>> parameters)
    {
        var pairs = parameters.Select(p =>
        {
            var value = p.Value is bool flag
                ? (flag ? "true" : "false")
                : Convert.ToString(p.Value, CultureInfo.InvariantCulture)!;
            return Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(value);
        });
        var query = string.Join("&", pairs);
        return query.Length == 0 ? query : "?" + query;
    }

    private Task<T> SendJsonAsync<T>(HttpMethod method, string path, byte[]? body, CancellationToken cancellationToken)
        where T : class =>
        SendAsync(method, path, body, JsonType, (_, content) => Json.Read<T>(content), cancellationToken);

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string path,
        byte[]? body,
        string accept,
        Func<HttpResponseMessage, byte[], T> read,
        CancellationToken cancellationToken)
    {
        for (var retries = 0; ; retries++)
        {
            TwitterViewerException failure;
            try
            {
                return await SendOnceAsync(method, path, body, accept, read, cancellationToken).ConfigureAwait(false);
            }
            catch (TwitterViewerException e) when (retries < _maxRetries && IsRetryable(e))
            {
                failure = e;
            }

            await _delay(RetryDelay(failure, retries), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<T> SendOnceAsync<T>(
        HttpMethod method,
        string path,
        byte[]? body,
        string accept,
        Func<HttpResponseMessage, byte[], T> read,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(_baseUrl + path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        request.Headers.TryAddWithoutValidation("Accept", accept);
        request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
        if (body is not null)
        {
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(JsonType);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            // The default completion option buffers the body inside SendAsync, so the token covers the download too.
            using var response = await _http.SendAsync(request, timeout.Token).ConfigureAwait(false);
            var content = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            return response.IsSuccessStatusCode ? read(response, content) : throw ToApiException(response, content);
        }
        catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            // Ours or HttpClient.Timeout: either way the attempt ran out of time.
            throw new TwitterViewerConnectionException($"Request to {_baseUrl} timed out.", true, e);
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var detail = e.InnerException?.Message ?? e.Message;
            throw new TwitterViewerConnectionException($"Request to {_baseUrl} failed: {detail}", false, e);
        }
    }

    private static bool IsRetryable(TwitterViewerException error) => error switch
    {
        TwitterViewerConnectionException => true,
        // 501: no data source can serve the request, and the server caches that answer.
        TwitterViewerApiException api =>
            (api.Status == 429 || (api.Status >= 500 && api.Status != 501))
            && (api.RetryAfterSeconds ?? 0) <= MaxRetryAfter.TotalSeconds,
        _ => false,
    };

    /// <summary>The server's retryAfterSec when given, otherwise exponential backoff with jitter.</summary>
    private static TimeSpan RetryDelay(TwitterViewerException error, int retries)
    {
        if (error is TwitterViewerApiException { RetryAfterSeconds: { } seconds })
        {
            return TimeSpan.FromSeconds(seconds);
        }

        var ceiling = Math.Min(BackoffMaxMilliseconds, BackoffBaseMilliseconds * Math.Pow(2, retries));
        double jitter;
#if NET8_0_OR_GREATER
        jitter = Random.Shared.NextDouble();
#else
        jitter = new Random(Guid.NewGuid().GetHashCode()).NextDouble();
#endif
        return TimeSpan.FromMilliseconds(ceiling * (0.5 + (jitter / 2)));
    }

    private static TwitterViewerApiException ToApiException(HttpResponseMessage response, byte[] content)
    {
        var status = (int)response.StatusCode;
        string? code = null;
        var message = $"HTTP {status}";
        int? retryAfter = null;
        Dictionary<string, JsonElement>? details = null;
        try
        {
            using var document = JsonDocument.Parse(content);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object)
            {
                if (error.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String)
                {
                    code = c.GetString();
                }

                if (error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                {
                    message = m.GetString()!;
                }

                if (error.TryGetProperty("retryAfterSec", out var r)
                    && r.ValueKind == JsonValueKind.Number
                    && r.TryGetInt32(out var seconds))
                {
                    retryAfter = Math.Max(0, seconds);
                }

                if (error.TryGetProperty("details", out var d) && d.ValueKind == JsonValueKind.Object)
                {
                    // Clone: the elements must outlive the document.
                    details = d.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
                }
            }
        }
        catch (JsonException)
        {
            // Not JSON, for example an HTML error page from a gateway: report the status alone.
        }

        if (retryAfter is null && response.Headers.RetryAfter?.Delta is { } delta)
        {
            retryAfter = (int)delta.TotalSeconds;
        }

        return new TwitterViewerApiException(status, code, message, retryAfter, details);
    }

    private static RenderedDocument ToDocument(HttpResponseMessage response, byte[] content)
    {
        long? Number(string name) =>
            response.Headers.TryGetValues(name, out var values)
            && long.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : null;

        var disposition = response.Content.Headers.ContentDisposition;
        return new RenderedDocument(content, response.Content.Headers.ContentType?.ToString() ?? string.Empty)
        {
            // FileNameStar is the decoded filename*, which carries the title in its own script.
            FileName = disposition?.FileNameStar ?? disposition?.FileName?.Trim('"'),
            PostsReturned = (int?)Number("x-posts-returned"),
            CreditsCharged = Number("x-credits-charged"),
            CreditsRemaining = Number("x-credits-remaining"),
            RateLimitRemaining = (int?)Number("x-ratelimit-remaining"),
        };
    }

    private static HttpClient CreateSharedHttpClient()
    {
#if NET8_0_OR_GREATER
        // Recycle pooled connections so a long-lived process follows DNS changes.
        var client = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) });
#else
        var client = new HttpClient();
#endif
        // Each attempt has its own time limit.
        client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
        return client;
    }

    private static string? FirstNonBlank(string? first, string? second) =>
        !string.IsNullOrWhiteSpace(first) ? first!.Trim()
        : !string.IsNullOrWhiteSpace(second) ? second!.Trim()
        : null;
}
