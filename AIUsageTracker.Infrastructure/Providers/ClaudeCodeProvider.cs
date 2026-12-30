// <copyright file="ClaudeCodeProvider.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIUsageTracker.Core.Models;
using AIUsageTracker.Core.Providers;
using Microsoft.Extensions.Logging;

namespace AIUsageTracker.Infrastructure.Providers;

public class ClaudeCodeProvider : ProviderBase
{
    /// <summary>
    /// The OAuth usage endpoint for Claude subscriptions.
    /// </summary>
    internal const string OAuthUsageEndpoint = "https://api.anthropic.com/api/oauth/usage";

    /// <summary>
    /// The beta header required for OAuth usage endpoint.
    /// </summary>
    internal const string OAuthBetaHeader = "oauth-2025-04-20";

    private readonly ILogger<ClaudeCodeProvider> _logger;
    private readonly HttpClient _httpClient;

    public ClaudeCodeProvider(ILogger<ClaudeCodeProvider> logger, HttpClient httpClient)
    {
        this._logger = logger;
        this._httpClient = httpClient;
    }

    public static ProviderDefinition StaticDefinition { get; } = new(
        "claude-code",
        "Claude Code",
        PlanType.Usage,
        isQuotaBased: true)
    {
        DiscoveryEnvironmentVariables = new[] { "ANTHROPIC_API_KEY", "CLAUDE_API_KEY" },
        IconAssetName = "anthropic",
        BadgeColorHex = "#FFA500",
        BadgeInitial = "C",
        AuthIdentityCandidatePathTemplates = new[]
        {
            "%USERPROFILE%\\.claude\\.credentials.json",
        },
        SessionAuthFileSchemas = new[]
        {
            new ProviderAuthFileSchema("claudeAiOauth", "accessToken"),
        },
        QuotaWindows = new QuotaWindowDefinition[]
        {
            new(WindowKind.None, "Current Session", ChildProviderId: "claude-code.current-session", SettingsLabel: "Current Session (5-hour quota)", DetailName: "Current Session", PeriodDuration: TimeSpan.FromHours(5)),
            new(WindowKind.None, "Sonnet",          ChildProviderId: "claude-code.sonnet",          SettingsLabel: "Sonnet (7-day model quota)",    DetailName: "Sonnet",          PeriodDuration: TimeSpan.FromDays(7)),
            new(WindowKind.None, "Opus",            ChildProviderId: "claude-code.opus",            SettingsLabel: "Opus (7-day model quota)",      DetailName: "Opus",            PeriodDuration: TimeSpan.FromDays(7)),
            new(WindowKind.None, "Fable",           ChildProviderId: "claude-code.fable",           SettingsLabel: "Fable (7-day model quota)",     DetailName: "Fable",           PeriodDuration: TimeSpan.FromDays(7)),
            new(WindowKind.None, "All Models",      ChildProviderId: "claude-code.all-models",      SettingsLabel: "All Models (7-day combined)",   DetailName: "All Models",      PeriodDuration: TimeSpan.FromDays(7)),
        },
        FamilyMode = ProviderFamilyMode.FlatWindowCards,
        FlatCardShowProviderPrefix = true,
    };

    /// <inheritdoc/>
    public override ProviderDefinition Definition => StaticDefinition;

    /// <inheritdoc/>
    public override string ProviderId => StaticDefinition.ProviderId;

    /// <inheritdoc/>
    public override async Task<IEnumerable<ProviderUsage>> GetUsageAsync(ProviderConfig config, Action<ProviderUsage>? progressCallback = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        var providerLabel = ProviderMetadataCatalog.GetConfiguredDisplayName(config.ProviderId);

        // Check if API key is configured
        if (string.IsNullOrEmpty(config.ApiKey))
        {
            return new[]
            {
                new StatusProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                IsAvailable = false,
                Description = "No API key configured",
                State = ProviderUsageState.Missing,
                RawJson = "{\"source\":\"claude-code\",\"status\":\"api_key_missing\"}",
                HttpStatus = 401,
            },
            };
        }

