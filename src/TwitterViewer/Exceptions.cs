using System;
using System.Collections.Generic;
using System.Text.Json;

namespace TwitterViewer;

/// <summary>Error codes defined by the service (<c>error.code</c>).</summary>
public enum TwitterViewerErrorCode
{
    /// <summary>
    /// A code this SDK version does not know, or a response without an error body (for example from a gateway).
    /// <see cref="TwitterViewerApiException.RawCode"/> has the original value.
    /// </summary>
    Unknown = 0,

    /// <summary><c>INVALID_INPUT</c></summary>
    InvalidInput,

    /// <summary><c>UNAUTHORIZED</c></summary>
    Unauthorized,

    /// <summary><c>FORBIDDEN</c></summary>
    Forbidden,

    /// <summary><c>NOT_FOUND</c></summary>
    NotFound,

    /// <summary><c>PROTECTED</c></summary>
    Protected,

    /// <summary><c>SUSPENDED</c></summary>
    Suspended,

    /// <summary><c>CONFLICT</c></summary>
    Conflict,

    /// <summary>
    /// <c>LIMIT_REACHED</c>: the account has no Plus plan, or not enough credits. See
    /// <see cref="TwitterViewerApiException.Reason"/>.
    /// </summary>
    LimitReached,

    /// <summary><c>RATE_LIMITED</c></summary>
    RateLimited,

    /// <summary><c>UPSTREAM</c></summary>
    Upstream,

    /// <summary><c>UNSUPPORTED</c></summary>
    Unsupported,

    /// <summary><c>INTERNAL</c></summary>
    Internal,

    /// <summary><c>TURNSTILE_FAILED</c></summary>
    TurnstileFailed,

    /// <summary><c>HUMAN_CHECK_REQUIRED</c></summary>
    HumanCheckRequired,

    /// <summary><c>INVALID_OR_EXPIRED_TOKEN</c></summary>
    InvalidOrExpiredToken,

    /// <summary><c>EMAIL_SEND_FAILED</c></summary>
    EmailSendFailed,

    /// <summary><c>EMAIL_NOT_CONFIGURED</c></summary>
    EmailNotConfigured,

    /// <summary><c>EMAIL_BLOCKED</c></summary>
    EmailBlocked,

    /// <summary><c>SERVICE_UNAVAILABLE</c></summary>
    ServiceUnavailable,
}

/// <summary>Base class of every failure reported by the SDK.</summary>
public class TwitterViewerException : Exception
{
    internal TwitterViewerException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>The server answered with an error status. Failed requests are not charged.</summary>
public sealed class TwitterViewerApiException : TwitterViewerException
{
    internal TwitterViewerApiException(
        int status, string? rawCode, string message, int? retryAfterSeconds, IReadOnlyDictionary<string, JsonElement>? details)
        : base(message)
    {
        Status = status;
        RawCode = rawCode;
        Code = ParseCode(rawCode);
        RetryAfterSeconds = retryAfterSeconds;
        Details = details ?? new Dictionary<string, JsonElement>();
    }

    /// <summary>HTTP status.</summary>
    public int Status { get; }

    /// <summary>Branch on this, not on the message.</summary>
    public TwitterViewerErrorCode Code { get; }

    /// <summary><c>error.code</c> exactly as sent, or <see langword="null"/> when the response had no error body.</summary>
    public string? RawCode { get; }

    /// <summary>Seconds the server asks you to wait (<c>error.retryAfterSec</c> or the <c>Retry-After</c> header).</summary>
    public int? RetryAfterSeconds { get; }

    /// <summary><c>error.details</c>; empty when absent.</summary>
    public IReadOnlyDictionary<string, JsonElement> Details { get; }

    /// <summary>
    /// <c>error.details.reason</c>, such as <c>PLUS_REQUIRED</c> or <c>INSUFFICIENT_CREDITS</c>;
    /// <see langword="null"/> when absent.
    /// </summary>
    public string? Reason =>
        Details.TryGetValue("reason", out var reason) && reason.ValueKind == JsonValueKind.String ? reason.GetString() : null;

    private static TwitterViewerErrorCode ParseCode(string? rawCode)
    {
        if (rawCode is null)
        {
            return TwitterViewerErrorCode.Unknown;
        }

        // NOT_FOUND on the wire is NotFound here.
        foreach (TwitterViewerErrorCode code in Enum.GetValues(typeof(TwitterViewerErrorCode)))
        {
            if (string.Equals(code.ToString(), rawCode.Replace("_", string.Empty), StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }

        return TwitterViewerErrorCode.Unknown;
    }
}

/// <summary>No usable response arrived: connection failure, dropped connection or timeout.</summary>
public sealed class TwitterViewerConnectionException : TwitterViewerException
{
    internal TwitterViewerConnectionException(string message, bool isTimeout, Exception innerException)
        : base(message, innerException) => IsTimeout = isTimeout;

    /// <summary>Whether the request ran longer than the configured timeout.</summary>
    public bool IsTimeout { get; }
}
