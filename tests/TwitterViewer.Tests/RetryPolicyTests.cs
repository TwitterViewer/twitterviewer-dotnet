using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace TwitterViewer.Tests;

/// <summary>Every operation follows the same retry rules: the server never charges a repeated request twice.</summary>
public sealed class RetryPolicyTests
{
    private static readonly Dictionary<string, Func<TwitterViewerClient, Task>> Operations = new()
    {
        ["convert"] = c => c.ConvertAsync("@NASA", cancellationToken: Token),
        ["convertByQuery"] = c => c.ConvertByQueryAsync("@NASA", cancellationToken: Token),
        ["convertPdf"] = c => c.ConvertPdfAsync("@NASA", cancellationToken: Token),
        ["replies"] = c => c.GetRepliesAsync("https://x.com/NASA/status/1", cancellationToken: Token),
        ["credits"] = c => c.GetCreditsAsync(Token),
        ["swapProfile"] = c => c.SwapProfileAsync("NASA", cancellationToken: Token),
        ["swapPost"] = c => c.SwapPostAsync("NASA", "1", cancellationToken: Token),
    };

    public static TheoryData<string> Names => new(Operations.Keys);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static Task<TwitterViewerApiException> FailAsync(string name, FakeHandler handler) =>
        Assert.ThrowsAsync<TwitterViewerApiException>(() => Operations[name](handler.Client()));

    [Theory]
    [MemberData(nameof(Names))]
    public async Task GatewayErrorPagesAreRetried(string name)
    {
        var handler = new FakeHandler().Reply(502, "text/html", "<html>"u8.ToArray());

        await FailAsync(name, handler);

        Assert.Equal(3, handler.Requests.Count);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task TimeoutsAreRetried(string name)
    {
        var handler = new FakeHandler().Reply(async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        });
        var options = handler.Options();
        options.Timeout = TimeSpan.FromMilliseconds(50);

        await Assert.ThrowsAsync<TwitterViewerConnectionException>(
            () => Operations[name](new TwitterViewerClient(new HttpClient(handler), options)));

        Assert.Equal(3, handler.Requests.Count);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task DroppedConnectionsAreRetried(string name)
    {
        var handler = new FakeHandler().Reply(_ => throw new IOException("connection reset"));

        await Assert.ThrowsAsync<TwitterViewerConnectionException>(() => Operations[name](handler.Client()));

        Assert.Equal(3, handler.Requests.Count);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task ARequestStillInProgressIsRetriedAfterTheGivenWait(string name)
    {
        var handler = new FakeHandler().Error(
            503, "SERVICE_UNAVAILABLE", ",\"retryAfterSec\":5,\"details\":{\"reason\":\"IN_PROGRESS\"}");

        var error = await FailAsync(name, handler);

        Assert.Equal("IN_PROGRESS", error.Reason);
        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5) }, handler.Delays);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task UnsupportedAndPaymentRequiredAreNotRetried(string name)
    {
        var handler = new FakeHandler().Error(501, "UNSUPPORTED").Error(402, "LIMIT_REACHED");

        Assert.Equal(501, (await FailAsync(name, handler)).Status);
        Assert.Equal(402, (await FailAsync(name, handler)).Status);

        Assert.Equal(2, handler.Requests.Count);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task AWaitOfMoreThanTwoMinutesIsReportedInstead(string name)
    {
        var handler = new FakeHandler().Error(429, "RATE_LIMITED", ",\"retryAfterSec\":121");

        Assert.Equal(121, (await FailAsync(name, handler)).RetryAfterSeconds);

        Assert.Single(handler.Requests);
        Assert.Empty(handler.Delays);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task AWaitOfExactlyTwoMinutesIsHonoured(string name)
    {
        var handler = new FakeHandler()
            .Error(503, "SERVICE_UNAVAILABLE", ",\"retryAfterSec\":120")
            .Error(404, "NOT_FOUND");

        await FailAsync(name, handler);

        Assert.Equal(new[] { TimeSpan.FromSeconds(120) }, handler.Delays);
    }
}
