// <copyright file="OpenCodeProvider.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIUsageTracker.Core.Models;
using AIUsageTracker.Core.Providers;
using Microsoft.Extensions.Logging;

namespace AIUsageTracker.Infrastructure.Providers;

/// <summary>
/// Queries the OpenCode Go usage API at <c>https://opencode.ai/zen/go/v1/usage</c>.
/// Returns the rolling (5-hour), weekly and monthly limits as separate flat window cards.
/// Complements the CLI-based <see cref="OpenCodeZenProvider"/> which shows cost, sessions,
/// messages, models, and tools.
/// </summary>
public class OpenCodeProvider : ProviderBase
{
    private const string ProviderDisplayName = "OpenCode Go";

    // OpenCode's own client reads this path from the Console origin (packages/core/src/usage-limits.ts).
    // The public docs also list /inference/go/v1/usage; both answer with the same usage API.
    private const string UsageEndpoint = "https://opencode.ai/zen/go/v1/usage";

    private readonly HttpClient _httpClient;
    private readonly ILogger<OpenCodeProvider> _logger;

    public OpenCodeProvider(HttpClient httpClient, ILogger<OpenCodeProvider> logger)
    {
        this._httpClient = httpClient;
        this._logger = logger;
    }

    public static ProviderDefinition StaticDefinition { get; } = new(
        "opencode-go",
        ProviderDisplayName,
        PlanType.Usage,
        isQuotaBased: true)
    {
        FamilyMode = ProviderFamilyMode.FlatWindowCards,
        FlatCardShowProviderPrefix = true,
        QuotaWindows = new QuotaWindowDefinition[]
        {
            new(WindowKind.Burst, "Rolling", PeriodDuration: TimeSpan.FromHours(5), CardId: "rolling"),
            new(WindowKind.Rolling, "Weekly", PeriodDuration: TimeSpan.FromDays(7), CardId: "weekly"),
            new(WindowKind.Rolling, "Monthly", PeriodDuration: TimeSpan.FromDays(30), CardId: "monthly"),
        },
        DiscoveryEnvironmentVariables = new[] { "OPENCODE_API_KEY" },
        SessionAuthFileSchemas = new[]
        {
            new ProviderAuthFileSchema("opencode", "key"),
        },
        AuthIdentityCandidatePathTemplates = new[]
        {
            "%USERPROFILE%\\.local\\share\\opencode\\auth.json",
            "%APPDATA%\\opencode\\auth.json",
            "%LOCALAPPDATA%\\opencode\\auth.json",
            "%USERPROFILE%\\.opencode\\auth.json",
        },
        BadgeColorHex = "#10B981",
        BadgeInitial = "OC",
    };

    /// <inheritdoc/>
    public override ProviderDefinition Definition => StaticDefinition;

    /// <inheritdoc/>
    public override string ProviderId => StaticDefinition.ProviderId;

