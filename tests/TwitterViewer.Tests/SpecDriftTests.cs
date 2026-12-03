using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace TwitterViewer.Tests;

/// <summary>Fails when the SDK and openapi.json drift apart.</summary>
public sealed class SpecDriftTests
{
    /// <summary>The device-code login belongs to the CLI, not to SDKs.</summary>
    private const string CliPrefix = "/api/v1/cli/";

    private static readonly string Root = typeof(SpecDriftTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "RepositoryRoot").Value!;

    private static readonly JsonNode Spec = Parse(Path.Combine(Root, "openapi.json"));

    /// <summary>operationId to a call of the SDK method that implements it.</summary>
    private static readonly Dictionary<string, Func<TwitterViewerClient, Task>> Operations = new()
    {
        ["convertByQuery"] = c => c.ConvertByQueryAsync("@NASA"),
        ["convert"] = c => c.ConvertAsync("@NASA"),
        ["listReplies"] = c => c.GetRepliesAsync("https://x.com/NASA/status/1"),
        ["getCredits"] = c => c.GetCreditsAsync(),
        ["swapProfile"] = c => c.SwapProfileAsync("NASA"),
        ["swapPost"] = c => c.SwapPostAsync("NASA", "1"),
    };

    private static JsonNode Parse(string path) => JsonNode.Parse(File.ReadAllText(path))!;

    private static IEnumerable<string> Strings(JsonNode node) =>
        node.AsArray().Select(v => v!.GetValue<string>()).OrderBy(v => v, StringComparer.Ordinal);

    [Fact]
    public void LocalCopyMatchesTheSharedSpec()
    {
        var shared = Path.GetFullPath(Path.Combine(Root, "..", "openapi.json"));
        Assert.SkipUnless(File.Exists(shared), "../openapi.json is not available");

        Assert.True(JsonNode.DeepEquals(Parse(shared), Spec), "Copy ../openapi.json over openapi.json");
    }

    [Fact]
    public async Task EveryOperationHasAMethodThatCallsIt()
    {
        var found = new List<string>();
        foreach (var (path, item) in Spec["paths"]!.AsObject())
        {
            if (path.StartsWith(CliPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var (method, operation) in item!.AsObject())
            {
                var id = operation!["operationId"]!.GetValue<string>();
                found.Add(id);
                Assert.True(Operations.TryGetValue(id, out var call), "No SDK method for operation " + id);
                var handler = new FakeHandler().Reply(200, "application/json", "{}"u8.ToArray());

                await call!(handler.Client());

                Assert.Equal(method.ToUpperInvariant(), handler.Only.Method.Method);
                Assert.Matches("^" + Regex.Replace(path, @"\{[^}]+}", "[^/]+") + "$", handler.Only.Uri.AbsolutePath);
            }
        }

        Assert.Equal(Operations.Keys.OrderBy(k => k), found.OrderBy(k => k));
    }

    [Fact]
    public void ErrorCodesMatch()
    {
        var inSdk = Enum.GetNames<TwitterViewerErrorCode>()
            .Where(n => n != nameof(TwitterViewerErrorCode.Unknown))
            .Select(n => Regex.Replace(n, "(?<=[a-z])(?=[A-Z])", "_").ToUpperInvariant())
            .OrderBy(v => v, StringComparer.Ordinal);

        Assert.Equal(Strings(Spec["components"]!["schemas"]!["ErrorCode"]!["enum"]!), inSdk);
    }

    [Fact]
    public void ModelsHaveEveryDeclaredProperty()
    {
        var schemas = Spec["components"]!["schemas"]!;
        foreach (var model in new[]
        {
            typeof(UserLite), typeof(User), typeof(VideoVariant), typeof(Media), typeof(Article), typeof(Poll), typeof(Card),
            typeof(Tweet), typeof(Billing), typeof(ConvertResult), typeof(RepliesResult), typeof(CreditBalance),
        })
        {
            AssertProperties(schemas[model.Name]!, model);
        }

        AssertProperties(schemas["Poll"]!["properties"]!["options"]!["items"]!, typeof(PollOption));
        AssertProperties(schemas["Tweet"]!["properties"]!["inReplyTo"]!["anyOf"]![0]!, typeof(ReplyTarget));
        AssertProperties(schemas["CreditBalance"]!["properties"]!["plan"]!, typeof(PlanCredits));
        AssertProperties(schemas["CreditBalance"]!["properties"]!["purchased"]!, typeof(PurchasedCredits));
    }

    [Fact]
    public void OptionsCoverEveryConvertParameter()
    {
        var options = new ConvertOptions
        {
            Scope = ConvertScope.Thread,
            Format = ConvertFormat.Json,
            Stats = StatsMode.All,
            Max = 1,
            IncludeReplies = true,
            IncludeReposts = true,
            Paper = PaperSize.A4,
        };
        var names = options.ToParameters().Select(p => p.Key).Append("url").OrderBy(v => v, StringComparer.Ordinal);

        Assert.Equal(PropertyNames(Spec["components"]!["schemas"]!["ConvertRequest"]!), names);
    }

    [Theory]
    [InlineData("scope", typeof(ConvertScope))]
    [InlineData("format", typeof(ConvertFormat))]
    [InlineData("stats", typeof(StatsMode))]
    [InlineData("paper", typeof(PaperSize))]
    public void OptionValuesMatch(string name, Type type)
    {
        var inSdk = Enum.GetNames(type).Select(n => n.ToLowerInvariant()).OrderBy(v => v, StringComparer.Ordinal);

        Assert.Equal(Strings(Spec["components"]!["schemas"]!["ConvertRequest"]!["properties"]![name]!["enum"]!), inSdk);
    }

    private static IEnumerable<string> PropertyNames(JsonNode schema) =>
        schema["properties"]!.AsObject().Select(p => p.Key).OrderBy(v => v, StringComparer.Ordinal);

    private static void AssertProperties(JsonNode schema, Type model)
    {
        var inSdk = model.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(p.Name))
            .OrderBy(v => v, StringComparer.Ordinal);

        Assert.Equal(PropertyNames(schema), inSdk);
    }
}
