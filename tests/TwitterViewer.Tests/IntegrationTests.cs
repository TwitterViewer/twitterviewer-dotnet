using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace TwitterViewer.Tests;

/// <summary>
/// Runs against a real server and spends a few credits. Skipped unless TWITTERVIEWER_BASE_URL and
/// TWITTERVIEWER_API_KEY are both set. The link can be changed with TWITTERVIEWER_TEST_POST_URL.
/// </summary>
public sealed class IntegrationTests
{
    private static readonly string PostUrl =
        Environment.GetEnvironmentVariable("TWITTERVIEWER_TEST_POST_URL") ?? "https://x.com/jack/status/20";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static TwitterViewerClient Client()
    {
        Assert.SkipWhen(
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TWITTERVIEWER_BASE_URL"))
            || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TWITTERVIEWER_API_KEY")),
            "Set TWITTERVIEWER_BASE_URL and TWITTERVIEWER_API_KEY to run integration tests");
        return new TwitterViewerClient();
    }

    [Fact]
    public async Task Credits() => Assert.True((await Client().GetCreditsAsync(Token)).Total >= 0);

    [Fact]
    public async Task ConvertBothWaysAndAsDocument()
    {
        var client = Client();
        var options = new ConvertOptions { Scope = ConvertScope.Post };

        var posted = await client.ConvertAsync(PostUrl, options, Token);
        var queried = await client.ConvertByQueryAsync(PostUrl, options, Token);
        var document = await client.ConvertDocumentAsync(PostUrl, options, Token);

        Assert.NotEmpty(posted.Posts);
        Assert.Equal(posted.SourceUrl, queried.SourceUrl);
        Assert.StartsWith("text/markdown", document.ContentType);
        Assert.NotEmpty(document.AsString());
    }

    [Fact]
    public async Task PdfIsRenderedOrRefusedClearly()
    {
        var client = Client();
        try
        {
            var document = await client.ConvertPdfAsync(PostUrl, cancellationToken: Token);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(document.Content, 0, 4));
        }
        catch (TwitterViewerApiException e)
        {
            Assert.Contains(e.Code, new[] { TwitterViewerErrorCode.LimitReached, TwitterViewerErrorCode.ServiceUnavailable });
        }
    }

    [Fact]
    public async Task Replies() =>
        Assert.True((await Client().GetRepliesAsync(PostUrl, 2, Token)).Replies.Count <= 2);

    [Fact]
    public async Task Swap()
    {
        var client = Client();

        Assert.NotEmpty((await client.SwapPostAsync("jack", "20", cancellationToken: Token)).AsString());
        Assert.NotEmpty((await client.SwapProfileAsync("NASA", new ConvertOptions { Max = 1 }, Token)).AsString());
    }

    [Fact]
    public async Task AnUnknownKeyIsUnauthorized()
    {
        _ = Client();
        var wrong = new TwitterViewerClient("tv_live_" + new string('0', 32));

        var error = await Assert.ThrowsAsync<TwitterViewerApiException>(() => wrong.GetCreditsAsync(Token));

        Assert.Equal(TwitterViewerErrorCode.Unauthorized, error.Code);
    }
}
