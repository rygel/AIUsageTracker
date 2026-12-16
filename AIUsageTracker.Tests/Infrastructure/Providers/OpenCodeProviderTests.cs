// <copyright file="OpenCodeProviderTests.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Net;
using System.Net.Http.Headers;
using AIUsageTracker.Core.Models;
using AIUsageTracker.Infrastructure.Providers;

namespace AIUsageTracker.Tests.Infrastructure.Providers;

public class OpenCodeProviderTests : HttpProviderTestBase<OpenCodeProvider>
{
    private const string UsageUrl = "https://opencode.ai/zen/go/v1/usage";

    // Sample response shape and values from the OpenCode Go usage documentation.
    private const string UsageJson = """
        {
            "usage": {
                "rolling": { "status": "ok", "percent": 30, "resetsAt": "2026-11-21T15:00:00.000Z" },
                "weekly": { "status": "rate-limited", "percent": 100, "resetsAt": "2026-11-23T00:00:00.000Z" },
                "monthly": { "status": "ok", "percent": 50, "resetsAt": "2026-12-01T00:00:00.000Z" }
            }
        }
        """;

    private readonly OpenCodeProvider _provider;

    public OpenCodeProviderTests()
    {
        this._provider = new OpenCodeProvider(this.HttpClient, this.Logger.Object);
        this.Config.ApiKey = "sk-test-key";
    }

    private static StringContent JsonContent(string json)
    {
        var content = new StringContent(json, System.Text.Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }

    [Fact]
    public async Task GetUsageAsync_ValidResponse_ReturnsRollingWeeklyAndMonthlyWindowsAsync()
    {
        this.SetupHttpResponse(
            request => string.Equals(request.RequestUri?.ToString(), UsageUrl, StringComparison.Ordinal) &&
                       string.Equals(request.Headers.Authorization?.Scheme, "Bearer", StringComparison.Ordinal) &&
                       string.Equals(request.Headers.Authorization?.Parameter, "sk-test-key", StringComparison.Ordinal),
            new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent(UsageJson) });

        var result = (await this._provider.GetUsageAsync(this.Config)).ToList();

        Assert.Equal(3, result.Count);
        Assert.All(result, usage =>
        {
            Assert.Equal("opencode-go", usage.ProviderId);
            Assert.Equal("OpenCode Go", usage.ProviderName);
            Assert.True(usage.IsAvailable);
            Assert.Equal(200, usage.HttpStatus);
            Assert.Equal(ProviderUsageState.Available, usage.State);
        });

        var rolling = Assert.IsType<WindowedProviderUsage>(result.Single(u => string.Equals(((WindowedProviderUsage)u).CardId, "rolling", StringComparison.Ordinal)));
        Assert.Equal("Rolling", rolling.Name);
        Assert.Equal("opencode-go", rolling.GroupId);
        Assert.Equal(30, rolling.UsedPercent, precision: 1);
        Assert.Equal(WindowKind.Burst, rolling.WindowKind);
        Assert.Equal(TimeSpan.FromHours(5), rolling.PeriodDuration);
        Assert.Equal(new DateTime(2026, 11, 21, 15, 0, 0, DateTimeKind.Utc), rolling.NextResetTime);
        Assert.True(rolling.IsQuotaBased);
        Assert.Equal(PlanType.Usage, rolling.PlanType);
        Assert.Equal("30% used", rolling.Description);

        var weekly = Assert.IsType<WindowedProviderUsage>(result.Single(u => string.Equals(((WindowedProviderUsage)u).CardId, "weekly", StringComparison.Ordinal)));
        Assert.Equal("Weekly", weekly.Name);
        Assert.Equal(100, weekly.UsedPercent, precision: 1);
        Assert.Equal(WindowKind.Rolling, weekly.WindowKind);
        Assert.Equal(TimeSpan.FromDays(7), weekly.PeriodDuration);
        Assert.Equal(new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc), weekly.NextResetTime);
        Assert.Equal("100% used — rate limited", weekly.Description);

