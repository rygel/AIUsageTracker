// <copyright file="MainWindowRuntimeLogicTests.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Globalization;

using AIUsageTracker.Core.Models;
using AIUsageTracker.Infrastructure.Providers;
using AIUsageTracker.UI.Slim;

namespace AIUsageTracker.Tests.UI;

public sealed class MainWindowRuntimeLogicTests
{
    [Fact]
    public void BuildMainWindowUsageList_HidesCachedUsageForSuppressedProviderAliases()
    {
        var usages = new ProviderUsage[]
        {
            new StatusProviderUsage { ProviderId = GeminiProvider.StaticDefinition.ProviderId },
            new StatusProviderUsage { ProviderId = ClaudeCodeProvider.StaticDefinition.ProviderId },
        };

        var visible = MainWindowRuntimeLogic.BuildMainWindowUsageList(
            usages,
            suppressedProviderIds: GeminiProvider.StaticDefinition.AdditionalHandledProviderIds);

        Assert.Equal(ClaudeCodeProvider.StaticDefinition.ProviderId, Assert.Single(visible).ProviderId);
    }

    [Fact]
    public void CreatePollingRefreshDecision_BelowCooldown_DoesNotTriggerRefresh()
    {
        var now = new DateTime(2026, 3, 21, 12, 0, 0);
        var decision = MainWindowRuntimeLogic.CreatePollingRefreshDecision(
            lastRefreshTrigger: now.AddSeconds(-30),
            now: now,
            refreshCooldownSeconds: 120);

        Assert.False(decision.ShouldTriggerRefresh);
        Assert.Equal(30, decision.SecondsSinceLastRefresh);
    }

    [Fact]
    public void CreatePollingRefreshDecision_AtCooldown_TriggersRefresh()
    {
        var now = new DateTime(2026, 3, 21, 12, 0, 0);
        var decision = MainWindowRuntimeLogic.CreatePollingRefreshDecision(
            lastRefreshTrigger: now.AddSeconds(-120),
            now: now,
            refreshCooldownSeconds: 120);

        Assert.True(decision.ShouldTriggerRefresh);
        Assert.Equal(120, decision.SecondsSinceLastRefresh);
    }

    [Fact]
    public void CreatePollingRefreshDecision_NeverRefreshed_TriggersRefresh()
    {
        var now = new DateTime(2026, 3, 21, 12, 0, 0);
        var decision = MainWindowRuntimeLogic.CreatePollingRefreshDecision(
            lastRefreshTrigger: DateTime.MinValue,
            now: now,
            refreshCooldownSeconds: 120);

        Assert.True(decision.ShouldTriggerRefresh);
        Assert.True(decision.SecondsSinceLastRefresh > 120);
    }

    [Fact]
    public void ShouldRefreshTrayConfigs_WithoutCachedConfigs_ReturnsTrue()
    {
        var now = new DateTime(2026, 3, 21, 12, 0, 0, DateTimeKind.Utc);
        var shouldRefresh = MainWindowRuntimeLogic.ShouldRefreshTrayConfigs(
            hasCachedConfigs: false,
            lastRefreshUtc: now.AddMinutes(-1),
            nowUtc: now,
            refreshInterval: TimeSpan.FromMinutes(5));

        Assert.True(shouldRefresh);
    }

    [Fact]
    public void ShouldRefreshTrayConfigs_WithFreshCachedConfigs_ReturnsFalse()
    {
        var now = new DateTime(2026, 3, 21, 12, 0, 0, DateTimeKind.Utc);
        var shouldRefresh = MainWindowRuntimeLogic.ShouldRefreshTrayConfigs(
            hasCachedConfigs: true,
            lastRefreshUtc: now.AddMinutes(-2),
            nowUtc: now,
            refreshInterval: TimeSpan.FromMinutes(5));

        Assert.False(shouldRefresh);
    }

    [Fact]
    public void ShouldRefreshTrayConfigs_WithStaleCachedConfigs_ReturnsTrue()
    {
        var now = new DateTime(2026, 3, 21, 12, 0, 0, DateTimeKind.Utc);
        var shouldRefresh = MainWindowRuntimeLogic.ShouldRefreshTrayConfigs(
            hasCachedConfigs: true,
            lastRefreshUtc: now.AddMinutes(-10),
            nowUtc: now,
            refreshInterval: TimeSpan.FromMinutes(5));

        Assert.True(shouldRefresh);
    }

    [Fact]
    public void FormatMonitorOfflineStatus_NoLastUpdate_ReturnsNoDataMessage()
    {
        var now = new DateTime(2026, 3, 21, 14, 0, 0);

        var status = MainWindowRuntimeLogic.FormatMonitorOfflineStatus(DateTime.MinValue, now);

        Assert.Equal("Monitor offline — no data received yet", status);
    }

