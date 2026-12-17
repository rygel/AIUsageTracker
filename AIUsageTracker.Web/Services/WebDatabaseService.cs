// <copyright file="WebDatabaseService.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Diagnostics;
using System.Globalization;

using AIUsageTracker.Core.Interfaces;
using AIUsageTracker.Core.Models;

using Dapper;

using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Caching.Memory;

namespace AIUsageTracker.Web.Services;

public class WebDatabaseService : IWebDatabaseRepository
{
    private const string ProvidersSql = @"
            SELECT 
                p.provider_id AS ProviderId, 
                p.provider_name AS ProviderName, 
                p.is_active AS IsActive,
                p.auth_source AS AuthSource,
                p.account_name AS AccountName,
                h.requests_percentage AS LatestUsage,
                COALESCE(h.is_available, 0) AS LatestUsageAvailable,
                h.next_reset_time AS NextResetTime
            FROM providers p
            LEFT JOIN (
                SELECT provider_id, requests_percentage, next_reset_time, is_available, MAX(id)
                FROM provider_history
                GROUP BY provider_id
            ) h ON p.provider_id = h.provider_id
            WHERE p.is_active = 1";

    private const string UsageSummarySql = @"
            SELECT 
                COUNT(DISTINCT provider_id) as ProviderCount,
                AVG(requests_percentage) as AverageUsage,
                MAX(fetched_at) as LastUpdate
            FROM provider_history
            WHERE id IN (
                SELECT MAX(id) FROM provider_history GROUP BY provider_id
            )
              AND is_available = 1";

    private const string HistorySamplesSql = @"
            WITH normalized AS (
                SELECT h.provider_id AS provider_id,
                       h.requests_used AS requests_used,
                       h.requests_available AS requests_available,
                       h.is_available AS is_available,
                       h.response_latency_ms AS response_latency_ms,
                       h.status_message AS status_message,
                       h.requests_percentage AS requests_percentage,
                       h.next_reset_time AS next_reset_time,
                       CASE
                           WHEN typeof(h.fetched_at) IN ('integer', 'real')
                               THEN datetime(CAST(h.fetched_at AS INTEGER), 'unixepoch')
                           ELSE datetime(h.fetched_at)
                       END AS fetched_at
                FROM provider_history h
                WHERE h.provider_id IN @ProviderIds
                  AND (@AvailableOnly = 0 OR h.is_available = 1)
            ),
            ranked AS (
                SELECT provider_id,
                       requests_used,
                       requests_available,
                       is_available,
                       response_latency_ms,
                       status_message,
                       requests_percentage,
                       next_reset_time,
                       fetched_at,
                       ROW_NUMBER() OVER (PARTITION BY provider_id ORDER BY datetime(fetched_at) DESC) AS RowNum
                FROM normalized
                WHERE datetime(fetched_at) >= datetime(@CutoffUtc)
            )
            SELECT * FROM ranked
            WHERE RowNum <= @MaxSamples
            ORDER BY provider_id, datetime(fetched_at) ASC";

    private const string ChartDataSql = @"
            SELECT
                h.provider_id AS ProviderId,
                MIN(p.provider_name) AS ProviderName,
                datetime((strftime('%s', h.fetched_at) / @BucketSeconds) * @BucketSeconds, 'unixepoch') AS Timestamp,
                AVG(h.requests_percentage) AS UsedPercent,
                MAX(h.requests_used) AS RequestsUsed
            FROM provider_history h
            JOIN providers p ON h.provider_id = p.provider_id
            WHERE h.fetched_at >= @CutoffUtc
              AND h.is_available = 1
            GROUP BY h.provider_id, (strftime('%s', h.fetched_at) / @BucketSeconds)
            ORDER BY Timestamp ASC";

    private const string SpendingTrendSql = @"
            WITH normalized AS (
                SELECT h.provider_id AS ProviderId,
                       MIN(p.provider_name) AS ProviderName,
                       h.requests_used AS Amount,
                       CASE
                           WHEN typeof(h.fetched_at) IN ('integer', 'real')
                               THEN date(CAST(h.fetched_at AS INTEGER), 'unixepoch')
                           ELSE date(h.fetched_at)
                       END AS Day
                FROM provider_history h
                JOIN providers p ON h.provider_id = p.provider_id
                WHERE h.provider_id IN @ProviderIds
                  AND h.fetched_at >= @CutoffUtc
                  AND h.is_available = 1
            )
            SELECT ProviderId,
                   ProviderName,
                   Day AS Date,
                   MAX(Amount) AS Amount
            FROM normalized
            GROUP BY ProviderId, Day
            ORDER BY Day ASC";

