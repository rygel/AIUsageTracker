// <copyright file="GroupedUsageProjectionServiceTests.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using AIUsageTracker.Core.Models;
using AIUsageTracker.Monitor.Services;

namespace AIUsageTracker.Tests.Services;

public sealed class GroupedUsageProjectionServiceTests
{
    [Fact]
    public void Build_AntigravityWithFlatCardUsage_ProjectsCardIdAsModel()
    {
        // Antigravity emits flat cards with CardId set; BuildModelsFromFlatCards picks them up.
        var usages = new[]
        {
            new WindowedProviderUsage
            {
                ProviderId = "antigravity",
                CardId = "gemini-3-flash",
                Name = "Gemini 3 Flash",
                ProviderName = "Gemini 3 Flash",
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 0,
                RequestsUsed = 0,
                RequestsAvailable = 135,
                DisplayAsFraction = true,
                Description = "100% Remaining",
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);
        Assert.Equal("Google Antigravity", provider.ProviderName);
        var model = Assert.Single(provider.Models);
        Assert.Equal("gemini-3-flash", model.ModelId);
        Assert.Equal("Gemini 3 Flash", model.ModelName);
        Assert.Equal(100, model.RemainingPercentage);
        Assert.Equal(0, model.UsedPercentage);
        Assert.Equal("100% Remaining", model.Description);
    }

    [Fact]
    public void Build_WhenMostRecentEntryIsError_KeepsHealthyDataButReportsUnavailable()
    {
        // Older successful entry + newer error entry — the last known numbers stay visible,
        // but the provider must not be reported as available while its newest refresh failed,
        // otherwise the UI presents stale percentages as current usage.
        var old = DateTime.UtcNow.AddHours(-19);
        var now = DateTime.UtcNow;

        var usages = new[]
        {
            new QuotaProviderUsage
            {
                ProviderId = "codex",
                IsAvailable = true,
                UsedPercent = 42,
                Description = "58% remaining",
                FetchedAt = old,
            },
            new QuotaProviderUsage
            {
                ProviderId = "codex",
                IsAvailable = false,
                UsedPercent = 0,
                Description = "HTTP 401: Unauthorized",
                FetchedAt = now,
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);

        Assert.False(provider.IsAvailable);
        Assert.Equal(ProviderUsageState.Unavailable, provider.State);
        Assert.Equal(42, provider.UsedPercent);
        Assert.Equal(old, provider.FetchedAt);
        Assert.Contains("HTTP 401: Unauthorized", provider.Description, StringComparison.Ordinal);
        Assert.Contains("58% remaining", provider.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_KimiWithWindowKindCards_ProjectsNoModels()
    {
        // Kimi emits WindowKind cards only. In the strict models-only grouped contract,
        // WindowKind != None rows are not projected as grouped models.
        var usages = new[]
        {
            new WindowedProviderUsage
            {
                ProviderId = "kimi-for-coding",
                CardId = "weekly",
                Name = "Weekly Limit",
                WindowKind = WindowKind.Rolling,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 25,
                RequestsUsed = 25,
                RequestsAvailable = 100,
                NextResetTime = DateTime.UtcNow.AddDays(5),
                PeriodDuration = TimeSpan.FromDays(7),
            },
            new WindowedProviderUsage
            {
                ProviderId = "kimi-for-coding",
                CardId = "5-hour-limit",
                Name = "5 Hour Limit",
                WindowKind = WindowKind.Burst,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 0,
                RequestsUsed = 0,
                RequestsAvailable = 50,
                NextResetTime = DateTime.UtcNow.AddHours(3),
                PeriodDuration = TimeSpan.FromHours(5),
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);
        Assert.Empty(provider.Models);
    }

    [Fact]
    public void Build_ClaudeCodeCards_ProjectsAllAsModels_WhenAllWindowKindNone()
    {
        // Claude Code cards all have WindowKind.None — each gets its own flat card in the UI.
        var usages = new[]
        {
            new WindowedProviderUsage
            {
                ProviderId = "claude-code",
                CardId = "current-session",
                Name = "Current Session",
                WindowKind = WindowKind.None,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Usage,
                UsedPercent = 14,
            },
            new WindowedProviderUsage
            {
                ProviderId = "claude-code",
                CardId = "sonnet",
                Name = "Sonnet",
                WindowKind = WindowKind.None,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Usage,
                UsedPercent = 73,
            },
            new WindowedProviderUsage
            {
                ProviderId = "claude-code",
                CardId = "all-models",
                Name = "All Models",
                WindowKind = WindowKind.None,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Usage,
                UsedPercent = 73,
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);
        Assert.Equal(3, provider.Models.Count); // all three become flat model cards
        Assert.Contains(provider.Models, m => string.Equals(m.ModelId, "current-session", StringComparison.Ordinal));
        Assert.Contains(provider.Models, m => string.Equals(m.ModelId, "sonnet", StringComparison.Ordinal));
        Assert.Contains(provider.Models, m => string.Equals(m.ModelId, "all-models", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_CodexAndSpark_WindowKindRows_ProjectAsTwoSeparateGroupsWithoutModels()
    {
        // codex and codex.spark are standalone owner providers (FamilyMode = Standalone).
        // Each emits a Burst + Rolling pair, resulting in two separate groups with no grouped models.
        var usages = new[]
        {
            new WindowedProviderUsage
            {
                ProviderId = "codex",
                CardId = "burst",
                GroupId = "codex",
                Name = "5h",
                WindowKind = WindowKind.Burst,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 40,
                PeriodDuration = TimeSpan.FromHours(5),
            },
            new WindowedProviderUsage
            {
                ProviderId = "codex",
                CardId = "weekly",
                GroupId = "codex",
                Name = "Weekly",
                WindowKind = WindowKind.Rolling,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 72,
                PeriodDuration = TimeSpan.FromDays(7),
            },
            new WindowedProviderUsage
            {
                ProviderId = "codex.spark",
                CardId = "spark.burst",
                GroupId = "codex.spark",
                Name = "5h",
                WindowKind = WindowKind.Burst,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 12,
                PeriodDuration = TimeSpan.FromHours(5),
            },
            new WindowedProviderUsage
            {
                ProviderId = "codex.spark",
                CardId = "spark.weekly",
                GroupId = "codex.spark",
                Name = "Weekly",
                WindowKind = WindowKind.Rolling,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 8,
                PeriodDuration = TimeSpan.FromDays(7),
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        // Two separate groups — each with no grouped models.
        Assert.Equal(2, snapshot.Providers.Count);

        var codex = Assert.Single(snapshot.Providers, p => string.Equals(p.ProviderId, "codex", StringComparison.Ordinal));
        Assert.Empty(codex.Models);

        var spark = Assert.Single(snapshot.Providers, p => string.Equals(p.ProviderId, "codex.spark", StringComparison.Ordinal));
        Assert.Empty(spark.Models);
    }

    [Fact]
    public void Build_MinimaxIoAndCodingPlan_ProjectAsSeparateProviders()
    {
        var usages = new[]
        {
            new WindowedProviderUsage
            {
                ProviderId = "minimax-io",
                ProviderName = "MiniMax.io",
                IsAvailable = true,
                UsedPercent = 25,
                RequestsUsed = 250,
                RequestsAvailable = 1000,
            },
            new WindowedProviderUsage
            {
                ProviderId = "minimax-coding-plan",
                ProviderName = "Minimax.io Coding Plan",
                CardId = "burst",
                Name = "5h",
                WindowKind = WindowKind.Burst,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 40,
                RequestsUsed = 40,
                RequestsAvailable = 100,
                PeriodDuration = TimeSpan.FromHours(5),
            },
            new WindowedProviderUsage
            {
                ProviderId = "minimax-coding-plan",
                ProviderName = "Minimax.io Coding Plan",
                CardId = "weekly",
                Name = "Weekly",
                WindowKind = WindowKind.Rolling,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Coding,
                UsedPercent = 30,
                RequestsUsed = 150,
                RequestsAvailable = 500,
                PeriodDuration = TimeSpan.FromDays(7),
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var minimaxIo = Assert.Single(snapshot.Providers, p => string.Equals(p.ProviderId, "minimax-io", StringComparison.Ordinal));
        var minimaxCoding = Assert.Single(snapshot.Providers, p => string.Equals(p.ProviderId, "minimax-coding-plan", StringComparison.Ordinal));

        Assert.Equal("MiniMax.io", minimaxIo.ProviderName);
        Assert.Equal("Minimax.io Coding Plan", minimaxCoding.ProviderName);
        Assert.Empty(minimaxIo.Models);
        Assert.Empty(minimaxCoding.Models);
    }

    [Fact]
    public void Build_StaleClaudeCodeWindowsWithNewerFailure_ReportsUnavailableWithLastKnownReading()
    {
        // Real case: the last successful Claude read was hours ago; every later attempt
        // failed. The windows must stay visible as the last known reading, but the
        // provider itself must report unavailable so the UI does not present them as live.
        var lastGood = DateTime.UtcNow.AddHours(-17);
        var failed = DateTime.UtcNow.AddMinutes(-2);

        var usages = new ProviderUsage[]
        {
            new WindowedProviderUsage
            {
                ProviderId = "claude-code",
                CardId = "current-session",
                Name = "Current Session",
                WindowKind = WindowKind.None,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Usage,
                UsedPercent = 44,
                Description = "44% used (last refreshed 17h ago - data may be outdated)",
                FetchedAt = lastGood,
            },
            new WindowedProviderUsage
            {
                ProviderId = "claude-code",
                CardId = "all-models",
                Name = "All Models",
                WindowKind = WindowKind.None,
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Usage,
                UsedPercent = 33,
                Description = "5h: 44% | 7d: 33% used (last refreshed 17h ago - data may be outdated)",
                FetchedAt = lastGood,
            },
            new StatusProviderUsage
            {
                ProviderId = "claude-code",
                IsAvailable = false,
                State = ProviderUsageState.Unavailable,
                Description = "Claude usage endpoint unavailable",
                HttpStatus = 401,
                FetchedAt = failed,
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);
        Assert.False(provider.IsAvailable);
        Assert.Equal(ProviderUsageState.Unavailable, provider.State);
        Assert.Equal(lastGood, provider.FetchedAt);
        Assert.Contains("Claude usage endpoint unavailable", provider.Description, StringComparison.Ordinal);
        Assert.Contains("44% used", provider.Description, StringComparison.Ordinal);

        // The last known windows are still projected so the user can see what was last read.
        Assert.Equal(2, provider.Models.Count);
        Assert.Contains(provider.Models, m => string.Equals(m.ModelId, "current-session", StringComparison.Ordinal) && m.UsedPercentage == 44);
        Assert.Contains(provider.Models, m => string.Equals(m.ModelId, "all-models", StringComparison.Ordinal) && m.UsedPercentage == 33);
    }

    [Fact]
    public void Build_ClaudeRateLimited_KeepsLastKnownReadingAsStaleWith429()
    {
        // Real case: Claude's usage endpoint answered 429. The provider must report the
        // rate limit and flag the carried-forward windows as a stale last known reading,
        // so the UI shows the percentages with a small note instead of only the error.
        var lastGood = DateTime.UtcNow.AddMinutes(-12);
        var failed = DateTime.UtcNow.AddMinutes(-2);

        var usages = new ProviderUsage[]
        {
            new WindowedProviderUsage
            {
                ProviderId = "claude-code",
                CardId = "current-session",
                Name = "Current Session",
                IsAvailable = true,
                IsQuotaBased = true,
                PlanType = PlanType.Usage,
                UsedPercent = 44,
                Description = "44% used",
                FetchedAt = lastGood,
            },
            new StatusProviderUsage
            {
                ProviderId = "claude-code",
                IsAvailable = false,
                State = ProviderUsageState.Unavailable,
                Description = "Claude usage endpoint rate limited",
                HttpStatus = 429,
                FetchedAt = failed,
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);
        Assert.False(provider.IsAvailable);
        Assert.True(provider.IsStale);
        Assert.Equal(429, provider.HttpStatus);
        Assert.Equal(lastGood, provider.FetchedAt);
        Assert.Contains("rate limited", provider.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("showing last reading from", provider.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("44% used", provider.Description, StringComparison.Ordinal);
        Assert.Contains(provider.Models, m => string.Equals(m.ModelId, "current-session", StringComparison.Ordinal) && m.UsedPercentage == 44);
    }

    [Theory]
    [InlineData(429)]
    [InlineData(503)]
    public void Build_FailureWithoutAnySuccessfulReading_IsNotStale(int httpStatus)
    {
        var usages = new ProviderUsage[]
        {
            new StatusProviderUsage
            {
                ProviderId = "claude-code",
                IsAvailable = false,
                State = ProviderUsageState.Unavailable,
                Description = "Claude usage endpoint unavailable",
                HttpStatus = httpStatus,
                FetchedAt = DateTime.UtcNow,
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);
        Assert.False(provider.IsAvailable);
        Assert.False(provider.IsStale);
        Assert.Equal(httpStatus, provider.HttpStatus);
        Assert.Equal(0, provider.UsedPercent);
        Assert.DoesNotContain("showing last reading", provider.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_WhenLatestAttemptSucceeded_ProviderStaysAvailable()
    {
        var failedEarlier = DateTime.UtcNow.AddMinutes(-30);
        var succeeded = DateTime.UtcNow.AddMinutes(-1);

        var usages = new[]
        {
            new QuotaProviderUsage
            {
                ProviderId = "codex",
                IsAvailable = false,
                Description = "Claude usage endpoint unavailable",
                HttpStatus = 401,
                FetchedAt = failedEarlier,
            },
            new QuotaProviderUsage
            {
                ProviderId = "codex",
                IsAvailable = true,
                UsedPercent = 12,
                Description = "88% remaining",
                FetchedAt = succeeded,
            },
        };

        var snapshot = GroupedUsageProjectionService.Build(usages);

        var provider = Assert.Single(snapshot.Providers);
        Assert.True(provider.IsAvailable);
        Assert.Equal("88% remaining", provider.Description);
        Assert.Equal(12, provider.UsedPercent);
    }
}
