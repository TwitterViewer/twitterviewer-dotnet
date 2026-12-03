using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TwitterViewer.Tests;

/// <summary>A scripted transport. Queued replies are used in order; the last one repeats.</summary>
internal sealed class FakeHandler : HttpMessageHandler
{
    internal sealed record Sent(HttpMethod Method, Uri Uri, Dictionary<string, string> Headers, string? Body);

    private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> _replies = new();

    internal List<Sent> Requests { get; } = new();

    /// <summary>Delays the client asked for between attempts; nothing actually waits.</summary>
    internal List<TimeSpan> Delays { get; } = new();

    internal Sent Only => Requests.Single();

    internal TwitterViewerClientOptions Options(int maxRetries = 2) => new()
    {
        ApiKey = "tv_live_test",
        MaxRetries = maxRetries,
        Environment = _ => null,
        Delay = (delay, _) =>
        {
            Delays.Add(delay);
            return Task.CompletedTask;
        },
    };

    internal TwitterViewerClient Client(int maxRetries = 2) => new(new HttpClient(this), Options(maxRetries));

    internal FakeHandler Reply(Func<CancellationToken, Task<HttpResponseMessage>> reply)
    {
        _replies.Enqueue(reply);
        return this;
    }

    internal FakeHandler Reply(
        int status, string contentType, byte[] body, params (string Name, string Value)[] headers) =>
        Reply(_ =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)status) { Content = new ByteArrayContent(body) };
            response.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
            foreach (var (name, value) in headers)
            {
                if (!response.Headers.TryAddWithoutValidation(name, value))
                {
                    response.Content.Headers.TryAddWithoutValidation(name, value);
                }
            }

            return Task.FromResult(response);
        });

    internal FakeHandler Json(string body, int status = 200) =>
        Reply(status, "application/json", Encoding.UTF8.GetBytes(body));

    internal FakeHandler Error(int status, string code, string extra = "") =>
        Json($$$"""{"error":{"code":"{{{code}}}","message":"nope"{{{extra}}}}}""", status);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers
            .Concat(request.Content?.Headers ?? Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>())
            .ToDictionary(h => h.Key, h => string.Join(" ", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new Sent(request.Method, request.RequestUri!, headers, body));
        if (_replies.Count == 0)
        {
            throw new InvalidOperationException("No reply queued");
        }

        var reply = _replies.Count > 1 ? _replies.Dequeue() : _replies.Peek();
        return await reply(cancellationToken);
    }
}