    private const string RecentResetEventsSql = @"
            SELECT 
                id AS Id, 
                provider_id AS ProviderId, 
                provider_name AS ProviderName,
                previous_usage AS PreviousUsage, 
                new_usage AS NewUsage,
                reset_type AS ResetType, 
                timestamp AS Timestamp
            FROM reset_events
            WHERE timestamp >= @CutoffUtc
            ORDER BY timestamp ASC";

    private const string ProviderResetEventsSql = @"
            SELECT 
                id AS Id, 
                provider_id AS ProviderId, 
                provider_name AS ProviderName,
                previous_usage AS PreviousUsage, 
                new_usage AS NewUsage,
                reset_type AS ResetType, 
                timestamp AS Timestamp
            FROM reset_events
            WHERE provider_id = @ProviderId
            ORDER BY timestamp DESC
            LIMIT @Limit";

    private readonly WebDatabaseConnectionFactory _connectionFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<WebDatabaseService> _logger;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public WebDatabaseService(IMemoryCache cache, ILogger<WebDatabaseService> logger, IAppPathProvider pathProvider)
        : this(cache, logger, pathProvider, connectionFactory: null, databasePathOverride: null)
    {
    }

    internal WebDatabaseService(
        IMemoryCache cache,
        ILogger<WebDatabaseService> logger,
        IAppPathProvider pathProvider,
        WebDatabaseConnectionFactory? connectionFactory,
        string? databasePathOverride)
    {
        ArgumentNullException.ThrowIfNull(pathProvider);

        this._cache = cache;
        this._logger = logger;
        this._connectionFactory = connectionFactory
            ?? new WebDatabaseConnectionFactory(
                !string.IsNullOrWhiteSpace(databasePathOverride)
                    ? databasePathOverride
                    : pathProvider.GetDatabasePath());
    }

    public bool IsDatabaseAvailable()
    {
        return this._connectionFactory.IsDatabaseAvailable();
    }

    public async Task<IReadOnlyList<ProviderInfo>> GetProvidersAsync()
    {
        var sw = Stopwatch.StartNew();

        var results = await this.QueryIfDatabaseAvailableAsync(
            async connection => (await connection.QueryAsync<ProviderInfo>(ProvidersSql).ConfigureAwait(false)).ToList(),
            []).ConfigureAwait(false);
        WebProviderDisplayNameMapper.Apply(results);

        this._logger.LogInformation(
            "WebDB GetProvidersAsync count={Count} elapsedMs={ElapsedMs}",
            results.Count,
            sw.ElapsedMilliseconds);
        return results;
    }

    public async Task<IReadOnlyList<ProviderUsage>> GetLatestUsageAsync(bool includeInactive = false)
    {
        var sw = Stopwatch.StartNew();

        var list = (await this.QueryUsageListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<dynamic>(WebDatabaseQueryBuilder.BuildLatestUsageQuery(includeInactive))).ConfigureAwait(false)).ToList();

        list = await this.MergeLastKnownReadingsAsync(list).ConfigureAwait(false);

        if (!includeInactive)
        {
            list = list.Where(u => u.IsAvailable || u.IsStale).ToList();
        }