        // Prefer the freshest local Claude session over the stored key. The Claude Code CLI
        // refreshes .credentials.json, and the desktop app keeps its own OAuth session in
        // config.json (DPAPI-wrapped). The stored key goes stale once either session expires.
        var effectiveApiKey = config.ApiKey;
        var cliCredentials = this.ReadCliCredentials();
        var hasDesktopToken = ClaudeDesktopCredentials.TryGetAccessToken(out var desktopToken, out var desktopExpiresAt);

        var now = DateTime.UtcNow;
        var candidates = new List<(string Token, DateTime? ExpiresAtUtc)>(2);
        if (!string.IsNullOrWhiteSpace(cliCredentials.Token))
        {
            candidates.Add((cliCredentials.Token, cliCredentials.ExpiresAtUtc));
        }

        if (hasDesktopToken && !string.IsNullOrWhiteSpace(desktopToken))
        {
            candidates.Add((desktopToken, desktopExpiresAt));
        }

        if (candidates.Count > 0)
        {
            var best = candidates
                .OrderByDescending(candidate => candidate.ExpiresAtUtc is null || candidate.ExpiresAtUtc > now)
                .ThenByDescending(candidate => candidate.ExpiresAtUtc ?? DateTime.MaxValue)
                .First();
            effectiveApiKey = best.Token;
            this._logger.LogDebug("Using a refreshed Claude OAuth token ({Length} chars)", best.Token.Length);
        }

