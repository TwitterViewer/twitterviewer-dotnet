using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace TwitterViewer.Tests;

public sealed class ClientTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static void AssertJson(string expected, string? actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual!)), actual);

    [Fact]
    public async Task ConvertPostsJsonAndReadsTheResult()
    {
        var handler = new FakeHandler().Json(Fixtures.ConvertResult(Fixtures.User));
        var options = new ConvertOptions
        {
            Scope = ConvertScope.Conversation,
            Format = ConvertFormat.Obsidian,
            Stats = StatsMode.Root,
            Max = 50,
            IncludeReplies = true,
            IncludeReposts = false,
            Paper = PaperSize.Letter,
        };

        var result = await handler.Client().ConvertAsync("https://x.com/NASA/status/1", options, Token);

        var request = handler.Only;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://twitterviewer.ai/api/v1/convert", request.Uri.AbsoluteUri);
        Assert.Equal("Bearer tv_live_test", request.Headers["Authorization"]);
        Assert.Equal("application/json", request.Headers["Accept"]);
        Assert.Equal("application/json", request.Headers["Content-Type"]);
        Assert.Equal("twitterviewer-dotnet/0.1.2", request.Headers["User-Agent"]);
        AssertJson(
            """
            {"url":"https://x.com/NASA/status/1","scope":"conversation","format":"obsidian","stats":"root","max":50,
             "replies":true,"reposts":false,"paper":"letter"}
            """,
            request.Body);

        Assert.Equal("thread", result.Kind);
        Assert.Equal(2, result.PostsReturned);
        Assert.Equal(48, result.Credits.Remaining);
        var author = Assert.IsType<User>(result.Author);
        Assert.Equal(3_000_000_000, author.Followers);
        Assert.Equal(new DateTimeOffset(2007, 12, 19, 20, 20, 32, TimeSpan.Zero), author.CreatedAt);
        Assert.Null(author.PostsCount);
        var post = result.Posts[0];
        Assert.Equal("Liftoff \U0001F680", post.Text);
        Assert.Equal(5_000_000_000, post.ViewCount);
        Assert.Equal("2", post.Quoted!.Id);
        Assert.Equal("esa", post.InReplyTo!.Handle);
        Assert.Equal(1500.5, post.Media[0].DurationMs);
        Assert.Equal("video/mp4", post.Media[0].Variants[0].ContentType);
        Assert.Equal(10, post.Poll!.Options[0].Votes);
        Assert.Equal("nasa.gov", post.Card!.Domain);
        Assert.Equal("# T", post.Article!.Markdown);
        Assert.True(post.Pinned);
        Assert.Null(post.Sensitive);
        Assert.False(post.Author.IsProtected);
    }

    [Fact]
    public async Task ConvertSendsOnlyTheUrlByDefaultAndReadsAShortAuthor()
    {
        var handler = new FakeHandler().Json(Fixtures.ConvertResult(Fixtures.UserLite));

        var result = await handler.Client().ConvertAsync("@NASA", cancellationToken: Token);

        AssertJson("""{"url":"@NASA"}""", handler.Only.Body);
        Assert.IsType<UserLite>(result.Author);
    }

    [Fact]
    public async Task AResultSurvivesSerializationWithTheFullAuthor()
    {
        var handler = new FakeHandler().Json(Fixtures.ConvertResult(Fixtures.User));
        var result = await handler.Client().ConvertAsync("@NASA", cancellationToken: Token);
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var copy = JsonSerializer.Deserialize<ConvertResult>(JsonSerializer.Serialize(result, web), web)!;

        Assert.Equal("Exploring", Assert.IsType<User>(copy.Author).Bio);
    }

    [Fact]
    public async Task ConvertByQueryEncodesParameters()
    {
        var handler = new FakeHandler().Json(Fixtures.ConvertResult(Fixtures.User));

        await handler.Client().ConvertByQueryAsync(
            "https://x.com/NASA?s=20&t=a b", new ConvertOptions { Max = 5, IncludeReplies = false }, Token);

        Assert.Equal(HttpMethod.Get, handler.Only.Method);
        Assert.Equal("/api/v1/convert", handler.Only.Uri.AbsolutePath);
        Assert.Equal("?url=https%3A%2F%2Fx.com%2FNASA%3Fs%3D20%26t%3Da%20b&max=5&replies=false", handler.Only.Uri.Query);
        Assert.Null(handler.Only.Body);
    }

    [Theory]
    [InlineData(ConvertFormat.Markdown, "markdown", "text/markdown")]
    [InlineData(ConvertFormat.Obsidian, "obsidian", "text/markdown")]
    [InlineData(ConvertFormat.Text, "text", "text/plain")]
    public async Task ConvertDocumentAsksForThePlainBody(ConvertFormat format, string wire, string accept)
    {
        var handler = new FakeHandler().Reply(
            200, accept + "; charset=utf-8", Encoding.UTF8.GetBytes("# Hi 你好"),
            ("x-credits-charged", "3"), ("x-credits-remaining", "47"), ("x-ratelimit-remaining", "9"), ("x-posts-returned", "3"));

        var document = await handler.Client().ConvertDocumentAsync("@NASA", new ConvertOptions { Format = format }, Token);

        Assert.Equal(accept, handler.Only.Headers["Accept"]);
        AssertJson($$"""{"url":"@NASA","format":"{{wire}}"}""", handler.Only.Body);
        Assert.Equal("# Hi 你好", document.AsString());
        Assert.Equal(3, document.CreditsCharged);
        Assert.Equal(47, document.CreditsRemaining);
        Assert.Equal(9, document.RateLimitRemaining);
        Assert.Equal(3, document.PostsReturned);
        Assert.Null(document.FileName);
        Assert.Throws<InvalidOperationException>(() => document.ToConvertResult());
    }

    [Fact]
    public async Task ConvertDocumentDefaultsToMarkdownAndKeepsTheCallersOptions()
    {
        var handler = new FakeHandler().Reply(200, "text/markdown", "x"u8.ToArray());
        var options = new ConvertOptions { Scope = ConvertScope.Post };

        await handler.Client().ConvertDocumentAsync("@NASA", options, Token);

        AssertJson("""{"url":"@NASA","scope":"post","format":"markdown"}""", handler.Only.Body);
        Assert.Null(options.Format);
    }

    [Fact]
    public async Task ConvertPdfReturnsTheBytes()
    {
        byte[] pdf = { (byte)'%', (byte)'P', (byte)'D', (byte)'F', 0, 0xff, 0x80, 10 };
        var handler = new FakeHandler().Reply(
            200, "application/pdf", pdf,
            ("content-disposition", "inline; filename=\"Liftoff.pdf\""), ("x-credits-charged", "2"));
        var options = new ConvertOptions { Paper = PaperSize.Letter, Format = ConvertFormat.Text };

        var document = await handler.Client().ConvertPdfAsync("@NASA", options, Token);

        AssertJson("""{"url":"@NASA","format":"pdf","paper":"letter"}""", handler.Only.Body);
        Assert.Equal("application/pdf", handler.Only.Headers["Accept"]);
        Assert.Equal(pdf, document.Content);
        Assert.Equal("application/pdf", document.ContentType);
        Assert.Equal("Liftoff.pdf", document.FileName);
        Assert.Equal(2, document.CreditsCharged);
        Assert.Equal(ConvertFormat.Text, options.Format);
    }

    [Theory]
    [InlineData("inline; filename=\"thread.pdf\"; filename*=UTF-8''%E7%81%AB%E6%98%9F.pdf", "火星.pdf")]
    [InlineData("inline; filename=\"a.pdf\"; filename*=UTF-8''C%2B%2B+x.pdf", "C+++x.pdf")]
    [InlineData("inline; filename=\"fallback.pdf\"", "fallback.pdf")]
    public async Task FileNamePrefersTheUtf8Form(string disposition, string expected)
    {
        var handler = new FakeHandler().Reply(200, "application/pdf", new byte[] { 1 }, ("content-disposition", disposition));

        var document = await handler.Client().ConvertPdfAsync("@NASA", cancellationToken: Token);

        Assert.Equal(expected, document.FileName);
    }

    [Fact]
    public async Task CallWithoutPlusFailsWithoutRetry()
    {
        var handler = new FakeHandler().Error(402, "LIMIT_REACHED", ",\"details\":{\"reason\":\"PLUS_REQUIRED\"}");

        var error = await Assert.ThrowsAsync<TwitterViewerApiException>(
            () => handler.Client().ConvertPdfAsync("@NASA", cancellationToken: Token));

        Assert.Equal(TwitterViewerErrorCode.LimitReached, error.Code);
        Assert.Equal("PLUS_REQUIRED", error.Reason);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task FormatsThatDoNotFitTheReturnTypeAreRejectedBeforeSending()
    {
        var handler = new FakeHandler();
        var client = handler.Client();
        var pdf = new ConvertOptions { Format = ConvertFormat.Pdf };

        await Assert.ThrowsAsync<ArgumentException>(() => client.ConvertAsync("@NASA", pdf, Token));
        await Assert.ThrowsAsync<ArgumentException>(() => client.ConvertByQueryAsync("@NASA", pdf, Token));
        await Assert.ThrowsAsync<ArgumentException>(
            () => client.ConvertDocumentAsync("@NASA", new ConvertOptions { Format = ConvertFormat.Json }, Token));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Replies()
    {
        var handler = new FakeHandler().Json(Fixtures.Replies);
        var client = handler.Client();

        var result = await client.GetRepliesAsync("https://x.com/NASA/status/1", 100, Token);
        await client.GetRepliesAsync("https://x.com/NASA/status/1", cancellationToken: Token);

        Assert.Equal("/api/v1/replies", handler.Requests[0].Uri.AbsolutePath);
        Assert.Equal("?url=https%3A%2F%2Fx.com%2FNASA%2Fstatus%2F1&max=100", handler.Requests[0].Uri.Query);
        Assert.Equal("?url=https%3A%2F%2Fx.com%2FNASA%2Fstatus%2F1", handler.Requests[1].Uri.Query);
        Assert.Equal("3", result.Replies[0].Id);
        Assert.Equal(1, result.PostsReturned);
    }

    [Fact]
    public async Task Credits()
    {
        var handler = new FakeHandler().Json(Fixtures.Credits);

        var balance = await handler.Client().GetCreditsAsync(Token);

        Assert.Equal("https://twitterviewer.ai/api/v1/credits", handler.Only.Uri.AbsoluteUri);
        Assert.Equal(3050, balance.Total);
        Assert.False(balance.Unlimited);
        Assert.Equal(3000, balance.Plan.Granted);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), balance.Plan.ExpiresAt);
        Assert.Equal(50, balance.Purchased.Remaining);
    }

    [Fact]
    public async Task SwapProfileStripsTheAtSign()
    {
        var handler = new FakeHandler().Reply(200, "text/markdown", "# Posts"u8.ToArray());
        var client = handler.Client();

        Assert.Equal("# Posts", (await client.SwapProfileAsync("@NASA", cancellationToken: Token)).AsString());
        await client.SwapProfileAsync(
            "NASA", new ConvertOptions { Max = 3, IncludeReposts = true, Format = ConvertFormat.Text }, Token);

        Assert.Equal(HttpMethod.Get, handler.Requests[0].Method);
        Assert.Equal("https://twitterviewer.ai/api/v1/swap/NASA", handler.Requests[0].Uri.AbsoluteUri);
        Assert.DoesNotContain("text/html", handler.Requests[0].Headers["Accept"]);
        Assert.Equal("?format=text&max=3&reposts=true", handler.Requests[1].Uri.Query);
    }

    [Fact]
    public async Task SwapPostCanReturnJson()
    {
        var handler = new FakeHandler().Json(Fixtures.ConvertResult(Fixtures.User));
        var client = handler.Client();

        var document = await client.SwapPostAsync(
            "NASA", "1", new ConvertOptions { Format = ConvertFormat.Json, Scope = ConvertScope.Post }, Token);
        await client.SwapPostAsync("NASA", "1", cancellationToken: Token);

        Assert.Equal("/api/v1/swap/NASA/status/1", handler.Requests[0].Uri.AbsolutePath);
        Assert.Equal("?scope=post&format=json", handler.Requests[0].Uri.Query);
        Assert.Equal("Liftoff", document.ToConvertResult().Title);
    }

    [Theory]
    [InlineData("../credits", "1")]
    [InlineData("a/b", "1")]
    [InlineData("NASA\n", "1")]
    [InlineData("NASA", "1?x=1")]
    public async Task SwapRejectsValuesThatWouldChangeThePath(string handle, string id)
    {
        var handler = new FakeHandler();

        await Assert.ThrowsAsync<ArgumentException>(() => handler.Client().SwapPostAsync(handle, id, cancellationToken: Token));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ErrorBodyIsParsed()
    {
        var handler = new FakeHandler().Error(
            402, "LIMIT_REACHED", ",\"details\":{\"reason\":\"INSUFFICIENT_CREDITS\",\"required\":5,\"balance\":1}");

        var error = await Assert.ThrowsAsync<TwitterViewerApiException>(
            () => handler.Client().GetRepliesAsync("https://x.com/a/status/1", cancellationToken: Token));

        Assert.Equal(402, error.Status);
        Assert.Equal(TwitterViewerErrorCode.LimitReached, error.Code);
        Assert.Equal("LIMIT_REACHED", error.RawCode);
        Assert.Equal("nope", error.Message);
        Assert.Equal("INSUFFICIENT_CREDITS", error.Reason);
        Assert.Equal(5, error.Details["required"].GetInt32());
        Assert.Null(error.RetryAfterSeconds);
    }

    [Theory]
    [InlineData(400, "INVALID_INPUT", TwitterViewerErrorCode.InvalidInput)]
    [InlineData(401, "UNAUTHORIZED", TwitterViewerErrorCode.Unauthorized)]
    [InlineData(402, "LIMIT_REACHED", TwitterViewerErrorCode.LimitReached)]
    [InlineData(403, "PROTECTED", TwitterViewerErrorCode.Protected)]
    [InlineData(404, "NOT_FOUND", TwitterViewerErrorCode.NotFound)]
    [InlineData(410, "SUSPENDED", TwitterViewerErrorCode.Suspended)]
    public async Task ClientErrorsAreNotRetried(int status, string wire, TwitterViewerErrorCode code)
    {
        var handler = new FakeHandler().Error(status, wire);

        var error = await Assert.ThrowsAsync<TwitterViewerApiException>(() => handler.Client().GetCreditsAsync(Token));

        Assert.Equal(status, error.Status);
        Assert.Equal(code, error.Code);
        Assert.Single(handler.Requests);
        Assert.Empty(handler.Delays);
    }

    [Fact]
    public async Task UnknownCodesAndNonJsonBodiesStillProduceAnApiException()
    {
        var handler = new FakeHandler()
            .Error(418, "SOMETHING_NEW")
            .Reply(403, "text/html", "<html>blocked</html>"u8.ToArray());
        var client = handler.Client();

        var unknown = await Assert.ThrowsAsync<TwitterViewerApiException>(() => client.GetCreditsAsync(Token));
        var html = await Assert.ThrowsAsync<TwitterViewerApiException>(() => client.GetCreditsAsync(Token));

        Assert.Equal(TwitterViewerErrorCode.Unknown, unknown.Code);
        Assert.Equal("SOMETHING_NEW", unknown.RawCode);
        Assert.Equal(403, html.Status);
        Assert.Null(html.RawCode);
        Assert.Equal("HTTP 403", html.Message);
    }

    [Fact]
    public async Task ASuccessfulResponseThatIsNotJsonIsReported()
    {
        var handler = new FakeHandler().Reply(200, "text/html", "<html>"u8.ToArray());

        var error = await Assert.ThrowsAsync<TwitterViewerException>(() => handler.Client().GetCreditsAsync(Token));

        Assert.Contains("CreditBalance", error.Message);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task RateLimitWaitsForRetryAfterSec()
    {
        var handler = new FakeHandler().Error(429, "RATE_LIMITED", ",\"retryAfterSec\":17").Json(Fixtures.Credits);

        Assert.Equal(3050, (await handler.Client().GetCreditsAsync(Token)).Total);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(17) }, handler.Delays);
    }

    [Fact]
    public async Task RetryAfterHeaderIsUsedWhenTheBodyHasNone()
    {
        var handler = new FakeHandler().Reply(429, "text/plain", Array.Empty<byte>(), ("retry-after", "4"));

        var error = await Assert.ThrowsAsync<TwitterViewerApiException>(() => handler.Client(1).GetCreditsAsync(Token));

        Assert.Equal(4, error.RetryAfterSeconds);
        Assert.Equal(new[] { TimeSpan.FromSeconds(4) }, handler.Delays);
    }

    [Fact]
    public async Task ServerErrorsBackOffExponentiallyThenGiveUp()
    {
        var handler = new FakeHandler().Error(500, "INTERNAL");

        var error = await Assert.ThrowsAsync<TwitterViewerApiException>(
            () => handler.Client(3).ConvertAsync("@NASA", cancellationToken: Token));

        Assert.Equal(TwitterViewerErrorCode.Internal, error.Code);
        Assert.Equal(4, handler.Requests.Count);
        Assert.Equal(3, handler.Delays.Count);
        var ceiling = 500d;
        foreach (var delay in handler.Delays)
        {
            Assert.InRange(delay.TotalMilliseconds, ceiling / 2, ceiling);
            ceiling *= 2;
        }

        Assert.Equal(handler.Requests[0].Body, handler.Requests[3].Body);
    }

    [Theory]
    [InlineData(500, "INTERNAL")]
    [InlineData(502, "UPSTREAM")]
    [InlineData(503, "SERVICE_UNAVAILABLE")]
    public async Task RetriesEveryServerStatus(int status, string code)
    {
        var handler = new FakeHandler().Error(status, code).Json(Fixtures.Replies);

        var result = await handler.Client().GetRepliesAsync("https://x.com/a/status/1", cancellationToken: Token);

        Assert.Equal(1, result.PostsReturned);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task MaxRetriesZeroSendsOnce()
    {
        var handler = new FakeHandler().Error(502, "UPSTREAM");

        await Assert.ThrowsAsync<TwitterViewerApiException>(() => handler.Client(0).GetCreditsAsync(Token));

        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(typeof(HttpRequestException))]
    [InlineData(typeof(IOException))]
    public async Task NetworkErrorsAreRetried(Type failure)
    {
        var handler = new FakeHandler()
            .Reply(_ => throw (Exception)Activator.CreateInstance(failure, "connection reset")!)
            .Json(Fixtures.Credits);

        Assert.Equal(3050, (await handler.Client().GetCreditsAsync(Token)).Total);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task NetworkErrorsAreReportedAfterTheLastRetry()
    {
        var handler = new FakeHandler().Reply(_ => throw new HttpRequestException("connection refused"));

        var error = await Assert.ThrowsAsync<TwitterViewerConnectionException>(
            () => handler.Client().GetCreditsAsync(Token));

        Assert.False(error.IsTimeout);
        Assert.Contains("connection refused", error.Message);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task TimeoutsAreRetriedAndReported()
    {
        var handler = new FakeHandler().Reply(async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        });
        var options = handler.Options(1);
        options.Timeout = TimeSpan.FromMilliseconds(50);

        var error = await Assert.ThrowsAsync<TwitterViewerConnectionException>(
            () => new TwitterViewerClient(new HttpClient(handler), options).GetCreditsAsync(Token));

        Assert.True(error.IsTimeout);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task CancellationStopsTheRequestWithoutRetry()
    {
        using var cancel = new CancellationTokenSource();
        var handler = new FakeHandler().Reply(async token =>
        {
            cancel.Cancel();
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("unreachable");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handler.Client().GetCreditsAsync(cancel.Token));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task CancellationDuringTheRetryWaitStops()
    {
        using var cancel = new CancellationTokenSource();
        var handler = new FakeHandler().Error(429, "RATE_LIMITED", ",\"retryAfterSec\":60");
        var options = handler.Options();
        options.Delay = (delay, token) =>
        {
            cancel.Cancel();
            return Task.Delay(delay, token);
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new TwitterViewerClient(new HttpClient(handler), options).GetCreditsAsync(cancel.Token));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task EnvironmentProvidesDefaults()
    {
        var handler = new FakeHandler().Json(Fixtures.Credits);
        var variables = new Dictionary<string, string>
        {
            ["TWITTERVIEWER_API_KEY"] = "tv_live_env",
            ["TWITTERVIEWER_BASE_URL"] = "http://localhost:3400/",
        };
        var options = new TwitterViewerClientOptions { Environment = name => variables.GetValueOrDefault(name) };

        var client = new TwitterViewerClient(new HttpClient(handler), options);
        await client.GetCreditsAsync(Token);

        Assert.Equal("http://localhost:3400", client.BaseUrl);
        Assert.Equal("http://localhost:3400/api/v1/credits", handler.Only.Uri.AbsoluteUri);
        Assert.Equal("Bearer tv_live_env", handler.Only.Headers["Authorization"]);
    }

    [Fact]
    public async Task BaseUrlPrecedenceAndAnUntouchedHttpClient()
    {
        var handler = new FakeHandler().Json(Fixtures.Credits);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://proxy.example/tv/") };

        await new TwitterViewerClient(http, handler.Options()).GetCreditsAsync(Token);
        var options = handler.Options();
        options.BaseUrl = new Uri("https://explicit.example");
        await new TwitterViewerClient(http, options).GetCreditsAsync(Token);

        Assert.Equal(
            new[] { "https://proxy.example/tv/api/v1/credits", "https://explicit.example/api/v1/credits" },
            handler.Requests.Select(r => r.Uri.AbsoluteUri));
        Assert.Empty(http.DefaultRequestHeaders);
    }

    [Fact]
    public void TheDefaultTimeoutIs90Seconds() =>
        Assert.Equal(TimeSpan.FromSeconds(90), new TwitterViewerClientOptions().Timeout);

    [Fact]
    public void InvalidConfigurationFailsEarly()
    {
        TwitterViewerClientOptions Options() => new() { ApiKey = "k", Environment = _ => null };

        var noKey = Assert.Throws<ArgumentException>(
            () => new TwitterViewerClient(new TwitterViewerClientOptions { Environment = _ => " " }));
        Assert.Contains("TWITTERVIEWER_API_KEY", noKey.Message);
        Assert.Equal("https://twitterviewer.ai", new TwitterViewerClient(Options()).BaseUrl);

        var relative = Options();
        relative.BaseUrl = new Uri("twitterviewer.ai", UriKind.Relative);
        Assert.Throws<ArgumentException>(() => new TwitterViewerClient(relative));
        var negative = Options();
        negative.MaxRetries = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TwitterViewerClient(negative));
        var zero = Options();
        zero.Timeout = TimeSpan.Zero;
        Assert.Throws<ArgumentOutOfRangeException>(() => new TwitterViewerClient(zero));
    }
}