        this._logger.LogInformation(
            "WebDB GetLatestUsageAsync count={Count} includeInactive={IncludeInactive} elapsedMs={ElapsedMs}",
            list.Count,
            includeInactive,
            sw.ElapsedMilliseconds);
        return list;
    }

    /// <summary>
    /// When a provider's newest stored attempt failed (e.g. its endpoint returned HTTP 429)
    /// but an earlier successful reading exists, keep the earlier values visible: the
    /// returned usage carries the last known percentages, is flagged stale, and its
    /// description is a small note naming the failure and when the reading was taken.
    /// Providers that never succeeded are returned unchanged.
    /// </summary>
    private async Task<List<ProviderUsage>> MergeLastKnownReadingsAsync(List<ProviderUsage> latest)
    {
        var failedProviderIds = latest
            .Where(u => !u.IsAvailable)
            .Select(u => u.ProviderId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (failedProviderIds.Count == 0)
        {
            return latest;
        }

        var lastAvailable = await this.QueryUsageListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<dynamic>(
                WebDatabaseQueryBuilder.BuildLatestAvailableUsageQuery(),
                new { ProviderIds = failedProviderIds })).ConfigureAwait(false);
        var lastByProvider = lastAvailable
            .Where(u => u is QuotaProviderUsage)
            .GroupBy(u => u.ProviderId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < latest.Count; i++)
        {
            var current = latest[i];
            if (current.IsAvailable || !lastByProvider.TryGetValue(current.ProviderId, out var lastKnown))
            {
                continue;
            }

            lastKnown.IsAvailable = false;
            lastKnown.IsStale = true;
            if (current.HttpStatus is >= 100 and <= 599)
            {
                lastKnown.HttpStatus = current.HttpStatus;
            }

            lastKnown.Description = ComposeLastKnownDescription(current, lastKnown);
            latest[i] = lastKnown;
        }

        return latest;
    }

    private static string ComposeLastKnownDescription(ProviderUsage failure, ProviderUsage lastKnown)
    {
        var failureText = string.IsNullOrWhiteSpace(failure.Description)
            ? "Provider unavailable"
            : failure.Description.Trim();
        var utc = lastKnown.FetchedAt.Kind == DateTimeKind.Utc
            ? lastKnown.FetchedAt
            : lastKnown.FetchedAt.ToUniversalTime();
        var when = utc.Date == DateTime.UtcNow.Date
            ? utc.ToString("HH:mm", CultureInfo.InvariantCulture)
            : utc.ToString("MMM d, HH:mm", CultureInfo.InvariantCulture);
        var note = failure.HttpStatus == 429 && !failureText.Contains("rate limit", StringComparison.OrdinalIgnoreCase)
            ? $"rate limited — showing last reading from {when}"
            : $"showing last reading from {when}";
        var lastText = string.IsNullOrWhiteSpace(lastKnown.Description) ? string.Empty : lastKnown.Description.Trim();
        return string.IsNullOrEmpty(lastText)
            ? $"{failureText} — {note}"
            : $"{failureText} — {note}: {lastText}";
    }

    public async Task<IReadOnlyList<ProviderUsage>> GetHistoryAsync(int limit = 100)
    {
        return await this.QueryUsageListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<dynamic>(WebDatabaseQueryBuilder.BuildHistoryQuery(limit))).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ProviderUsage>> GetProviderHistoryAsync(string providerId, int limit = 100)
    {
        return await this.QueryUsageListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<dynamic>(WebDatabaseQueryBuilder.BuildProviderHistoryQuery(limit), new { ProviderId = providerId })).ConfigureAwait(false);
    }

    public async Task<UsageSummary> GetUsageSummaryAsync()
    {
        var cacheKey = "db:usage-summary";
        if (this._cache.TryGetValue<UsageSummary>(cacheKey, out var cached) && cached != null)
        {
            return cached;
        }

        if (!this.IsDatabaseAvailable())
        {
            return new UsageSummary();
        }

        var sw = Stopwatch.StartNew();

        var result = await this.QuerySingleIfDatabaseAvailableAsync(
            connection => connection.QuerySingleOrDefaultAsync<UsageSummary>(UsageSummarySql),
            new UsageSummary()).ConfigureAwait(false);
        this._cache.Set(cacheKey, result, TimeSpan.FromMinutes(5));
        this._logger.LogInformation(
            "WebDB GetUsageSummaryAsync providerCount={ProviderCount} elapsedMs={ElapsedMs}",
            result.ProviderCount,
            sw.ElapsedMilliseconds);
        return result;
    }

    public async Task<IReadOnlyList<ProviderUsage>> GetHistorySamplesAsync(IEnumerable<string> providerIds, int lookbackHours, int maxSamples)
    {
        return await this.GetHistorySamplesAsync(providerIds, lookbackHours, maxSamples, availableOnly: false).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ProviderUsage>> GetAvailableHistorySamplesAsync(IEnumerable<string> providerIds, int lookbackHours, int maxSamples)
    {
        return await this.GetHistorySamplesAsync(providerIds, lookbackHours, maxSamples, availableOnly: true).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<ProviderUsage>> GetHistorySamplesAsync(IEnumerable<string> providerIds, int lookbackHours, int maxSamples, bool availableOnly)
    {
        var cutoffUtc = DateTime.UtcNow
            .AddHours(-lookbackHours)
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        return await this.QueryUsageListIfDatabaseAvailableAsync(
            async connection => await connection.QueryAsync<dynamic>(HistorySamplesSql, new
            {
                ProviderIds = providerIds,
                CutoffUtc = cutoffUtc,
                MaxSamples = maxSamples,
                AvailableOnly = availableOnly ? 1 : 0,
            }).ConfigureAwait(false)).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ProviderUsage>> GetAllHistoryForExportAsync(int limit = 0)
    {
        return await this.QueryUsageListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<dynamic>(WebDatabaseQueryBuilder.BuildExportHistoryQuery(limit))).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ChartDataPoint>> GetChartDataAsync(int hours = 24)
    {
        var sw = Stopwatch.StartNew();

        var cutoffUtc = DateTime.UtcNow.AddHours(-hours).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var bucketMinutes = hours switch
        {
            <= 24 => 1,
            <= 72 => 5,
            <= 168 => 15,
            _ => 60,
        };
        var bucketSeconds = bucketMinutes * 60;

        var list = await this.QueryDisplayNamedListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<ChartDataPoint>(ChartDataSql, new
            {
                CutoffUtc = cutoffUtc,
                BucketSeconds = bucketSeconds,
            }),
            []).ConfigureAwait(false);

        this._logger.LogInformation(
            "WebDB GetChartDataAsync hours={Hours} bucketMinutes={BucketMinutes} rows={Count} elapsedMs={ElapsedMs}",
            hours,
            bucketMinutes,
            list.Count,
            sw.ElapsedMilliseconds);
        return list;
    }

    public async Task<IReadOnlyList<SpendingTrendPoint>> GetSpendingTrendAsync(IEnumerable<string> providerIds, int days = 30)
    {
        var sw = Stopwatch.StartNew();

        var ids = providerIds as IReadOnlyCollection<string> ?? providerIds.ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var cutoffUtc = DateTime.UtcNow.AddDays(-days).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        var list = await this.QueryDisplayNamedListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<SpendingTrendPoint>(SpendingTrendSql, new
            {
                ProviderIds = ids,
                CutoffUtc = cutoffUtc,
            }),
            []).ConfigureAwait(false);

        this._logger.LogInformation(
            "WebDB GetSpendingTrendAsync days={Days} providers={ProviderCount} rows={Count} elapsedMs={ElapsedMs}",
            days,
            ids.Count,
            list.Count,
            sw.ElapsedMilliseconds);
        return list;
    }

    public async Task<IReadOnlyList<ResetEvent>> GetRecentResetEventsAsync(int hours = 24)
    {
        var sw = Stopwatch.StartNew();

        var cutoffUtc = DateTime.UtcNow.AddHours(-hours).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        var results = await this.QueryDisplayNamedListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<ResetEvent>(RecentResetEventsSql, new { CutoffUtc = cutoffUtc }),
            []).ConfigureAwait(false);
        this._logger.LogInformation(
            "WebDB GetRecentResetEventsAsync hours={Hours} count={Count} elapsedMs={ElapsedMs}",
            hours,
            results.Count,
            sw.ElapsedMilliseconds);
        return results;
    }

    public async Task<IReadOnlyList<ResetEvent>> GetResetEventsAsync(string providerId, int limit = 50)
    {
        var results = await this.QueryDisplayNamedListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<ResetEvent>(ProviderResetEventsSql, new { ProviderId = providerId, Limit = limit }),
            []).ConfigureAwait(false);
        return results;
    }

    public async Task<(IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows, int TotalCount)> GetProvidersRawAsync(int page = 1, int pageSize = 100)
    {
        return await this.GetTableRawAsync("providers", page, pageSize).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows, int TotalCount)> GetProviderHistoryRawAsync(int page = 1, int pageSize = 100)
    {
        return await this.GetTableRawAsync("provider_history", page, pageSize, "fetched_at DESC").ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows, int TotalCount)> GetRawSnapshotsRawAsync(int page = 1, int pageSize = 100)
    {
        return await this.GetTableRawAsync("raw_snapshots", page, pageSize, "fetched_at DESC").ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows, int TotalCount)> GetResetEventsRawAsync(int page = 1, int pageSize = 100)
    {
        return await this.GetTableRawAsync("reset_events", page, pageSize, "timestamp DESC").ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ModelUsageBreakdown>> GetModelUsageBreakdownAsync(int hours = 168)
    {
        var cutoffUtc = DateTime.UtcNow.AddHours(-hours).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        const string sql = @"
            SELECT
                COALESCE(h.model_name, h.name, h.provider_id) AS ModelName,
                MIN(p.provider_name) AS ProviderName,
                COUNT(*) AS SampleCount,
                SUM(h.requests_used) AS TotalUsed,
                AVG(h.requests_percentage) AS AvgUsedPercent
            FROM provider_history h
            JOIN providers p ON h.provider_id = p.provider_id
            WHERE h.fetched_at >= @CutoffUtc
              AND (h.model_name IS NOT NULL OR h.name IS NOT NULL)
            GROUP BY COALESCE(h.model_name, h.name, h.provider_id)
            ORDER BY TotalUsed DESC";

        return await this.QueryIfDatabaseAvailableAsync(
            async connection => (await connection.QueryAsync<ModelUsageBreakdown>(sql, new { CutoffUtc = cutoffUtc }).ConfigureAwait(false)).ToList(),
            []).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<LatencyDataPoint>> GetLatencyTrendAsync(int hours = 24)
    {
        var cutoffUtc = DateTime.UtcNow.AddHours(-hours).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var bucketSeconds = hours <= 24 ? 60 : hours <= 72 ? 300 : 3600;

        const string sql = @"
            SELECT
                h.provider_id AS ProviderId,
                MIN(p.provider_name) AS ProviderName,
                datetime((strftime('%s', h.fetched_at) / @BucketSeconds) * @BucketSeconds, 'unixepoch') AS Timestamp,
                AVG(h.response_latency_ms) AS AvgLatencyMs,
                MAX(h.response_latency_ms) AS MaxLatencyMs
            FROM provider_history h
            JOIN providers p ON h.provider_id = p.provider_id
            WHERE h.fetched_at >= @CutoffUtc
              AND h.response_latency_ms > 0
            GROUP BY h.provider_id, (strftime('%s', h.fetched_at) / @BucketSeconds)
            ORDER BY Timestamp ASC";

        return await this.QueryDisplayNamedListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<LatencyDataPoint>(sql, new { CutoffUtc = cutoffUtc, BucketSeconds = bucketSeconds }),
            []).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<HttpStatusHistoryPoint>> GetHttpStatusHistoryAsync(int hours = 24)
    {
        var cutoffUtc = DateTime.UtcNow.AddHours(-hours).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var bucketSeconds = hours <= 24 ? 60 : hours <= 72 ? 300 : 3600;

        const string sql = @"
            SELECT
                h.provider_id AS ProviderId,
                MIN(p.provider_name) AS ProviderName,
                datetime((strftime('%s', h.fetched_at) / @BucketSeconds) * @BucketSeconds, 'unixepoch') AS Timestamp,
                SUM(CASE WHEN h.http_status >= 200 AND h.http_status < 300 THEN 1 ELSE 0 END) AS SuccessCount,
                SUM(CASE WHEN h.http_status >= 400 THEN 1 ELSE 0 END) AS ErrorCount,
                COUNT(*) AS TotalCount
            FROM provider_history h
            JOIN providers p ON h.provider_id = p.provider_id
            WHERE h.fetched_at >= @CutoffUtc
            GROUP BY h.provider_id, (strftime('%s', h.fetched_at) / @BucketSeconds)
            ORDER BY Timestamp ASC";

        return await this.QueryDisplayNamedListIfDatabaseAvailableAsync(
            connection => connection.QueryAsync<HttpStatusHistoryPoint>(sql, new { CutoffUtc = cutoffUtc, BucketSeconds = bucketSeconds }),
            []).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DetailsJsonEntry>> GetRecentDetailsJsonAsync(int limit = 20)
    {
        const string sql = @"
            SELECT
                h.provider_id AS ProviderId,
                MIN(p.provider_name) AS ProviderName,
                h.details_json AS DetailsJson,
                h.fetched_at AS FetchedAt
            FROM provider_history h
            JOIN providers p ON h.provider_id = p.provider_id
            WHERE h.details_json IS NOT NULL
              AND h.details_json != ''
              AND h.details_json != '[]'
              AND h.details_json != '{}'
            GROUP BY h.provider_id
            ORDER BY MAX(h.id) DESC
            LIMIT @Limit";

        return await this.QueryIfDatabaseAvailableAsync(
            async connection =>
            {
                var rows = await connection.QueryAsync<dynamic>(sql, new { Limit = limit }).ConfigureAwait(false);
                return rows.Select(r => new DetailsJsonEntry
                {
                    ProviderId = (string)r.ProviderId,
                    ProviderName = (string)r.ProviderName,
                    DetailsJson = (string?)r.DetailsJson ?? string.Empty,
                    FetchedAt = ParseFetchedAt(r.FetchedAt),
                }).ToList();
            },
            []).ConfigureAwait(false);
    }

    public string GetDatabasePath() => this._connectionFactory.GetDatabasePath();

    private static DateTime ParseFetchedAt(object? value)
    {
        if (value == null || value is DBNull)
        {
            return DateTime.UtcNow;
        }

        if (value is DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc ? dt : dt.ToUniversalTime();
        }

        if (value is long epoch)
        {
            return DateTimeOffset.FromUnixTimeSeconds(epoch).UtcDateTime;
        }

        if (value is double dbl && double.IsFinite(dbl))
        {
            return DateTimeOffset.FromUnixTimeSeconds((long)dbl).UtcDateTime;
        }

        return DateTime.TryParse(
            Convert.ToString(value, CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : DateTime.UtcNow;
    }

    private async Task<(IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows, int TotalCount)> GetTableRawAsync(string tableName, int page, int pageSize, string? orderBy = null)
    {
        if (!this.IsDatabaseAvailable())
        {
            return ([], 0);
        }

        await this._semaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            using var connection = this.CreateReadConnection();
            await connection.OpenAsync().ConfigureAwait(false);

            return await WebDatabaseRawTableReader.ReadTableAsync(connection, tableName, page, pageSize, orderBy)
                .ConfigureAwait(false);
        }
        finally
        {
            this._semaphore.Release();
        }
    }

    private async Task<T> QueryIfDatabaseAvailableAsync<T>(
        Func<SqliteConnection, Task<T>> queryAsync,
        T unavailableValue)
    {
        if (!this.IsDatabaseAvailable())
        {
            return unavailableValue;
        }

        using var connection = this.CreateReadConnection();
        await connection.OpenAsync().ConfigureAwait(false);
        return await queryAsync(connection).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<ProviderUsage>> QueryUsageListIfDatabaseAvailableAsync(
        Func<SqliteConnection, Task<IEnumerable<dynamic>>> queryAsync)
    {
        return await this.QueryIfDatabaseAvailableAsync(
            async connection =>
            {
                var rows = await queryAsync(connection).ConfigureAwait(false);
                return rows.Select(WebProviderUsageMapper.Map).ToList();
            },
            []).ConfigureAwait(false);
    }

    private async Task<T> QuerySingleIfDatabaseAvailableAsync<T>(
        Func<SqliteConnection, Task<T?>> queryAsync,
        T unavailableValue)
        where T : class
    {
        return await this.QueryIfDatabaseAvailableAsync(
            async connection => await queryAsync(connection).ConfigureAwait(false) ?? unavailableValue,
            unavailableValue).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<T>> QueryDisplayNamedListIfDatabaseAvailableAsync<T>(
        Func<SqliteConnection, Task<IEnumerable<T>>> queryAsync,
        IReadOnlyList<T> unavailableValue)
    {
        return await this.QueryIfDatabaseAvailableAsync<IReadOnlyList<T>>(
            async connection =>
            {
                var results = (await queryAsync(connection).ConfigureAwait(false)).ToList();
                WebProviderDisplayNameMapper.Apply(results);
                return results;
            },
            unavailableValue).ConfigureAwait(false);
    }

    private SqliteConnection CreateReadConnection()
    {
        return this._connectionFactory.CreateReadConnection();
    }
}