        return await this.GetUsageFromOAuthAsync(effectiveApiKey, providerLabel, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<IEnumerable<ProviderUsage>> GetUsageFromOAuthAsync(
        string accessToken,
        string providerLabel,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = CreateBearerRequest(HttpMethod.Get, OAuthUsageEndpoint, accessToken);
            request.Headers.Add("anthropic-beta", OAuthBetaHeader);

            using var response = await this._httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var statusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                return this.UsageUnavailable(
                    providerLabel,
                    response.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                        ? "Claude usage endpoint rate limited"
                        : "Claude usage endpoint unavailable",
                    statusCode,
                    body);
            }

            var usage = JsonSerializer.Deserialize<OAuthUsageResponse>(body);
            return usage == null
                ? this.UsageUnavailable(providerLabel, "Claude usage response was empty", statusCode, body)
                : this.ParseOAuthUsageResponse(usage, body, statusCode, providerLabel);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            this._logger.LogDebug(ex, "Claude usage refresh failed");
            return this.UsageUnavailable(providerLabel, "Claude usage refresh failed");
        }
    }

    private StatusProviderUsage[] UsageUnavailable(string providerLabel, string description, int statusCode = 0, string? body = null)
    {
        return new[]
        {
            new StatusProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                IsAvailable = false,
                State = ProviderUsageState.Unavailable,
                Description = description,
                HttpStatus = statusCode,
                RawJson = body,
                FailureContext = statusCode >= 400 ? HttpFailureContext.FromHttpStatus(statusCode, description) : null,
            },
        };
    }

    private (string? Token, DateTime? ExpiresAtUtc) ReadCliCredentials()
    {
        try
        {
            var credentialsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".claude",
                ".credentials.json");

            if (!File.Exists(credentialsPath))
            {
                return (null, null);
            }

            var json = File.ReadAllText(credentialsPath);
            using var doc = JsonDocument.Parse(json);

            if (!doc.RootElement.TryGetProperty("claudeAiOauth", out var oauth))
            {
                return (null, null);
            }

            if (!oauth.TryGetProperty("accessToken", out var tokenElement))
            {
                return (null, null);
            }

            var token = tokenElement.GetString();
            if (string.IsNullOrWhiteSpace(token))
            {
                return (null, null);
            }

            DateTime? expiresAtUtc = null;
            if (oauth.TryGetProperty("expiresAt", out var expiresElement)
                && expiresElement.ValueKind == JsonValueKind.Number
                && expiresElement.TryGetInt64(out var expiresAtMillis)
                && expiresAtMillis > 0)
            {
                expiresAtUtc = DateTimeOffset.FromUnixTimeMilliseconds(expiresAtMillis).UtcDateTime;
            }

            this._logger.LogDebug("Re-read fresh OAuth token from credentials file ({Length} chars)", token.Length);
            return (token, expiresAtUtc);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            this._logger.LogDebug(ex, "Failed to re-read OAuth token from credentials file");
            return (null, null);
        }
    }

    private List<ProviderUsage> ParseOAuthUsageResponse(OAuthUsageResponse response, string rawJson, int httpStatus, string providerLabel)
    {
        var results = new List<ProviderUsage>();

        if (response.FiveHour != null)
        {
            results.Add(new WindowedProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                CardId = "current-session",
                GroupId = this.ProviderId,
                Name = "Current Session",
                UsedPercent = UsageMath.ClampPercent(response.FiveHour.Utilization),
                NextResetTime = response.FiveHour.ResetsAt,
                PeriodDuration = TimeSpan.FromHours(5),
                IsQuotaBased = true,
                PlanType = this.Definition.PlanType,
                IsAvailable = true,
                RawJson = rawJson,
                HttpStatus = httpStatus,
                Description = $"{response.FiveHour.Utilization.ToString("F0", CultureInfo.InvariantCulture)}% used",
            });
        }

        if (response.SevenDaySonnet != null)
        {
            results.Add(new WindowedProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                CardId = "sonnet",
                GroupId = this.ProviderId,
                Name = "Sonnet",
                UsedPercent = UsageMath.ClampPercent(response.SevenDaySonnet.Utilization),
                NextResetTime = response.SevenDay?.ResetsAt,
                PeriodDuration = TimeSpan.FromDays(7),
                IsQuotaBased = true,
                PlanType = this.Definition.PlanType,
                IsAvailable = true,
                RawJson = rawJson,
                HttpStatus = httpStatus,
                Description = $"{response.SevenDaySonnet.Utilization.ToString("F0", CultureInfo.InvariantCulture)}% used",
            });
        }

        if (response.SevenDayOpus != null)
        {
            results.Add(new WindowedProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                CardId = "opus",
                GroupId = this.ProviderId,
                Name = "Opus",
                UsedPercent = UsageMath.ClampPercent(response.SevenDayOpus.Utilization),
                NextResetTime = response.SevenDay?.ResetsAt,
                PeriodDuration = TimeSpan.FromDays(7),
                IsQuotaBased = true,
                PlanType = this.Definition.PlanType,
                IsAvailable = true,
                RawJson = rawJson,
                HttpStatus = httpStatus,
                Description = $"{response.SevenDayOpus.Utilization.ToString("F0", CultureInfo.InvariantCulture)}% used",
            });
        }

        // Newer per-model weekly quotas (e.g. Fable) are only reported in the "limits" array
        foreach (var limit in response.Limits ?? [])
        {
            var modelName = limit?.Scope?.Model?.DisplayName;
            if (!string.Equals(limit?.Kind, "weekly_scoped", StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(modelName) ||
                limit?.Percent is not { } percent)
            {
                continue;
            }

            var cardId = modelName.ToLowerInvariant();
            if (results.OfType<WindowedProviderUsage>().Any(card => string.Equals(card.CardId, cardId, StringComparison.Ordinal)))
            {
                continue;
            }

            results.Add(new WindowedProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                CardId = cardId,
                GroupId = this.ProviderId,
                Name = modelName,
                UsedPercent = UsageMath.ClampPercent(percent),
                NextResetTime = limit.ResetsAt?.UtcDateTime,
                PeriodDuration = TimeSpan.FromDays(7),
                IsQuotaBased = true,
                PlanType = this.Definition.PlanType,
                IsAvailable = true,
                RawJson = rawJson,
                HttpStatus = httpStatus,
                Description = $"{percent.ToString("F0", CultureInfo.InvariantCulture)}% used",
            });
        }

        // All-models 7-day rolling quota
        if (response.SevenDay != null)
        {
            var desc = response.FiveHour != null
                ? $"5h: {response.FiveHour.Utilization.ToString("F0", CultureInfo.InvariantCulture)}% | 7d: {response.SevenDay.Utilization.ToString("F0", CultureInfo.InvariantCulture)}% used"
                : $"7d: {response.SevenDay.Utilization.ToString("F0", CultureInfo.InvariantCulture)}% used";
            if (response.ExtraUsage?.IsEnabled == true)
            {
                desc += " | Extra usage enabled";
            }

            results.Add(new WindowedProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                CardId = "all-models",
                GroupId = this.ProviderId,
                Name = "All Models",
                UsedPercent = UsageMath.ClampPercent(response.SevenDay.Utilization),
                NextResetTime = response.SevenDay.ResetsAt,
                PeriodDuration = TimeSpan.FromDays(7),
                IsQuotaBased = true,
                PlanType = this.Definition.PlanType,
                IsAvailable = true,
                RawJson = rawJson,
                HttpStatus = httpStatus,
                Description = desc,
            });
        }

        if (results.Count == 0)
        {
            results.Add(new StatusProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = providerLabel,
                IsAvailable = true,
                RawJson = rawJson,
                HttpStatus = httpStatus,
                Description = "Usage data unavailable",
            });
        }

        return results;
    }

    /// <summary>
    /// Response model for the OAuth usage endpoint.
    /// </summary>
    internal sealed class OAuthUsageResponse
    {
        [JsonPropertyName("five_hour")]
        public OAuthQuotaBucket? FiveHour { get; set; }

        [JsonPropertyName("seven_day")]
        public OAuthQuotaBucket? SevenDay { get; set; }

        [JsonPropertyName("seven_day_sonnet")]
        public OAuthModelQuota? SevenDaySonnet { get; set; }

        [JsonPropertyName("seven_day_opus")]
        public OAuthModelQuota? SevenDayOpus { get; set; }

        [JsonPropertyName("extra_usage")]
        public OAuthExtraUsage? ExtraUsage { get; set; }

        [JsonPropertyName("limits")]
        public IReadOnlyList<OAuthLimit?>? Limits { get; set; }
    }

    /// <summary>
    /// Entry of the "limits" array; model-specific entries carry a scope.
    /// </summary>
    internal sealed class OAuthLimit
    {
        [JsonPropertyName("kind")]
        public string? Kind { get; set; }

        [JsonPropertyName("percent")]
        public double? Percent { get; set; }

        [JsonPropertyName("resets_at")]
        public DateTimeOffset? ResetsAt { get; set; }

        [JsonPropertyName("scope")]
        public OAuthLimitScope? Scope { get; set; }
    }

    internal sealed class OAuthLimitScope
    {
        [JsonPropertyName("model")]
        public OAuthLimitModel? Model { get; set; }
    }

    internal sealed class OAuthLimitModel
    {
        [JsonPropertyName("display_name")]
        public string? DisplayName { get; set; }
    }

    /// <summary>
    /// Quota bucket with utilization percentage and reset time.
    /// </summary>
    internal sealed class OAuthQuotaBucket
    {
        [JsonPropertyName("utilization")]
        public double Utilization { get; set; }

        [JsonPropertyName("resets_at")]
        public DateTime? ResetsAt { get; set; }
    }

    /// <summary>
    /// Model-specific quota information.
    /// </summary>
    internal sealed class OAuthModelQuota
    {
        [JsonPropertyName("utilization")]
        public double Utilization { get; set; }
    }

    /// <summary>
    /// Extra usage (overage) information.
    /// </summary>
    internal sealed class OAuthExtraUsage
    {
        [JsonPropertyName("is_enabled")]
        public bool IsEnabled { get; set; }
    }
}
