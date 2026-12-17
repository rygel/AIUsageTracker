// <copyright file="ProviderCardPresentationCatalogTests.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using AIUsageTracker.Core.Models;
using AIUsageTracker.Core.MonitorClient;
using AIUsageTracker.UI.Slim;

namespace AIUsageTracker.Tests.UI;

public sealed class ProviderCardPresentationCatalogTests
{
    [Fact]
    public void Create_ReturnsMissingStatus_ForMissingKeyDescription()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openai",
            Description = "API key not found",
            IsAvailable = false,
            State = ProviderUsageState.Missing,
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.True(presentation.IsMissing);
        Assert.Contains("not found", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ProviderCardStatusTone.Missing, presentation.StatusTone);
        Assert.False(presentation.ShouldHaveProgress);
    }

    [Fact]
    public void Create_RendersAntigravityAsNormalQuotaProvider_WhenDescriptionMissing()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "antigravity",
            IsAvailable = true,
            IsQuotaBased = true,
            UsedPercent = 0, // 0% used → 100% remaining
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal("100% remaining", presentation.StatusText);
        Assert.True(presentation.ShouldHaveProgress);
    }

    [Fact]
    public void Create_ShowsProgress_ForClaudeCodeCard()
    {
        // claude-code is a standalone quota-based provider — it must show a progress bar.
        var usage = new QuotaProviderUsage
        {
            ProviderId = "claude-code",
            IsAvailable = true,
            IsQuotaBased = true,
            UsedPercent = 35, // 35% used → 65% remaining
            Description = "65% Remaining",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.True(presentation.ShouldHaveProgress);
        Assert.Equal(35, presentation.UsedPercent);
        Assert.Equal(65, presentation.RemainingPercent);
    }

    [Fact]
    public void Create_FormatsQuotaFractionStatus_WhenDisplayAsFraction()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "synthetic",
            IsAvailable = true,
            IsQuotaBased = true,
            DisplayAsFraction = true,
            RequestsUsed = 40,
            RequestsAvailable = 100,
            UsedPercent = 40,
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal("60 / 100 remaining", presentation.StatusText);
        Assert.True(presentation.ShouldHaveProgress);
        Assert.Equal(40, presentation.UsedPercent);
        Assert.Equal(60, presentation.RemainingPercent);
    }

    [Fact]
    public void Create_KeepsDescription_ForStatusUsage()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "mistral",
            Description = "Connected",
            IsAvailable = true,
            IsQuotaBased = true,
            IsStatusOnly = true,
            UsedPercent = 70,
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: true);

        Assert.Equal("Connected", presentation.StatusText);
        Assert.False(presentation.ShouldHaveProgress);
    }

    [Fact]
    public void Create_FormatsUsagePlanPercentStatus()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openrouter",
            IsAvailable = true,
            PlanType = PlanType.Usage,
            RequestsAvailable = 100,
            UsedPercent = 25,
            Description = "75% remaining",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal("75% remaining", presentation.StatusText);
    }

    [Fact]
    public void Create_UsesDescription_ForCurrencyUsagePlanStatus()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openrouter",
            IsAvailable = true,
            PlanType = PlanType.Usage,
            IsCurrencyUsage = true,
            RequestsAvailable = 100,
            RequestsUsed = 25,
            UsedPercent = 25,
            Description = "$75.00 remaining",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal("$75.00 remaining", presentation.StatusText);
    }

    [Fact]
    public void Create_UsagePlanWithEmptyDescription_DoesNotFallbackToPercentText()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openrouter",
            IsAvailable = true,
            PlanType = PlanType.Usage,
            RequestsAvailable = 100,
            UsedPercent = 25,
            Description = string.Empty,
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(string.Empty, presentation.StatusText);
    }

    [Fact]
    public void Create_FormatsDualQuotaBucketStatus_AndSuppressesSingleResetTime()
    {
        // Dual-bar data comes from WindowCards (flat ProviderUsage companion cards).
        var usage = new WindowedProviderUsage
        {
            ProviderId = "codex",
            IsAvailable = true,
            IsQuotaBased = true,
            UsedPercent = 4, // 4% used → 96% remaining
            NextResetTime = new DateTime(2026, 3, 7, 1, 0, 0),
            WindowCards = new[]
            {
                new WindowedProviderUsage { ProviderId = "codex", Name = "5h",     WindowKind = WindowKind.Burst,   UsedPercent = 4.0 },
                new WindowedProviderUsage { ProviderId = "codex", Name = "Weekly", WindowKind = WindowKind.Rolling, UsedPercent = 51.0 },
            },
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal("5h 96% remaining | Weekly 49% remaining", presentation.StatusText);
        Assert.True(presentation.SuppressSingleResetTime);
    }

    [Fact]
    public void Create_UsesDeclaredWindowLabels_ForKimiStyleLimitNames()
    {
        // Labels come from the provider definition's QuotaWindowDefinition.DualBarLabel.
        var usage = new WindowedProviderUsage
        {
            ProviderId = "kimi-for-coding",
            IsAvailable = true,
            IsQuotaBased = true,
            UsedPercent = 25,
            WindowCards = new[]
            {
                new WindowedProviderUsage { ProviderId = "kimi-for-coding", WindowKind = WindowKind.Burst,   UsedPercent = 0.0 },
                new WindowedProviderUsage { ProviderId = "kimi-for-coding", WindowKind = WindowKind.Rolling, UsedPercent = 25.0 },
            },
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: true);

        // DualBarLabel from Kimi definition: Burst="5h", Rolling="Weekly"
        Assert.Equal("5h 0% used | Weekly 25% used", presentation.StatusText);
    }

    // --- Pipeline regression tests ---
    // These tests verify the full pipeline from AgentGroupedUsageSnapshot through
    // GroupedUsageDisplayAdapter → ProviderCardPresentationCatalog so that bugs
    // suppressed by a broken intermediate layer cannot be masked.
    [Fact]
    public void Pipeline_KimiProviderDetailsWithoutModels_ProducesParentCard()
    {
        var snapshot = new AgentGroupedUsageSnapshot
        {
            Providers = new[]
            {
                new AgentGroupedProviderUsage
                {
                    ProviderId = "kimi-for-coding",
                    IsAvailable = true,
                    IsQuotaBased = true,
                    UsedPercent = 25,
                    Models = Array.Empty<AgentGroupedModelUsage>(),
                    ProviderDetails = new[]
                    {
                        new WindowedProviderUsage
                        {
                            ProviderId = "kimi-for-coding",
                            Name = "5h Limit",
                            WindowKind = WindowKind.Burst,
                            UsedPercent = 0,
                        },
                        new WindowedProviderUsage
                        {
                            ProviderId = "kimi-for-coding",
                            Name = "Weekly Limit",
                            WindowKind = WindowKind.Rolling,
                            UsedPercent = 25,
                        },
                    },
                },
            },
        };

        var usages = GroupedUsageDisplayAdapter.Expand(snapshot);
        var parent = (WindowedProviderUsage)Assert.Single(usages);
        Assert.NotNull(parent.WindowCards);
        Assert.Equal(2, parent.WindowCards!.Count);
    }

    [Fact]
    public void Pipeline_ClaudeCodeProviderDetailsWithoutModels_ProducesParentCard()
    {
        var snapshot = new AgentGroupedUsageSnapshot
        {
            Providers = new[]
            {
                new AgentGroupedProviderUsage
                {
                    ProviderId = "claude-code",
                    IsAvailable = true,
                    IsQuotaBased = true,
                    UsedPercent = 51,
                    Models = Array.Empty<AgentGroupedModelUsage>(),
                    ProviderDetails = new[]
                    {
                        new WindowedProviderUsage
                        {
                            ProviderId = "claude-code",
                            Name = "Current Session",
                            WindowKind = WindowKind.Burst,
                            UsedPercent = 51,
                        },
                        new WindowedProviderUsage
                        {
                            ProviderId = "claude-code",
                            Name = "All Models",
                            WindowKind = WindowKind.Rolling,
                            UsedPercent = 49,
                        },
                    },
                },
            },
        };

        var usages = GroupedUsageDisplayAdapter.Expand(snapshot);
        var parent = (WindowedProviderUsage)Assert.Single(usages);
        Assert.NotNull(parent.WindowCards);
        Assert.Equal(2, parent.WindowCards!.Count);
    }

    [Fact]
    public void Pipeline_ClaudeCodeProviderDetailsOnly_ProducesDualWindowStatus()
    {
        var snapshot = new AgentGroupedUsageSnapshot
        {
            Providers = new[]
            {
                new AgentGroupedProviderUsage
                {
                    ProviderId = "codex",
                    IsAvailable = true,
                    IsQuotaBased = true,
                    UsedPercent = 84,
                    Models = Array.Empty<AgentGroupedModelUsage>(),
                    ProviderDetails = new[]
                    {
                        new ModelScopedProviderUsage
                        {
                            ProviderId = "codex",
                            WindowKind = WindowKind.Burst,
                            UsedPercent = 84,
                            ModelName = "gpt-4",
                        },
                        new ModelScopedProviderUsage
                        {
                            ProviderId = "codex",
                            WindowKind = WindowKind.Rolling,
                            UsedPercent = 16,
                            ModelName = "gpt-4",
                        },
                    },
                },
            },
        };

        var usages = GroupedUsageDisplayAdapter.Expand(snapshot);
        var usage = Assert.Single(usages);
        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        // Codex DualBarLabels: Burst="5h", Rolling="Weekly"
        Assert.Equal("5h 16% remaining | Weekly 84% remaining", presentation.StatusText);
    }

    [Theory]
    [InlineData("opencode-zen")]
    [InlineData("opencode-go")]
    public void Create_UsesCompactInlineStatus_ForOpenCodeProviders(string providerId)
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = providerId,
            IsAvailable = true,
            PlanType = PlanType.Usage,
            IsCurrencyUsage = true,
            IsTooltipOnly = true,
            RequestsUsed = 12.34,
            Description = "$12.34 (4 sessions, 198 msgs, 7 days)",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal("$12.34", presentation.StatusText);
    }

    [Fact]
    public void Create_ShowsWarningTone_ForHttp429Response()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openai",
            IsAvailable = false,
            HttpStatus = 429,
            State = ProviderUsageState.Error,
            Description = "Rate limited — retry in 60 seconds",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(ProviderCardStatusTone.Warning, presentation.StatusTone);
        Assert.False(presentation.IsError, "HTTP 429 should not be treated as a generic error (would show red)");
        Assert.False(presentation.ShouldHaveProgress);
        Assert.Contains("Rate limited", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_ShowsFallbackRateLimitText_WhenDescriptionIsEmpty()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openai",
            IsAvailable = false,
            HttpStatus = 429,
            State = ProviderUsageState.Error,
            Description = string.Empty,
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(ProviderCardStatusTone.Warning, presentation.StatusTone);
        Assert.Contains("Rate limited", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_TreatsNon429HttpErrorsAsError()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openai",
            IsAvailable = false,
            HttpStatus = 503,
            State = ProviderUsageState.Error,
            Description = "Service unavailable",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(ProviderCardStatusTone.Error, presentation.StatusTone);
        Assert.True(presentation.IsError);
    }

    [Fact]
    public void Create_RateLimitedWithLastKnownReading_ShowsPercentagesWithoutErrorText()
    {
        // Claude Code case: the usage endpoint was rate limited, but the last successful
        // reading is still carried on the card. The card shows the normal percentage text
        // and a small stale symbol (IsStale), never the rate-limit error sentence.
        var usage = new QuotaProviderUsage
        {
            ProviderId = "claude-code",
            IsAvailable = false,
            IsStale = true,
            HttpStatus = 429,
            State = ProviderUsageState.Unavailable,
            IsQuotaBased = true,
            PlanType = PlanType.Usage,
            UsedPercent = 44,
            RequestsUsed = 44,
            RequestsAvailable = 100,
            Description = "Claude usage endpoint rate limited — showing last reading from 09:41: 44% used",
            FetchedAt = DateTime.UtcNow.AddMinutes(-12),
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.True(presentation.ShouldHaveProgress);
        Assert.False(presentation.IsError);
        Assert.Equal(ProviderCardStatusTone.Secondary, presentation.StatusTone);
        Assert.True(presentation.IsStale);
        Assert.Equal(44, presentation.UsedPercent);
        Assert.Equal("56% remaining", presentation.StatusText);
        Assert.DoesNotContain("rate limited", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("showing last reading", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_ErrorWithLastKnownReading_ShowsPercentagesWithoutErrorText()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "codex",
            IsAvailable = false,
            IsStale = true,
            HttpStatus = 503,
            State = ProviderUsageState.Error,
            IsQuotaBased = true,
            PlanType = PlanType.Usage,
            UsedPercent = 42,
            RequestsUsed = 42,
            RequestsAvailable = 100,
            Description = "Service unavailable — showing last reading from 09:41: 58% remaining",
            FetchedAt = DateTime.UtcNow.AddMinutes(-30),
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.True(presentation.ShouldHaveProgress);
        Assert.False(presentation.IsError);
        Assert.Equal(ProviderCardStatusTone.Secondary, presentation.StatusTone);
        Assert.True(presentation.IsStale);
        Assert.Equal(42, presentation.UsedPercent);
        Assert.Equal("58% remaining", presentation.StatusText);
        Assert.DoesNotContain("Service unavailable", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_StaleDualBarReading_ShowsBucketPercentagesNotErrorText()
    {
        var usage = new WindowedProviderUsage
        {
            ProviderId = "codex",
            IsAvailable = false,
            IsStale = true,
            HttpStatus = 429,
            State = ProviderUsageState.Unavailable,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 40,
            Description = "Codex usage endpoint rate limited — showing last reading from 09:41",
            FetchedAt = DateTime.UtcNow.AddMinutes(-15),
            WindowCards = new[]
            {
                new QuotaProviderUsage
                {
                    ProviderId = "codex",
                    CardId = "5h",
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 40,
                    IsQuotaBased = true,
                    NextResetTime = DateTime.UtcNow.AddHours(3),
                },
                new QuotaProviderUsage
                {
                    ProviderId = "codex",
                    CardId = "weekly",
                    Name = "Weekly",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 20,
                    IsQuotaBased = true,
                    NextResetTime = DateTime.UtcNow.AddDays(4),
                },
            },
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.True(presentation.ShouldHaveProgress);
        Assert.True(presentation.IsStale);
        Assert.False(presentation.IsError);
        Assert.Equal(ProviderCardStatusTone.Secondary, presentation.StatusTone);
        Assert.NotNull(presentation.DualBar);
        Assert.Contains("5h", presentation.StatusText, StringComparison.Ordinal);
        Assert.Contains("Weekly", presentation.StatusText, StringComparison.Ordinal);
        Assert.DoesNotContain("rate limited", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("showing last reading", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_StaleWithoutAnyValues_ShowsNoProgress()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openai",
            IsAvailable = false,
            IsStale = true,
            HttpStatus = 429,
            State = ProviderUsageState.Unavailable,
            Description = "Rate limited — retry in 60 seconds",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.False(presentation.ShouldHaveProgress);
        Assert.Equal(ProviderCardStatusTone.Warning, presentation.StatusTone);
        Assert.Contains("Rate limited", presentation.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_ShowsWarningTone_ForExpiredSubscription()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "synthetic",
            IsAvailable = false,
            State = ProviderUsageState.Expired,
            Description = "No active subscription",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(ProviderCardStatusTone.Warning, presentation.StatusTone);
        Assert.True(presentation.IsExpired);
        Assert.False(presentation.IsError);
        Assert.False(presentation.IsMissing);
        Assert.False(presentation.ShouldHaveProgress);
        Assert.Equal("No active subscription", presentation.StatusText);
    }

    [Fact]
    public void Create_ShowsWarningTone_ForUnavailableProvider()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openrouter",
            IsAvailable = false,
            State = ProviderUsageState.Unavailable,
            Description = "Temporarily paused after repeated failures",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(ProviderCardStatusTone.Warning, presentation.StatusTone);
        Assert.False(presentation.IsError);
        Assert.False(presentation.IsMissing);
        Assert.False(presentation.ShouldHaveProgress);
        Assert.Equal("Temporarily paused after repeated failures", presentation.StatusText);
    }

    [Fact]
    public void Create_DoesNotFormatQuotaText_WhenProviderIsUnavailableWithoutTypedState()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openrouter",
            IsAvailable = false,
            State = ProviderUsageState.Available,
            IsQuotaBased = true,
            UsedPercent = 0,
            Description = "Monitor paused",
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.False(presentation.ShouldHaveProgress);
        Assert.Equal("Monitor paused", presentation.StatusText);
    }

    [Fact]
    public void Create_ShowsFallbackText_ForUnavailableProviderWithEmptyDescription()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "openrouter",
            IsAvailable = false,
            State = ProviderUsageState.Unavailable,
            Description = string.Empty,
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(ProviderCardStatusTone.Warning, presentation.StatusTone);
        Assert.Equal("Provider unavailable", presentation.StatusText);
        Assert.False(presentation.ShouldHaveProgress);
    }

    [Fact]
    public void Create_ShowsFallbackText_ForExpiredSubscriptionWithEmptyDescription()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "synthetic",
            IsAvailable = false,
            State = ProviderUsageState.Expired,
            Description = string.Empty,
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: false);

        Assert.Equal(ProviderCardStatusTone.Warning, presentation.StatusTone);
        Assert.True(presentation.IsExpired);
        Assert.Equal("Subscription expired", presentation.StatusText);
    }
}
