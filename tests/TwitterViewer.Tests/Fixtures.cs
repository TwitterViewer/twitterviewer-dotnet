namespace TwitterViewer.Tests;

internal static class Fixtures
{
    internal const string UserLite = """
        {"id":"11348282","handle":"NASA","name":"NASA","avatarUrl":null,"verified":true,"verifiedType":"government","protected":false}
        """;

    internal const string User = """
        {"id":"11348282","handle":"NASA","name":"NASA","avatarUrl":null,"verified":true,"verifiedType":"government","protected":false,
         "bannerUrl":null,"bio":"Exploring","location":null,"website":null,"followers":3000000000,"following":1,"postsCount":null,
         "likesCount":null,"mediaCount":null,"createdAt":"2007-12-19T20:20:32.000Z","pinnedTweetIds":["1"]}
        """;

    internal static string Tweet(string id, string quoted = "null") => $$$"""
        {"id":"{{{id}}}","url":"https://x.com/NASA/status/{{{id}}}","author":{{{UserLite}}},"text":"Liftoff 🚀","lang":"en",
         "createdAt":"2026-01-02T03:04:05.000Z","replyCount":1,"repostCount":2,"likeCount":3,"quoteCount":null,"bookmarkCount":null,
         "viewCount":5000000000,
         "media":[{"id":"m1","kind":"video","url":"https://pbs.twimg.com/x.jpg","width":1280,"height":720,"altText":null,"durationMs":1500.5,
           "variants":[{"url":"https://video.twimg.com/x.mp4","contentType":"video/mp4","bitrate":832000,"width":null,"height":null}]}],
         "quoted":{{{quoted}}},"repostedBy":null,"inReplyTo":{"tweetId":"9","handle":"esa"},"conversationId":"{{{id}}}","pinned":true,
         "poll":{"options":[{"label":"Yes","votes":10}],"totalVotes":10,"endsAt":null,"ended":true},
         "card":{"url":"https://nasa.gov","title":"NASA","description":null,"domain":"nasa.gov","imageUrl":null},
         "article":{"id":"a1","title":"T","markdown":"# T","coverUrl":null,"url":"https://x.com/i/article/a1"},
         "communityNote":null,"someFutureField":{"a":1}}
        """;

    internal static string ConvertResult(string author) => $$$"""
        {"kind":"thread","title":"Liftoff","sourceUrl":"https://x.com/NASA/status/1","author":{{{author}}},"markdown":"# Liftoff",
         "text":"Liftoff","posts":[{{{Tweet("1", Tweet("2"))}}}],"replies":[],"postsReturned":2,"wordCount":2,
         "credits":{"charged":2,"remaining":48},"newTopLevelField":true}
        """;

    internal static readonly string Replies = $$$"""
        {"sourceUrl":"https://x.com/NASA/status/1","replies":[{{{Tweet("3")}}}],"postsReturned":1,"credits":{"charged":1,"remaining":46}}
        """;

    internal const string Credits = """
        {"total":3050,"unlimited":false,"plan":{"remaining":3000,"granted":3000,"expiresAt":"2027-01-01T00:00:00.000Z"},"purchased":{"remaining":50}}
        """;
}