    /// <inheritdoc/>
    public override async Task<IEnumerable<ProviderUsage>> GetUsageAsync(
        ProviderConfig config,
        Action<ProviderUsage>? progressCallback = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        var apiKey = config.ApiKey;
        if (string.IsNullOrEmpty(apiKey) && this.DiscoveryService != null)
        {
            apiKey = this.DiscoveryService.GetEnvironmentVariable("OPENCODE_API_KEY");
        }

        if (string.IsNullOrEmpty(apiKey))
        {
            return new[]
            {
                this.CreateUnavailableUsage(
                    "API key missing — configure OPENCODE_API_KEY or add key to opencode auth.json",
                    state: ProviderUsageState.Missing),
            };
        }

        try
        {
            using var request = CreateBearerRequest(HttpMethod.Get, UsageEndpoint, apiKey);
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.UserAgent.Add(new System.Net.Http.Headers.ProductInfoHeaderValue("AIUsageTracker", "1.0"));

            this._logger.LogDebug("Fetching OpenCode Go usage from {Url}", UsageEndpoint);
            using var response = await this._httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var httpStatus = (int)response.StatusCode;
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                var apiMessage = TryReadErrorMessage(responseBody);
                var description = string.IsNullOrWhiteSpace(apiMessage)
                    ? DescribeUnavailableStatus(response.StatusCode)
                    : apiMessage;
                this._logger.LogWarning(
                    "OpenCode Go usage API returned {StatusCode}: {Response}",
                    response.StatusCode,
                    responseBody);
                return new[]
                {
                    this.CreateUnavailableUsage(
                        description,
                        httpStatus,
                        config.AuthSource,
                        failureContext: HttpFailureContext.FromHttpStatus(httpStatus, description)),
                };
            }

            var usageResponse = DeserializeJsonOrDefault<OpenCodeUsageResponse>(responseBody);
            if (usageResponse?.Usage == null)
            {
                this._logger.LogWarning("OpenCode Go usage response missing 'usage' field: {Response}", responseBody);
                return new[]
                {
                    this.CreateUnavailableUsage(
                        "OpenCode Go usage response had no limits",
                        httpStatus,
                        config.AuthSource,
                        failureContext: new HttpFailureContext
                        {
                            Classification = HttpFailureClassification.Deserialization,
                            HttpStatus = httpStatus,
                            UserMessage = "OpenCode Go usage response had no limits",
                        }),
                };
            }

            var results = this.BuildWindowUsages(usageResponse.Usage, responseBody, httpStatus, config.AuthSource);
            if (results.Count == 0)
            {
                this._logger.LogWarning("OpenCode Go usage response contained no meter percentages: {Response}", responseBody);
                return new[]
                {
                    this.CreateUnavailableUsage(
                        "OpenCode Go usage response contained no limits",
                        httpStatus,
                        config.AuthSource,
                        failureContext: new HttpFailureContext
                        {
                            Classification = HttpFailureClassification.Deserialization,
                            HttpStatus = httpStatus,
                            UserMessage = "OpenCode Go usage response contained no limits",
                        }),
                };
            }

            this._logger.LogInformation(
                "OpenCode Go usage: {Summary}",
                string.Join(", ", results.OfType<WindowedProviderUsage>().Select(u => $"{u.Name}={u.UsedPercent.ToString("F0", CultureInfo.InvariantCulture)}%")));
            return results;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            this._logger.LogWarning(ex, "OpenCode Go usage API call failed");
            return new[]
            {
                this.CreateUnavailableUsage(DescribeUnavailableException(ex, "OpenCode Go usage call failed")),
            };
        }
    }

    private List<ProviderUsage> BuildWindowUsages(
        OpenCodeUsage usage,
        string responseBody,
        int httpStatus,
        string authSource)
    {
        var meters = new (string CardId, string Label, WindowKind Kind, TimeSpan Period, OpenCodeMeter? Meter)[]
        {
            ("rolling", "Rolling", WindowKind.Burst, TimeSpan.FromHours(5), usage.Rolling),
            ("weekly", "Weekly", WindowKind.Rolling, TimeSpan.FromDays(7), usage.Weekly),
            ("monthly", "Monthly", WindowKind.Rolling, TimeSpan.FromDays(30), usage.Monthly),
        };

        var results = new List<ProviderUsage>(meters.Length);
        foreach (var meter in meters)
        {
            if (meter.Meter?.Percent is not { } percentValue)
            {
                continue;
            }

            var usedPercent = UsageMath.ClampPercent(percentValue);
            var description = $"{usedPercent.ToString("F0", CultureInfo.InvariantCulture)}% used";
            if (string.Equals(meter.Meter.Status, "rate-limited", StringComparison.OrdinalIgnoreCase))
            {
                description += " — rate limited";
            }

            results.Add(new WindowedProviderUsage
            {
                ProviderId = this.ProviderId,
                ProviderName = ProviderDisplayName,
                CardId = meter.CardId,
                GroupId = this.ProviderId,
                Name = meter.Label,
                UsedPercent = usedPercent,
                NextResetTime = ParseResetTime(meter.Meter.ResetsAt),
                PeriodDuration = meter.Period,
                WindowKind = meter.Kind,
                IsQuotaBased = true,
                PlanType = this.Definition.PlanType,
                IsAvailable = true,
                Description = description,
                AuthSource = authSource,
                RawJson = responseBody,
                HttpStatus = httpStatus,
            });
        }

        return results;
    }

    private static string? TryReadErrorMessage(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (document.RootElement.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.Object &&
                    error.TryGetProperty("message", out var nestedMessage) &&
                    nestedMessage.ValueKind == JsonValueKind.String)
                {
                    return nestedMessage.GetString();
                }

                if (error.ValueKind == JsonValueKind.String)
                {
                    return error.GetString();
                }
            }

            if (document.RootElement.TryGetProperty("message", out var topMessage) &&
                topMessage.ValueKind == JsonValueKind.String)
            {
                return topMessage.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static DateTime? ParseResetTime(JsonElement? value)
    {
        if (value is not { } element)
        {
            return null;
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            return DateTime.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var parsed)
                ? parsed
                : null;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var number) && number > 0)
        {
            return number > 1e12
                ? DateTimeOffset.FromUnixTimeMilliseconds((long)number).UtcDateTime
                : DateTimeOffset.FromUnixTimeSeconds((long)number).UtcDateTime;
        }

        return null;
    }

    private sealed class OpenCodeUsageResponse
    {
        [JsonPropertyName("usage")]
        public OpenCodeUsage? Usage { get; set; }
    }

    private sealed class OpenCodeUsage
    {
        [JsonPropertyName("rolling")]
        public OpenCodeMeter? Rolling { get; set; }

        [JsonPropertyName("weekly")]
        public OpenCodeMeter? Weekly { get; set; }

        [JsonPropertyName("monthly")]
        public OpenCodeMeter? Monthly { get; set; }
    }

    private sealed class OpenCodeMeter
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("percent")]
        public double? Percent { get; set; }

        [JsonPropertyName("resetsAt")]
        public JsonElement? ResetsAt { get; set; }
    }
}