    [Fact]
    public void FormatMonitorOfflineStatus_SecondsElapsed_ReturnsSecondsMessage()
    {
        var now = new DateTime(2026, 3, 21, 14, 0, 30);
        var lastUpdate = now.AddSeconds(-12);

        var status = MainWindowRuntimeLogic.FormatMonitorOfflineStatus(lastUpdate, now);

        Assert.Equal("Monitor offline — last sync 12s ago", status);
    }

    [Fact]
    public void FormatMonitorOfflineStatus_MinutesElapsed_ReturnsMinutesMessage()
    {
        var now = new DateTime(2026, 3, 21, 14, 45, 0);
        var lastUpdate = now.AddMinutes(-17);

        var status = MainWindowRuntimeLogic.FormatMonitorOfflineStatus(lastUpdate, now);

        Assert.Equal("Monitor offline — last sync 17m ago", status);
    }

    [Fact]
    public void FormatMonitorOfflineStatus_HoursElapsed_ReturnsHoursMessage()
    {
        var now = new DateTime(2026, 3, 21, 19, 0, 0);
        var lastUpdate = now.AddHours(-3).AddMinutes(-20);

        var status = MainWindowRuntimeLogic.FormatMonitorOfflineStatus(lastUpdate, now);

        Assert.Equal("Monitor offline — last sync 3h ago", status);
    }

