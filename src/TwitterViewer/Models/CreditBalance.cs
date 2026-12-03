using System;

namespace TwitterViewer;

/// <summary>Credit balance by source.</summary>
public sealed class CreditBalance
{
    /// <summary>Credits available.</summary>
    public long Total { get; init; }

    /// <summary>Whether the account has no credit limit.</summary>
    public bool Unlimited { get; init; }

    /// <summary>Subscription credits.</summary>
    public PlanCredits Plan { get; init; } = new();

    /// <summary>Credits that never expire, including the sign-up credits.</summary>
    public PurchasedCredits Purchased { get; init; } = new();
}

/// <summary>Credits of the current subscription period.</summary>
public sealed class PlanCredits
{
    /// <summary>Left.</summary>
    public long Remaining { get; init; }

    /// <summary>Granted.</summary>
    public long Granted { get; init; }

    /// <summary>When they expire.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }
}

/// <summary>Credits that never expire.</summary>
public sealed class PurchasedCredits
{
    /// <summary>Left.</summary>
    public long Remaining { get; init; }
}
