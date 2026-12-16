// <copyright file="AgentGroupedProviderUsage.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using AIUsageTracker.Core.Models;

namespace AIUsageTracker.Core.MonitorClient;

public sealed class AgentGroupedProviderUsage
{
    public string ProviderId { get; set; } = string.Empty;

    public string ProviderName { get; set; } = string.Empty;

    public string AccountName { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }

    public ProviderUsageState State { get; set; } = ProviderUsageState.Available;

    /// <summary>
    /// Gets or sets the HTTP status of the newest refresh attempt (or of the newest successful
    /// reading when available). Lets clients distinguish a rate-limited endpoint (429) from a
    /// hard failure without parsing the description text.
    /// </summary>
    public int HttpStatus { get; set; } = 200;

    /// <summary>
    /// Gets or sets a value indicating whether the newest refresh attempt failed but the
    /// values in this group come from the last successful reading. Clients should keep
    /// showing those values with a small stale note instead of replacing them with the
    /// error alone.
    /// </summary>
    public bool IsStale { get; set; }

    public PlanType PlanType { get; set; } = PlanType.Usage;

    public bool IsQuotaBased { get; set; }

    public double RequestsUsed { get; set; }

    public double RequestsAvailable { get; set; }

    public double UsedPercent { get; set; }

    public string Description { get; set; } = string.Empty;

    public DateTime FetchedAt { get; set; } = DateTime.UtcNow;

    public DateTime? NextResetTime { get; set; }

    public IReadOnlyList<AgentGroupedModelUsage> Models { get; set; } = Array.Empty<AgentGroupedModelUsage>();

    public IReadOnlyList<ProviderUsage> ProviderDetails { get; set; } = Array.Empty<ProviderUsage>();
}