    [Fact]
    public void BuildTooltipContent_WithBurstAndWeeklyWindows_IncludesBothLimitAndResetLines()
    {
        var burstReset = new DateTime(2026, 4, 18, 10, 30, 0, DateTimeKind.Utc);
        var weeklyReset = new DateTime(2026, 4, 22, 15, 45, 0, DateTimeKind.Utc);
        var usage = new WindowedProviderUsage
        {
            ProviderId = "codex",
            ProviderName = "OpenAI (Codex)",
            IsAvailable = true,
            Description = "Primary plan",
            WindowCards = new List<WindowedProviderUsage>
            {
                new()
                {
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 40,
                    NextResetTime = burstReset,
                },
                new()
                {
                    Name = "Weekly",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 25,
                    NextResetTime = weeklyReset,
                },
            },
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("Model provider: codex", tooltip, StringComparison.Ordinal);
        Assert.Contains("5h limit: 60% remaining", tooltip, StringComparison.Ordinal);
        Assert.Contains($"5h resets: {UsageMath.FormatAbsoluteDate(burstReset)}", tooltip, StringComparison.Ordinal);
        Assert.Contains("Weekly limit: 75% remaining", tooltip, StringComparison.Ordinal);
        Assert.Contains($"Weekly resets: {UsageMath.FormatAbsoluteDate(weeklyReset)}", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTooltipContent_WithoutWindowCards_DoesNotIncludeWindowLimitLines()
    {
        var usage = new WindowedProviderUsage
        {
            ProviderId = "minimax-io",
            ProviderName = "MiniMax.io",
            IsAvailable = true,
            Description = "100,000 tokens used / 1,000,000 limit",
            UsedPercent = 10,
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("Model provider: minimax-io", tooltip, StringComparison.Ordinal);
        Assert.DoesNotContain("resets:", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("limit:", tooltip, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildTooltipContent_WithRelativeResetSetting_UsesRelativeResetStrings()
    {
        var burstReset = DateTime.UtcNow.AddDays(2).AddHours(3);
        var weeklyReset = DateTime.UtcNow.AddDays(6).AddHours(4);
        var usage = new WindowedProviderUsage
        {
            ProviderId = "codex",
            ProviderName = "OpenAI (Codex)",
            IsAvailable = true,
            WindowCards = new List<WindowedProviderUsage>
            {
                new()
                {
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 40,
                    NextResetTime = burstReset,
                },
                new()
                {
                    Name = "Weekly",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 25,
                    NextResetTime = weeklyReset,
                },
            },
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: true);

        Assert.NotNull(tooltip);
        Assert.Contains("Model provider: codex", tooltip, StringComparison.Ordinal);
        Assert.Contains($"5h resets: {UsageMath.FormatRelativeTime(burstReset)}", tooltip, StringComparison.Ordinal);
        Assert.Contains($"Weekly resets: {UsageMath.FormatRelativeTime(weeklyReset)}", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolveResetWindowLabel_CodingQuotaProviderWithoutExplicitWindow_FallsBackTo5h()
    {
        var usage = new QuotaProviderUsage
        {
            ProviderId = "zai-coding-plan",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            NextResetTime = DateTime.UtcNow.AddHours(2),
        };

        var label = MainWindowRuntimeLogic.ResolveResetWindowLabel(usage);

        Assert.Equal("5h", label);
    }

    [Fact]
    public void ResolveResetWindowLabel_GitHubCopilotMonthlyCard_ReturnsNull()
    {
        var usage = new WindowedProviderUsage
        {
            ProviderId = "github-copilot",
            CardId = "monthly",
            Name = "Monthly Quota",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            NextResetTime = DateTime.UtcNow.AddDays(20),
        };

        var label = MainWindowRuntimeLogic.ResolveResetWindowLabel(usage);

        Assert.Null(label);
    }

    [Fact]
    public void BuildTooltipContent_WithSingleCodingReset_Includes5hResetLine()
    {
        var reset = new DateTime(2026, 4, 18, 10, 30, 0, DateTimeKind.Utc);
        var usage = new WindowedProviderUsage
        {
            ProviderId = "zai-coding-plan",
            ProviderName = "Z.ai Coding Plan",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            Description = "80% remaining",
            NextResetTime = reset,
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains($"5h resets: {UsageMath.FormatAbsoluteDate(reset)}", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTooltipContent_ZaiFreshFiveHourWindow_IncludesItsResetLine()
    {
        var reset = new DateTime(2026, 4, 18, 10, 30, 0, DateTimeKind.Utc);
        var usage = new ModelScopedProviderUsage
        {
            ProviderId = "zai-coding-plan",
            ProviderName = "5h",
            ModelName = "5h",
            CardId = "5h",
            Name = "5h",
            WindowKind = WindowKind.Burst,
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 0,
            NextResetTime = reset,
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("Quota window: 5h", tooltip, StringComparison.Ordinal);
        Assert.Contains("Quota: 100% remaining", tooltip, StringComparison.Ordinal);
        Assert.Contains($"5h reset expires: {UsageMath.FormatAbsoluteDate(reset)}", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTooltipContent_ZaiWeeklyWindow_IncludesItsQuotaAndExpiry()
    {
        var reset = new DateTime(2026, 4, 22, 15, 45, 0, DateTimeKind.Utc);
        var usage = new ModelScopedProviderUsage
        {
            ProviderId = "zai-coding-plan",
            ProviderName = "Weekly",
            ModelName = "Weekly",
            CardId = "weekly",
            Name = "Weekly",
            WindowKind = WindowKind.Rolling,
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 11,
            NextResetTime = reset,
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("Quota window: Weekly", tooltip, StringComparison.Ordinal);
        Assert.Contains("Quota: 89% remaining", tooltip, StringComparison.Ordinal);
        Assert.Contains($"Weekly reset expires: {UsageMath.FormatAbsoluteDate(reset)}", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTooltipContent_WithSingleCopilotReset_IncludesGenericResetLine()
    {
        var reset = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var usage = new WindowedProviderUsage
        {
            ProviderId = "github-copilot",
            ProviderName = "GitHub Copilot",
            CardId = "monthly",
            Name = "Monthly Quota",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            Description = "80% remaining",
            NextResetTime = reset,
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains($"Resets: {UsageMath.FormatAbsoluteDate(reset)}", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTooltipContent_MinimaxCodingPlan_UsesUtcResetText()
    {
        var burstReset = new DateTime(2026, 4, 21, 20, 0, 0, DateTimeKind.Utc);
        var usage = new WindowedProviderUsage
        {
            ProviderId = MinimaxProvider.CodingPlanProviderId,
            ProviderName = "Minimax.io Coding Plan",
            IsAvailable = true,
            WindowCards = new List<WindowedProviderUsage>
            {
                new()
                {
                    ProviderId = MinimaxProvider.CodingPlanProviderId,
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 10,
                    NextResetTime = burstReset,
                },
            },
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("5h resets: Apr 21, 20:00 UTC", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTooltipContent_WithModelName_IncludesModelLine()
    {
        var usage = new ModelScopedProviderUsage
        {
            ProviderId = "gemini",
            ProviderName = "Gemini",
            ModelName = "gemini-2.5-pro",
            IsAvailable = true,
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("Gemini", tooltip, StringComparison.Ordinal);
        Assert.Contains("gemini-2.5-pro", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTooltipContent_UnavailableProvider_DoesNotShowDerivedQuotaFallbacks()
    {
        var reset = new DateTime(2026, 4, 21, 20, 0, 0, DateTimeKind.Utc);
        var usage = new WindowedProviderUsage
        {
            ProviderId = "codex",
            ProviderName = "OpenAI (Codex)",
            IsAvailable = false,
            State = ProviderUsageState.Unavailable,
            Description = "Temporarily paused after repeated failures",
            UsedPercent = 0,
            PeriodDuration = TimeSpan.FromDays(7),
            NextResetTime = reset,
            WindowCards = new List<WindowedProviderUsage>
            {
                new()
                {
                    ProviderId = "codex",
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 0,
                    NextResetTime = reset,
                },
            },
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("Status: Inactive", tooltip, StringComparison.Ordinal);
        Assert.Contains("Temporarily paused after repeated failures", tooltip, StringComparison.Ordinal);
        Assert.DoesNotContain("limit:", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("resets:", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Pace target:", tooltip, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Expected at this point:", tooltip, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveCardResetDisplay_DualBarsVisible_UsesBurstReset()
    {
        var burstReset = new DateTime(2026, 4, 21, 20, 0, 0, DateTimeKind.Utc);
        var weeklyReset = new DateTime(2026, 4, 26, 0, 0, 0, DateTimeKind.Utc);
        var usage = new WindowedProviderUsage
        {
            ProviderId = MinimaxProvider.CodingPlanProviderId,
            ProviderName = "Minimax.io Coding Plan",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 20,
            WindowCards = new List<WindowedProviderUsage>
            {
                new()
                {
                    ProviderId = MinimaxProvider.CodingPlanProviderId,
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 25,
                    NextResetTime = burstReset,
                },
                new()
                {
                    ProviderId = MinimaxProvider.CodingPlanProviderId,
                    Name = "Weekly",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 30,
                    NextResetTime = weeklyReset,
                },
            },
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: true, enablePaceAdjustment: true);

        var (resetTime, resetLabel) = MainWindowRuntimeLogic.ResolveCardResetDisplay(
            usage,
            presentation,
            showDualQuotaBars: true,
            dualQuotaSingleBarMode: DualQuotaSingleBarMode.Rolling);

        Assert.Equal(burstReset, resetTime);
        Assert.Equal("5h", resetLabel);
    }

    [Fact]
    public void ResolveCardResetDisplay_DualBarsCollapsed_RespectsSelectedWindow()
    {
        var burstReset = new DateTime(2026, 4, 21, 20, 0, 0, DateTimeKind.Utc);
        var weeklyReset = new DateTime(2026, 4, 26, 0, 0, 0, DateTimeKind.Utc);
        var usage = new WindowedProviderUsage
        {
            ProviderId = MinimaxProvider.CodingPlanProviderId,
            ProviderName = "Minimax.io Coding Plan",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 20,
            WindowCards = new List<WindowedProviderUsage>
            {
                new()
                {
                    ProviderId = MinimaxProvider.CodingPlanProviderId,
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 25,
                    NextResetTime = burstReset,
                },
                new()
                {
                    ProviderId = MinimaxProvider.CodingPlanProviderId,
                    Name = "Weekly",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 30,
                    NextResetTime = weeklyReset,
                },
            },
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: true, enablePaceAdjustment: true);

        var (resetTime, resetLabel) = MainWindowRuntimeLogic.ResolveCardResetDisplay(
            usage,
            presentation,
            showDualQuotaBars: false,
            dualQuotaSingleBarMode: DualQuotaSingleBarMode.Rolling);

        Assert.Equal(weeklyReset, resetTime);
        Assert.Equal("Weekly", resetLabel);
    }

    [Fact]
    public void Create_MinimaxCodingPlanDualBars_ComputesPaceBadges()
    {
        var now = DateTime.UtcNow;
        var usage = new WindowedProviderUsage
        {
            ProviderId = MinimaxProvider.CodingPlanProviderId,
            ProviderName = "Minimax.io Coding Plan",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 20,
            WindowCards = new List<WindowedProviderUsage>
            {
                new()
                {
                    ProviderId = MinimaxProvider.CodingPlanProviderId,
                    Name = "5h",
                    WindowKind = WindowKind.Burst,
                    UsedPercent = 20,
                    NextResetTime = now.AddHours(2),
                },
                new()
                {
                    ProviderId = MinimaxProvider.CodingPlanProviderId,
                    Name = "Weekly",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 35,
                    NextResetTime = now.AddDays(4),
                },
            },
        };

        var presentation = MainWindowRuntimeLogic.Create(usage, showUsed: true, enablePaceAdjustment: true);

        Assert.NotNull(presentation.DualBar);
        Assert.True(presentation.DualBar!.Primary.PaceColor.IsPaceAdjusted);
        Assert.True(presentation.DualBar.Secondary.PaceColor.IsPaceAdjusted);
        Assert.False(string.IsNullOrWhiteSpace(presentation.DualBar.Primary.PaceColor.BadgeText));
        Assert.False(string.IsNullOrWhiteSpace(presentation.DualBar.Secondary.PaceColor.BadgeText));
    }

    [Fact]
    public void BuildTooltipContent_WithResetCreditExpirations_ListsEachEarliestFirst()
    {
        // Per-reset expirations must appear under "Reset credits available: N" in ascending
        // order, regardless of input order, so the user sees the next available reset first.
        var earlier = DateTime.UtcNow.AddDays(3);
        var middle = DateTime.UtcNow.AddDays(10);
        var later = DateTime.UtcNow.AddDays(17).AddHours(3); // offset by hours so the "HH:mm" string differs

        var usage = new WindowedProviderUsage
        {
            ProviderId = "codex",
            ProviderName = "OpenAI (Codex)",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 25,
            ResetCreditsAvailable = 3,
            ResetCreditExpirationsUtc = new[] { later, earlier, middle },
            PeriodDuration = TimeSpan.FromDays(7),
            WindowKind = WindowKind.Rolling,
            WindowCards = new List<QuotaProviderUsage>
            {
                new WindowedProviderUsage
                {
                    ProviderId = "codex",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 25,
                    ResetCreditsAvailable = 3,
                    NextResetTime = earlier,
                },
            },
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.NotNull(tooltip);
        Assert.Contains("Reset credits available: 3", tooltip, StringComparison.Ordinal);
        Assert.Contains("- Expires", tooltip, StringComparison.Ordinal);

        // All three expirations should appear in ascending chronological order. The tooltip's
        // localized date strings may collapse when timestamps fall in the same minute, so
        // split on the "  - " bullet prefix and assert ordering by index instead of equality.
        var lines = tooltip!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var bulletLines = lines.Where(l => l.TrimStart().StartsWith("-", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, bulletLines.Count);

        // Each bullet contains one of the three expirations in ascending order.
        var idxEarlier = tooltip.IndexOf(earlier.ToLocalTime().ToString("ddd MMM d, HH:mm", CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var idxMiddle = tooltip.IndexOf(middle.ToLocalTime().ToString("ddd MMM d, HH:mm", CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.True(idxEarlier > 0, "earlier expiry must be present");
        Assert.True(idxMiddle > idxEarlier, $"middle should appear after earlier (earlier idx={idxEarlier}, middle idx={idxMiddle})");
        Assert.True(idxMiddle > 0, "middle expiry must be present");
    }

    [Fact]
    public void BuildTooltipContent_WithoutResetCreditExpirations_DoesNotRenderExpiryLines()
    {
        // When the API returns a count but no per-reset timestamps, no expiry bullets
        // should leak into the tooltip.
        var usage = new WindowedProviderUsage
        {
            ProviderId = "codex",
            ProviderName = "OpenAI (Codex)",
            IsAvailable = true,
            IsQuotaBased = true,
            PlanType = PlanType.Coding,
            UsedPercent = 25,
            ResetCreditsAvailable = 2,
            PeriodDuration = TimeSpan.FromDays(7),
            WindowKind = WindowKind.Rolling,
            WindowCards = new List<QuotaProviderUsage>
            {
                new WindowedProviderUsage
                {
                    ProviderId = "codex",
                    WindowKind = WindowKind.Rolling,
                    UsedPercent = 25,
                    ResetCreditsAvailable = 2,
                },
            },
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.Contains("Reset credits available: 2", tooltip, StringComparison.Ordinal);
        var lines = tooltip!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Single(lines, l => l.Contains("Reset credits available: 2", StringComparison.Ordinal));
    }

    [Fact]
    public void BuildTooltipContent_ZaiWeeklyResetCards_LabelsTheirWindowAndExpiry()
    {
        var expiry = DateTime.UtcNow.AddHours(4);
        var usage = new ModelScopedProviderUsage
        {
            ProviderId = "zai-coding-plan",
            ProviderName = "Z.ai Coding Plan",
            CardId = "weekly",
            Name = "Weekly",
            WindowKind = WindowKind.Rolling,
            IsAvailable = true,
            IsQuotaBased = true,
            UsedPercent = 20,
            ResetCreditsAvailable = 2,
            ResetCreditExpirationsUtc = new[] { expiry },
        };

        var tooltip = MainWindowRuntimeLogic.BuildTooltipContent(usage, usage.ProviderName!, useRelativeResetTime: false);

        Assert.Contains("Weekly reset cards available: 2", tooltip, StringComparison.Ordinal);
        Assert.Contains("Expires", tooltip, StringComparison.Ordinal);
    }
}