        var monthly = Assert.IsType<WindowedProviderUsage>(result.Single(u => string.Equals(((WindowedProviderUsage)u).CardId, "monthly", StringComparison.Ordinal)));
        Assert.Equal("Monthly", monthly.Name);
        Assert.Equal(50, monthly.UsedPercent, precision: 1);
        Assert.Equal(WindowKind.Rolling, monthly.WindowKind);
        Assert.Equal(TimeSpan.FromDays(30), monthly.PeriodDuration);
        Assert.Equal(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), monthly.NextResetTime);
        Assert.Equal("50% used", monthly.Description);
    }

    [Fact]
    public async Task GetUsageAsync_PartialMeters_ReturnsOnlyPresentWindowsAsync()
    {
        this.SetupHttpResponse(UsageUrl, new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent("""
                {
                    "usage": {
                        "rolling": { "status": "ok", "percent": 12, "resetsAt": "2026-11-21T15:00:00.000Z" },
                        "monthly": { "status": "ok", "percent": 0, "resetsAt": "2026-12-01T00:00:00.000Z" }
                    }
                }
                """),
        });

        var result = (await this._provider.GetUsageAsync(this.Config)).Cast<WindowedProviderUsage>().ToList();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, u => string.Equals(u.CardId, "rolling", StringComparison.Ordinal) && u.UsedPercent == 12);
        Assert.Contains(result, u => string.Equals(u.CardId, "monthly", StringComparison.Ordinal) && u.UsedPercent == 0);
        Assert.DoesNotContain(result, u => string.Equals(u.CardId, "weekly", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetUsageAsync_MissingApiKey_ReturnsUnavailableAsync()
    {
        this.Config.ApiKey = string.Empty;

        var result = await this._provider.GetUsageAsync(this.Config);
        var usage = result.Single();

        Assert.False(usage.IsAvailable);
        Assert.Equal(ProviderUsageState.Missing, usage.State);
        Assert.Contains("API key missing", usage.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetUsageAsync_ExpiredKey_ReturnsApiErrorMessageAsync()
    {
        const string message = "This API key has expired. Create a new API key in OpenCode Console and replace it in your client or secret store. Signing in again will not renew this key. Manage your API keys at https://opencode.ai/console/wrk_test/keys.";
        var errorBody = System.Text.Json.JsonSerializer.Serialize(new
        {
            error = new { type = "authentication_error", code = "api_key_expired", message },
        });
        this.SetupHttpResponse(UsageUrl, new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = JsonContent(errorBody),
        });

        var result = await this._provider.GetUsageAsync(this.Config);
        var usage = Assert.Single(result);

        Assert.False(usage.IsAvailable);
        Assert.Equal(401, usage.HttpStatus);
        Assert.Equal(ProviderUsageState.Error, usage.State);
        Assert.Equal(message, usage.Description);
        Assert.NotNull(usage.FailureContext);
        Assert.Equal(HttpFailureClassification.Authentication, usage.FailureContext!.Classification);
    }

    [Fact]
    public async Task GetUsageAsync_NoGoSubscription_ReturnsApiErrorMessageAsync()
    {
        this.SetupHttpResponse(UsageUrl, new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = JsonContent("""
                { "type": "error", "error": { "type": "EntitlementError", "message": "OpenCode Go subscription required." } }
                """),
        });

        var result = await this._provider.GetUsageAsync(this.Config);
        var usage = Assert.Single(result);

        Assert.False(usage.IsAvailable);
        Assert.Equal(403, usage.HttpStatus);
        Assert.Equal("OpenCode Go subscription required.", usage.Description);
    }

    [Fact]
    public async Task GetUsageAsync_NonJsonErrorBody_FallsBackToStatusDescriptionAsync()
    {
        this.SetupHttpResponse(UsageUrl, new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("Not Found", System.Text.Encoding.UTF8, "text/plain"),
        });

        var result = await this._provider.GetUsageAsync(this.Config);
        var usage = Assert.Single(result);

        Assert.False(usage.IsAvailable);
        Assert.Equal(404, usage.HttpStatus);
        Assert.Equal("Request failed (404)", usage.Description);
    }

    [Fact]
    public async Task GetUsageAsync_MissingUsageField_ReturnsUnavailableAsync()
    {
        this.SetupHttpResponse(UsageUrl, new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent("{}"),
        });

        var result = await this._provider.GetUsageAsync(this.Config);
        var usage = Assert.Single(result);

        Assert.False(usage.IsAvailable);
        Assert.Equal(200, usage.HttpStatus);
        Assert.Contains("no limits", usage.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetUsageAsync_NoMeterPercentages_ReturnsUnavailableAsync()
    {
        this.SetupHttpResponse(UsageUrl, new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent("""
                {"usage":{"rolling":{"status":"ok"},"weekly":null,"monthly":{}}}
                """),
        });

        var result = await this._provider.GetUsageAsync(this.Config);
        var usage = Assert.Single(result);

        Assert.False(usage.IsAvailable);
        Assert.Equal(200, usage.HttpStatus);
        Assert.Contains("no limits", usage.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetUsageAsync_InvalidJson_ReturnsUnavailableAsync()
    {
        this.SetupHttpResponse(UsageUrl, new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent("<html>Error</html>"),
        });

        var result = await this._provider.GetUsageAsync(this.Config);
        var usage = Assert.Single(result);

        Assert.False(usage.IsAvailable);
        Assert.Contains("OpenCode Go usage call failed", usage.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StaticDefinition_DeclaresFlatWindowCardsForTheThreeMeters()
    {
        var def = OpenCodeProvider.StaticDefinition;

        Assert.Equal("opencode-go", def.ProviderId);
        Assert.Equal("OpenCode Go", def.DisplayName);
        Assert.Equal(PlanType.Usage, def.PlanType);
        Assert.True(def.IsQuotaBased);
        Assert.Equal(ProviderFamilyMode.FlatWindowCards, def.FamilyMode);
        Assert.True(def.FlatCardShowProviderPrefix);
        Assert.Contains(def.DiscoveryEnvironmentVariables, v => string.Equals(v, "OPENCODE_API_KEY", StringComparison.Ordinal));
        var schema = Assert.Single(def.SessionAuthFileSchemas);
        Assert.Equal("opencode", schema.RootProperty);
        Assert.Equal("key", schema.AccessTokenProperty);

        Assert.Equal(3, def.QuotaWindows.Count);
        Assert.Contains(def.QuotaWindows, w =>
            string.Equals(w.CardId, "rolling", StringComparison.Ordinal) &&
            string.Equals(w.DualBarLabel, "Rolling", StringComparison.Ordinal) &&
            w.Kind == WindowKind.Burst &&
            w.PeriodDuration == TimeSpan.FromHours(5));
        Assert.Contains(def.QuotaWindows, w =>
            string.Equals(w.CardId, "weekly", StringComparison.Ordinal) &&
            string.Equals(w.DualBarLabel, "Weekly", StringComparison.Ordinal) &&
            w.Kind == WindowKind.Rolling &&
            w.PeriodDuration == TimeSpan.FromDays(7));
        Assert.Contains(def.QuotaWindows, w =>
            string.Equals(w.CardId, "monthly", StringComparison.Ordinal) &&
            string.Equals(w.DualBarLabel, "Monthly", StringComparison.Ordinal) &&
            w.Kind == WindowKind.Rolling &&
            w.PeriodDuration == TimeSpan.FromDays(30));
    }
}
