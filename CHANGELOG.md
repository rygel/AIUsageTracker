# Changelog

## [Unreleased]

### Fixed

- **Claude Code shows model-specific weekly limits such as Fable** - the usage endpoint reports these only as `weekly_scoped` entries in the `limits` array, which the provider ignored, so the Fable quota never appeared. Each entry now gets its own 7-day card with its reset time; models already reported through the older Sonnet and Opus fields are not duplicated.

## [2.4.8-beta.5] - 2026-12-21

### Fixed

- **Window position and size are restored on the monitor you left them on** - startup used `SystemParameters.WorkArea`, which is the primary monitor only, so a window saved on a secondary monitor was clamped onto the primary monitor every restart (and the clamped position overwrote the saved one). Placement now clamps only against the full virtual desktop, preserving saved coordinates on any connected monitor; saved `WindowWidth`/`WindowHeight` continue to be applied and saved on resize.

## [2.4.8-beta.4] - 2026-12-21

### Fixed

- **Monitor watchdog restored** - the 60-second Monitor health watchdog that restarts the Monitor when it is unreachable (and on resume from sleep, with exponential backoff up to 5 minutes when restart fails) is active again; it was removed in April. The Refresh button also starts a down Monitor before triggering a refresh instead of failing.
- **Monitor no longer crashes at startup when `preferences.json` is briefly locked** - startup concurrency now falls back to the default (6) and the initial preferences preload continues with defaults if the file is busy, instead of stopping the host with an unhandled `IOException`.
- **Startup mutex is released only by its owning thread** - shutdown no longer logs `Startup mutex ownership was lost before shutdown` / `Object synchronization method was called from an unsynchronized block of code`.

## [2.4.8-beta.3] - 2026-12-17

### Fixed

- **Rate-limited or failing cards keep showing only the last known usage and a small warning symbol** - a failed refresh used to put the long failure sentence ("Claude usage endpoint rate limited — showing last reading from 09:41…") on the card in place of the normal percentages. The card now keeps its normal usage text, reset times and progress bars, with a small ⚠ symbol marking the stale reading (hover for the failure details). The web dashboard shows the same symbol without the failure sentence. The composed failure description no longer repeats "rate limited" when the provider message already says it.

## [2.4.8-beta.2] - 2026-12-16

### Fixed

- **OpenCode Go uses its working usage endpoint and shows rolling, weekly and monthly limits** - the provider called `https://api.opencode.ai/v1/credits`, which answers HTTP 404 (`Not Found`) for every request, so the card showed "Request failed (404)" and the circuit breaker paused refreshes. It now calls `https://opencode.ai/zen/go/v1/usage` and shows the rolling (5-hour), weekly and monthly meters as flat OpenCode Go cards with reset times and "rate limited" notes. 401/403 responses now surface the API's message (expired key, missing Go subscription) instead of a generic status.

## [2.4.8-beta.1] - 2026-12-16

### Fixed

- **A rate-limited or failing endpoint no longer hides the last known usage** - when the newest refresh attempt fails but an earlier successful reading exists, provider cards keep showing those percentages with a small warning note ("rate limited - showing last reading from HH:mm") and the existing Stale badge, instead of replacing the values with the error text alone. The provider still reports unavailable (the failure stays visible in state, HTTP status, and reliability data); only the values are no longer buried. Applies to every provider in the Slim UI and the web dashboard; providers with no successful reading yet are unchanged.
- **Beta releases above 2.4.7 stable reach Beta channel installs** - 2.4.7 stable sorts higher than any 2.4.7-beta.N build, so the beta published as 2.4.7-beta.6 was never offered to a 2.4.7 stable install on the Beta channel. The beta line continues at 2.4.8-beta.1, which those installs detect (2.4.7 reads the GitHub Releases API for the Beta channel; newer betas read the appcast feed on develop).

## [2.4.7-beta.6] - 2026-12-16

### Fixed

- **A rate-limited or failing endpoint no longer hides the last known usage** - when the newest refresh attempt fails but an earlier successful reading exists, provider cards keep showing those percentages with a small warning note ("rate limited — showing last reading from HH:mm") and the existing Stale badge, instead of replacing the values with the error text alone. The provider still reports unavailable (the failure stays visible in state, HTTP status, and reliability data); only the values are no longer buried. Applies to every provider in the Slim UI and the web dashboard; providers with no successful reading yet are unchanged.

## [2.4.7-beta.5] - 2026-12-13

### Fixed

- **Beta updates use the Sparkle appcast** - the beta channel called the GitHub Releases API directly, while every beta release already carried an appcast feed that nothing read. Both channels now read an appcast; the beta feed is published to the `develop` branch because `releases/latest` only resolves to non-prerelease releases. Beta builds before this version keep updating through the API.
- **Release notes come from the changelog** - the GitHub release body is the version section of `CHANGELOG.md` instead of a generated list of pull requests.
- **A release no longer publishes a stale appcast for the other channel** - the publish job removes the other channel's feed files before uploading, so a stable release stops shipping an old beta feed.

## [2.4.7-beta.4] - 2026-12-11

### Fixed

- A locked preferences file is retried briefly. If it is still unreadable, startup stops with an error and preserves the file.
- Suppressed providers stay out of quota refreshes and cached cards in the desktop window.
- Claude quota refresh reads usage metadata without launching Claude Code or sending a model prompt.

## [2.4.7-beta.3] - 2026-09-11

### Fixed

- **Z.ai Coding Plan now shows real expiring reset cards** — the tracker reads the signed-in ZCode reset-card status separately from normal quota windows, then shows the available 5-hour and weekly card counts and every card expiry in the matching plan tooltip. Reset cards are read-only; the tracker never spends one.

## [2.4.7-beta.2] - 2026-09-11

### Fixed

- **Z.ai Coding Plan reset tooltips are explicit per window** — each 5-hour or weekly quota card now identifies its quota window, available quota, and reset expiry time in the tooltip.

## [2.4.7-beta.1] - 2026-09-10

### Fixed

- **Z.AI quota resets are detected per window** — the 5-hour and weekly Coding Plan quotas now retain independent history, so a weekly reset is recorded and notified correctly without being mixed with the 5-hour rolling window.

## [2.4.6-beta.2] - 2026-07-27

### Added

- **Z.AI provider surfaces the weekly GLM quota** — Z.AI's live API (since 2026-07-24) returns a third limit entry for a 1-week rolling `TOKENS_LIMIT` (`unit=6, number=1`) that the provider was previously silently dropping. The provider now classifies each `TOKENS_LIMIT` window by its `(unit, number)` pair and emits a separate card per window: a 5-hour rolling burst (`5h`) and a 1-week rolling weekly quota (`Weekly`). Each window card carries its own `WindowKind`, `PeriodDuration`, `CardId`, `GroupId`, and `NextResetTime`. The weekly card surfaces what's previously been hidden — your real weekly GLM quota (e.g. at 100% when the 5h window is fresh, the UI no longer falsely shows full quota available).
- **Z.AI provider uses `QuotaWindowDefinition` declarations** — `ZaiProvider.StaticDefinition` now declares the two `QuotaWindow` entries (5h + Weekly) so the rendering layer can drive card display from declaration rather than parsing the live response shape at runtime.

## [2.4.6-beta.1] - 2026-07-23

### Fixed

- **Z.AI provider stops "Temporarily paused" loop on inactive quota windows** — when the Z.AI API returns HTTP 200 with `{"code":200,"msg":"Operation successful","data":{},"success":true}` (no active 5-hour rolling window yet), the provider now surfaces a successful "Quota window inactive (5h rolling)" card instead of opening the circuit breaker after 15 empty-data failures.
- **Privacy mode no longer silently disables `raw_snapshots` writes** — the audit trail of provider response bodies is now stored continuously regardless of the UI privacy setting. Privacy mode is documented in `AGENTS.md` as UI-only (it redacts `AccountName` and `ConfigKey` for display, but never suppresses database recording). Previously, any user with `IsPrivacyMode=true` had a complete snapshot gap for the entire duration privacy mode was enabled (e.g. a 4-day gap with zero snapshots for any provider).

## [2.4.5-beta.5] - 2026-07-19

### Added

- **OpenAI reset-credit expiration dates in the usage tooltip** — hover over the OpenAI (Codex) usage card to see the number of available reset credits and the expiration of each credit. Expirations are ordered soonest-first and shown in local date and time with a relative countdown, so it is immediately clear which credits need to be used first.

### Fixed

- **Reset-credit dates no longer disappear before reaching the tooltip** — the OpenAI detail endpoint and SQLite history contained the expiration data, but typed history reconstruction omitted it. The monitor now preserves every expiration through collection, persistence, grouped API serialization, and UI rendering, including after refresh or restart.
- **Monitor startup failure regression test is deterministic** — removed the timed background file replacement race that could leave the suite waiting for 30 seconds.

### Changed

- **Removed redundant framework package references** — .NET framework assemblies now provide JSON, hosting, HTTP, and drawing APIs without duplicate direct package references.

## [2.4.5-beta.4] - 2026-07-19

### Changed
- **Updated the deterministic Windows screenshot baseline** — beta.4 includes the CI-approved reference image produced from the current interface; runtime behavior is otherwise unchanged from beta.3.

## [2.4.5-beta.3] - 2026-07-19

### Added
- **OpenAI reset-credit expiration dates are visible in the tooltip** — each available reset credit is fetched from OpenAI's reset-credit detail endpoint and displayed soonest-first with its local expiration date, time, and relative time remaining.

### Security
- **Updated the SQLite dependency chain** — `Microsoft.Data.Sqlite` is now `10.0.10`, with the native SQLite bundle pinned to `2.1.12` so the resolved package graph no longer includes the high-severity `CVE-2025-6965` advisory.

### Changed
- **Added a repository-local changed-file analyzer gate** — the checked-in pre-commit hook now rejects staged C# changes with formatting, style, or analyzer findings and runs the Release build plus core and Monitor tests.
- **Replaced stale analyzer cleanup handoffs** — current work packages provide exact warning inventories, non-overlapping agent scopes, and rule-promotion guidance for the post-release cleanup.

## [2.4.5-beta.2] - 2026-07-18

### Changed
- **v2.4.5-beta.1 was reissued under a fresh `v2.4.5-beta.1` tag pointing at clean `v2.4.4` stable code, then bumped to `v2.4.5-beta.2`.** Same content as `v2.4.4` stable. Intended to fix the broken initial `v2.4.5-beta.1` install (commit `f406bf82`) that implemented per-reset credit expirations on the Codex tooltip using speculative parsing. The Codex API at `chatgpt.com/backend-api/wham/usage` returns `rate_limit_reset_credits` as `{available_count, applicable_available_count}` only — it does **not** return per-reset expiration timestamps. Any per-reset expiration display in the tooltip would require inspecting a live API response, not inferring it.

## [2.4.5-beta.1] - 2026-07-18

### Removed
- **v2.4.5-beta.1 was originally published and immediately retracted.** The Codex API at `chatgpt.com/backend-api/wham/usage` returns `rate_limit_reset_credits` as `{available_count, applicable_available_count}` — it does **not** return per-reset expiration timestamps. The originally implemented per-reset expiration tooltip list was speculative parsing that did not match reality; the original binaries were never user-facing. This reissued `v2.4.5-beta.1` is an unmodified `v2.4.4` stable build intended as a clean upgrade target for users on the broken initial `v2.4.5-beta.1` install. If the Codex API ever adds per-reset expirations, the parsing shape must be determined by capturing a live response, not inferred.

## [2.4.4] - 2026-07-13

### Fixed
- **Codex tooltip shows "Reset credits available" again** — `GroupedUsageDisplayAdapter.Expand` only propagated `ResetCreditsAvailable` from a Burst window card. After the beta.6 simplification, codex now emits a single Rolling (weekly) window card for plans like "prolite" (no Burst sibling). The parent propagation now picks up `ResetCreditsAvailable` from whichever child card has it, regardless of `WindowKind`.

## [2.4.4-beta.3] - 2026-07-13

### Fixed
- **Codex tooltip shows "Reset credits available" again** — `GroupedUsageDisplayAdapter.Expand` only propagated `ResetCreditsAvailable` from a Burst window card. After the beta.6 simplification, codex now emits a single Rolling (weekly) window card for plans like "prolite" (no Burst sibling). The parent propagation now picks up `ResetCreditsAvailable` from whichever child card has it, regardless of `WindowKind`.

## [2.4.4-beta.2] - 2026-07-13

### Fixed
- **Codex tooltip shows "Reset credits available" again** — `CodexProvider.BuildUsageAsync` only assigned `ResetCreditsAvailable` to the primary card. After the beta.6 window-handling simplification, codex now only emits one card for plans like "prolite" (the unified weekly window, 604800s, no secondary). The single card that exists is the weekly one — and previously it never received `ResetCreditsAvailable` from the provider, so the tooltip line at `MainWindowRuntimeLogic.cs:376` silently skipped it. The root-level `rate_limit_reset_credits` value is now mirrored onto both primary and secondary cards.

## [2.4.4-beta.1] - 2026-07-13

### Fixed
- **Codex tooltip shows "Reset credits available" on weekly card again** — `CodexProvider.BuildUsageAsync` only assigned `ResetCreditsAvailable` to the primary card. When the burst fetch was stale or failing, the user only saw the fresh weekly card, which never had the field set, so the tooltip line at `MainWindowRuntimeLogic.cs:376-378` silently skipped it. The root-level `rate_limit_reset_credits` value is now mirrored onto the secondary card as well.

## [2.4.3] - 2026-07-13

### Fixed
- **Aggregate percentage now sums only cards from the latest refresh batch** — The projection service filters to only the most recent `FetchedAt` batch before summing, preventing stale cards from a previous plan format from distorting the provider-level aggregate.
- **OpenAI/Codex providers now detect window type from `limit_window_seconds`** — The API changed its response format for some plans (e.g. "prolite"). Window type is now read from `limit_window_seconds` dynamically, supporting both old dual-window (burst + weekly) and new unified weekly format.
- **Tooltip per-window lines for Codex/OpenAI dual-bar providers** — Widened type check to `QuotaProviderUsage` (common base class) so per-window lines appear for `ModelScopedProviderUsage` objects.
- **Tooltip pace calculation uses correct window values for dual-bar providers** — Pace target now uses rolling window values for all three terms instead of mixing burst and rolling windows.
- **Monitor no longer writes port: 0 to monitor.json on hibernate suspend/resume** — Port file is left untouched across hibernate cycles.
- **Publish workflow create-release works on workflow_dispatch** — Appcast and release jobs read version from `inputs.tag` when triggered manually.

### Changed
- **Group summary aggregates across all available quota entries** — `RequestsUsed`, `RequestsAvailable`, and `UsedPercent` on group summaries now reflect the sum of all quota entries, giving accurate totals for providers with multiple windows (e.g., burst + rolling).
- **Simplified CodexProvider window handling** — Removed separate code paths for unified vs dual-window detection. Primary window always produces one card; secondary window (when present) produces a second card.
- **`NormalizeUsage` now mutates in place** — No allocation per entry, no user-visible difference.

### Removed
- **Spark card from OpenAI Codex provider** — The erroneous `codex.spark` sub-model card is no longer generated. Existing history preserved.
- **Plan type from card descriptions** — Descriptions no longer include "| Plan: plus" suffix.
- **`CachedGroupedUsageProjectionService`** — Redundant in-memory cache removed. Database already caches data; projection is cheap.
- **`SettingsAdditionalProviderIds` provider discovery** — Settings now uses a flat set of `ProviderDefinition` entries. Sub-providers with separate API keys require their own definition.
- **`SelectPrimaryUsage` owner-matching fallback** — Groups use the most recent usage row directly.

## [2.4.2-beta.6] - 2026-07-06

### Fixed
- **Silent-zero bugs in OpenAI, Codex, ClaudeCode providers**: When API responses lack usage data (missing `rate_limit` windows, missing `used_percent`, null `FiveHour` quotas), providers now return error cards instead of showing 0%.
- **ZaiProvider merged quotas**: Z.AI's TOKENS_LIMIT (5h coding plan, 3% used) and TIME_LIMIT (monthly search/reader quota, 11% used) are now separate cards instead of being merged into one via `ApplyMcpAdjustment`.

## [2.4.2-beta.5] - 2026-07-05

### Fixed
- **Tooltip percentage respects Show Used toggle**: Quota provider tooltips show a single toggle-consistent percentage line (e.g., `"11% used"` or `"90% remaining"`) instead of the raw provider description which duplicated plan names and percentages.

## [2.4.2-beta.4] - 2026-07-05

### Fixed
- **Tooltip percentage respects Show Used toggle**: The tooltip now shows an additional toggle-consistent percentage line (`"45% used"` or `"55% remaining"`) for quota providers alongside the raw description, matching the card status text and progress bar.

## [2.4.2-beta.3] - 2026-07-04

### Fixed
- **Reset credits propagation to parent instead of child-digging**: The beta.2 fix added `ResolveResetCredits` — a helper that dug into `WindowCards` to find the burst card's value. This was the same bad pattern of parent-reaching-into-child we'd explicitly decided to eliminate. Proper fix: `GroupedUsageDisplayAdapter.Expand` now propagates `ResetCreditsAvailable` to the `WindowedProviderUsage` parent at construction time. The tooltip code uses the simple `usage.ResetCreditsAvailable` check like every other provider.

## [2.4.2-beta.2] - 2026-07-04

### Fixed
- **Reset credits tooltip rendering**: The `reset_credits_available` value was stored in the database and returned by the API but not shown in the card tooltip. For dual-bar providers (Codex), the value lives on the child burst card inside `WindowCards`, not on the parent `WindowedProviderUsage`. Added `ResolveResetCredits` helper that checks both the parent usage and the burst window card.

## [2.4.2-beta.1] - 2026-07-04

### Added
- **Codex reset credits in tooltip**: The Codex card tooltip now shows `rate_limit_reset_credits.available_count` — the number of manual rate-limit resets still available.
- **Codex reset credits in database**: `reset_credits_available` column added to `provider_history`. Every history row permanently records how many reset credits were available, letting users track when credits were consumed.

### Fixed
- **Auto-tag workflow**: Fixed `persist-credentials: false` that prevented the auto-tag-release workflow from pushing git tags. Future beta/stable releases will auto-tag correctly.

## [2.4.1-beta.1] - 2026-07-03

### Added
- **Landing page SEO**: Added `robots.txt`, `sitemap.xml`, FAQ structured data, and Organization structured data for search engine visibility and AI search indexing.
- **Landing page redesign**: Consolidated three bloated feature sections into a dense 3-column layout (Desktop GUI / Web Dashboard / CLI). Added "Support the Project" section with referral links. Reduced vertical spacing throughout.
- **Website link in README**: Added link to `aiusagetracker.outerstellar.net`.

### Changed
- **Provider statuses on landing page**: Groq, MiniMax (China), Gemini, Mistral moved to Beta. MiniMax (Intl), OpenAI (Codex) moved to Tested. Providers sorted by status (Tested, Beta, Planned).
- **Fixed provider count**: Corrected "18+" claim to "16" (the actual count) across all meta tags, JSON-LD, and page copy.
- **Fixed CLI name**: Removed fabricated "act" binary name from landing page.
- **Release links**: Download buttons now point to `/releases/latest` for stable releases.

### Fixed
- **Codex reset time accuracy**: The Codex provider now uses the absolute `reset_at` epoch timestamp from the API instead of computing `now + reset_after_seconds`, which drifted by network latency (~18s). Falls back to relative when `reset_at` is absent.
- **Semgrep CI**: Replaced stale `semgrep-action@v1` Docker image with direct `pip install semgrep` to fix `ValueError: invalid rule severity value: MEDIUM` crash.

## [2.4.0] - 2026-07-01

### Added
- **Anthropic Usage/Cost provider**: New provider tracking spending via Anthropic admin API (cost_report + usage_report endpoints). Uses `x-api-key` header auth. Emits daily-cost and daily-tokens cards.
- **Groq provider**: New provider tracking rate-limit headers (daily requests + per-minute tokens) via `GROQ_API_KEY`.
- **Spending summary on Web dashboard**: Homepage now shows total spent, budget remaining, and per-provider breakdown for currency-based providers.
- **CSV export**: Export button on History page downloads 90 days of usage data in RFC 4180 CSV format.
- **Analytics page**: Web dashboard `/analytics` page with per-model breakdown, latency trends, HTTP status history, and provider details JSON panel.
- **Landing page**: Public landing page at `aiusagetracker.outerstellar.net` with provider list, feature overview, screenshots, and download links.
- **Rate-limit header parsing**: Shared `TryGetHeaderDouble` method on `ProviderBase` for extracting rate-limit headers.

### Changed
- **ProviderMetadataCatalog moved to Core**: The catalog now lives in `AIUsageTracker.Core.Providers` instead of Infrastructure. Composition roots pass the Infrastructure assembly to `Initialize()` for provider discovery.
- **Rendering architecture cleanup**: Removed card type filtering (`.OfType<T>()`) from rendering pipeline. Labels come exclusively from `QuotaWindowDefinition.DualBarLabel`. Deleted `LegacyParentCardBuilder`.
- **Hibernate data preservation**: After resuming from sleep/hibernate, the UI keeps showing stale data instead of wiping to zero. All-unavailable guard prevents overwriting good data with reconnecting-state data.

### Fixed
- **Migration data loss (CRITICAL)**: `ConvertTimestampsToEpochIfNeeded` recreated `provider_history` with a hardcoded column list that omitted 6 card columns. Fixed by reading column names dynamically from `PRAGMA table_info`.
- **OpenAI (Codex) dual bars missing (CRITICAL)**: Rendering code filtered `.OfType<WindowedProviderUsage>()` which silently discarded `ModelScopedProviderUsage` cards. Fixed by filtering on `QuotaProviderUsage` base type.
- **Auth fallback contract**: `anthropic-usage` provider declared `ANTHROPIC_ADMIN_API_KEY` as discovery environment variable to satisfy provider metadata catalog contract test.

## [2.3.7-beta.1] - 2026-06-26

### Added
- **Groq provider**: New provider tracking rate-limit headers (daily requests + per-minute tokens) via `GROQ_API_KEY`. Falls back to status-only card when headers absent.
- **CSV export**: Export button on History page downloads 90 days of usage data in RFC 4180 CSV format.
- **Tray tooltip**: System tray now shows active provider count and average remaining percentage.
- **Analytics page**: Web dashboard `/analytics` page with per-model breakdown, latency trends, HTTP status history, and provider details JSON panel (Chart.js).
- **Provider API research**: Findings doc documenting Gemini (already implemented), Anthropic (admin key barrier), and Groq (implemented) API capabilities.

### Changed
- **ProviderMetadataCatalog inversion**: Added `Initialize(Assembly)` static method with zero-providers guard. Prerequisite for Core migration. Backward-compatible fallback.
- **IUsageAnalyticsService collapsed**: Interface removed; concrete `UsageAnalyticsService` used directly (redundant with Core.Services move on develop).

## [2.3.6-beta.15] - 2026-06-26

### Changed
- **Removed card filtering from rendering pipeline**: `GroupedUsageDisplayAdapter` no longer filters `ProviderDetails` by type (`.OfType<T>()`) or `WindowKind`. All cards pass straight through as WindowCards.
- **Labels from canonical definition**: Dual bar labels now come exclusively from `QuotaWindowDefinition.DualBarLabel`. Removed all hardcoded fallbacks (`?? "Burst"`, `?? "Rolling"`, `?? false`).
- **Deleted `LegacyParentCardBuilder`**: Inlined into `GroupedUsageDisplayAdapter`. No adapter class with fallback logic.
- **Architecture rules**: Added "Rendering Architecture: Definition Controls Everything" rule to AGENTS.md and source file comments. The Monitor sends raw data; `ProviderDefinition` is the single source of truth for all rendering decisions.

## [2.3.6-beta.14] - 2026-06-26

### Fixed
- **OpenAI (Codex) dual bars missing (CRITICAL)**: Codex provider returns `ModelScopedProviderUsage` cards for its burst and rolling windows, but the rendering code filtered `.OfType<WindowedProviderUsage>()` in three places — silently discarding the cards because the two types are siblings under `QuotaProviderUsage`, not parent-child. Fixed by filtering on `QuotaProviderUsage` (the common base) so both card types are included.
- Updated test to use `ModelScopedProviderUsage` (matching what Codex actually returns) and assert dual bar data is built correctly.

## [2.3.6-beta.13] - 2026-06-26

### Fixed
- **Migration data loss (CRITICAL)**: `ConvertTimestampsToEpochIfNeeded` recreated `provider_history` with a hardcoded column list that omitted 6 card columns (`card_id`, `group_id`, `window_kind`, `model_name`, `name`, `card_type`). All historical card classification data was silently wiped, causing OpenAI dual bars to disappear. Fixed by reading column names dynamically from `PRAGMA table_info` so the INSERT can never miss a column. Post-migration assertion verifies no columns were lost and throws if they were.

### Added
- **Strict migration test**: New test proves that a source table with an unknown column causes the migration to throw instead of silently dropping data.
- **Data preservation test**: New test inserts card data before migration and verifies it survives.
- **AGENTS.md rule**: Mandatory rule requiring every table-recreation migration to have a data-preservation test, and all columns must appear in both the CREATE TABLE and INSERT SELECT.

## [2.3.6-beta.12] - 2026-06-26

### Fixed
- **Settings wipe on update (CRITICAL)**: Merge commit `8eb7c163` silently dropped `[JsonConverter(typeof(JsonStringEnumConverter<UpdateChannel>))]` from `AppPreferences.cs`. Users whose `preferences.json` had `"UpdateChannel": "Beta"` (string) hit a `JsonException` on startup, causing `PreferencesStore.LoadAsync()` to return `new AppPreferences()` — wiping EVERY setting (theme, fonts, thresholds, window position, notifications, hidden providers, everything). Fixed by restoring the converter on `UpdateChannel` and `AppTheme`, and hardening `AppPreferences.Deserialize` to retry with lenient options before falling back to defaults.
- **Force-save before installer launch**: `UpdateInstallerHelper` now force-saves preferences before launching the installer (which runs `taskkill /F`), preventing loss of unsaved settings changes.

### Added
- **Regression tests**: 15 tests covering string/numeric enum deserialization, blast-radius protection (one corrupt property must not wipe all preferences), mixed-format round-trips, and cross-format upgrade scenarios.
- **AGENTS.md rule**: Mandatory `[JsonStringEnumConverter]` on all enum properties and mandatory tests for string/numeric/corrupt-property scenarios.

## [2.3.6-beta.11] - 2026-06-25

### Fixed
- **Timestamp conversion dropping newer columns**: `ConvertTimestampsToEpochIfNeeded` recreated `provider_history` but only preserved a subset of columns, silently wiping `card_id`, `group_id`, `window_kind`, `model_name`, `name`, and `card_type` on databases with TEXT `fetched_at`. Fixed by reordering: conversion runs first, then all `EnsureColumn` calls add columns the conversion doesn't preserve.
- **Migration test coverage**: Added assertions for all `provider_history` columns plus a direct `card_type` query test. Added project rule to AGENTS.md requiring test assertions for every `EnsureColumn` addition.

### Fixed
- **Timestamp conversion dropping newer columns**: `ConvertTimestampsToEpochIfNeeded` recreated `provider_history` but only preserved a subset of columns, silently wiping `card_id`, `group_id`, `window_kind`, `model_name`, `name`, and `card_type` on databases with TEXT `fetched_at`. Fixed by reordering: conversion runs first, then all `EnsureColumn` calls add columns the conversion doesn't preserve.
- **Migration test coverage**: Added assertions for all `provider_history` columns plus a direct `card_type` query test. Added project rule to AGENTS.md requiring test assertions for every `EnsureColumn` addition.

## [2.3.6-beta.10] - 2026-06-25

### Fixed
- **card_type column missing on pre-Evolve databases**: The V14 migration only ran through Evolve, which is skipped for databases that predate the migration system. Added `EnsureColumn` call to the compatibility bootstrap so existing databases get the column. This fixes the HTTP 500 crash on every `/api/usage/grouped` request.
- **Startup delay**: Reduced Monitor crash-detection wait from 3s to 500ms.

## [2.3.6-beta.9] - 2026-06-25

### Added
- **ProviderUsage subtype hierarchy**: Sealed subtypes (`QuotaProviderUsage`, `WindowedProviderUsage`, `ModelScopedProviderUsage`, `StatusProviderUsage`) with compile-time safety and polymorphic JSON serialization via `[JsonDerivedType]` discriminators.
- **Database migration V14**: Added `card_type` discriminator column to `provider_history` for subtype reconstruction on read.
- **Web UI**: Spending summary, sparklines, and terminal title.
- **Architecture guardrail tests**: 8 tests enforcing ProviderUsage hierarchy invariants.

### Fixed
- **Issue #647**: Installer installed .NET 8 runtimes instead of .NET 10 — Monitor crashed silently on machines without ASP.NET Core Runtime.
- **DB read path**: ProviderUsage subtypes now correctly reconstructed from `card_type` discriminator on every `QueryAsync` call.
- **Processing pipeline**: `StatusProviderUsage` no longer converted to `QuotaProviderUsage` with zeros during normalization.
- **Monitor launcher**: Detects immediate process exit (missing runtime) and logs a diagnostic message.
- **Update notification**: Preserved after hibernation network failure.

### Changed
- **16 providers migrated** to emit concrete `ProviderUsage` subtypes instead of setting `CardType` on the base class.
- **Stale `net8.0` paths** updated to `net10.0` in MonitorLauncher and BrowserService.

## [2.3.6-beta.8] - 2026-06-12

### Tests
- **Regression test**: LoadAsync must never throw when the preferences file is locked during update restart. This is the exact scenario that caused the preferences reset bug.

## [2.3.6-beta.7] - 2026-06-12

### Fixed
- **Preferences no longer reset after update**: `PreferencesStore.LoadAsync` re-threw when the file was locked during update restart (introduced by commit d9036e5d's backup mechanism). App.xaml.cs caught the throw and created defaults that overwrote real user settings. LoadAsync now catches and returns defaults without throwing.

### Cleaned
- **Removed backup mechanism from AtomicFileWriter**: Dropped unused `backupPath` parameter from `WriteAllTextAtomicAsync` and `ReplaceFile`. The backup logic was the root cause of the preferences reset regression.

### Tests
- **Regression tests**: LoadAsync never throws for any file state, LoadAsync is read-only, no `.bak` files created, all 50+ preference fields survive save/load round-trip.

## [2.3.6-beta.6] - 2026-06-12

### Fixed
- **ParseAppVersion `-develop` suffix**: `int.TryParse` failed on pre-release numbers like `"5-develop"`, defaulting `preRelease` to 0 and breaking version comparison. Now strips non-numeric suffixes before parsing.

### Changed
- **MonitorClient namespace split**: Process/HTTP types (`MonitorLauncher`, `MonitorLauncherProcessController`, `MonitorLifecycleService`, `MonitorService`) moved from `Core.MonitorClient` to `Infrastructure.MonitorClient`. DTO/snapshot types remain in Core.
- **Collapsed unnecessary interfaces**: Removed `IPreferencesStore`, `IUsageAnalyticsService`, and `IMonitorLauncher` — single-implementation interfaces with no test mocking. Consumers now use concrete types directly.
- **Deleted dead scaffolded types**: Removed `PercentageValueSemantic`, `BudgetPolicy`, and `ProviderResponseException` — 59 lines of unused code.

## v2.3.6-beta.6-develop — 2026-06-12

- 5ebfacfb release: v2.3.6-beta.6 (cycle 19) (#645)
- a901763a chore: update 1 screenshot baseline(s) from CI (windows-2025) [skip ci]
- a0fd59a2 Cycle 19: Carry-Forward Clearance (#644)

## v2.3.6-beta.5-develop — 2026-06-12

- 9d9f2132 release: v2.3.6-beta.5 (#643)
- 1724f3a8 refactor: cycle 18 Infrastructure - remove dead dependency and constructor (#638)
- 5bc91986 refactor: remove 21 code-restating comments across UI files (#642)
- 2e5bb568 refactor: cycle 18 UI - remove dead dependencies and dead code (#637)
- 6d364121 refactor: deduplicate architecture normalization, replace fake generic ParseValue (#641)
- d9ba8b93 refactor: lean cleanup batch 3 - merge connection methods, simplify dispose, clean temp files (#640)
- 0107ce47 refactor: lean cleanup batch 2 - remove dead code and simplify patterns (#639)

## [2.3.6-beta.5] - 2026-06-12

### Changed
- **Lean code sweep (cycle 18)**: Removed ~300 lines of dead code, redundant wrappers, and restating comments across all projects. Merged duplicate connection methods, replaced fake generic parsing, simplified dispose patterns, and removed unused NuGet references (System.Drawing.Common from Infrastructure, System.Reactive from UI.Slim/Tests, System.Net.Http.Json from UI.Slim).

## [2.3.6-beta.4] - 2026-06-11

### Added
- **Web Analytics page** (`/analytics`): new page with 4 analytics sections — Model Usage Breakdown (per-model distribution table), Latency Trend Chart (response_latency_ms over time), HTTP Status History (2xx vs 4xx/5xx over time), and Provider Details Panel (pretty-printed details_json from latest snapshots).
- **Test Connection button**: Settings UI now has a Test button that calls `POST /api/providers/{providerId}/test` to verify API key connectivity.
- **Descriptive error states**: `ProviderBase` auto-attaches `HttpFailureContext` in all error paths; UI reads `FailureContext.Classification` for actionable messages (rate-limited, auth-failed, unreachable, etc.).
- **Provider health indicators**: `FetchedAt` relative time badge on provider cards showing data freshness.
- **Minimax API provider**: new provider with credit-based quota windows.

### Changed
- **Migrated to .NET 10**: all projects now target `net10.0`. CI/CD workflows, PowerShell scripts, and `global.json` updated for SDK 10.0.300.
- **Fixed `IsNewerVersion` for `-develop` suffix**: `ParseAppVersion` now strips non-numeric suffix from beta number before parsing.
- **Added `/api/providers/{providerId}/test` to OpenAPI contract**: pre-existing endpoint gap.

## [2.3.6-beta.1] - 2026-06-06

### Fixed
- **Minimax always shows two bars**: The Minimax provider had conditional fallback logic that skipped the burst (5h) card when `remaining_percent` was 0 (exhausted quota). Now always returns both 5h and Weekly cards using `remaining_percent` directly. No conditionals, no fallbacks.

### Changed
- **Minimax test fixtures**: Rewritten to match real API response format (`remaining_percent` fields). Added test using sanitized live API response snapshot.

## [2.3.5] - 2026-06-03

### Added
- **System (Auto) theme**: new theme option that automatically matches the Windows dark/light mode setting and switches in real-time when the OS theme changes. Available in both Slim UI (registry-based detection) and Web UI (matchMedia-based detection).

### Fixed
- **Minimax Token Plan response format**: Handle new API response where `current_interval_total_count` is always 0 and actual usage is in `current_interval_remaining_percent`. Model name changed from "Text Generation" to "general".
- **Minimax provider migrated to new API endpoint**: Minimax removed their `/v1/user/usage` endpoint (returns 404). Migrated to the new `/v1/token_plan/remains` credit-based endpoint. The `minimax`, `minimax-io`, and `minimax-global` provider IDs now produce burst + weekly window cards aligned with Minimax's credit-based quota windows (5h rolling + weekly).
- **Unavailable providers no longer glitch to zero**: flat/model cards now preserve the provider's unavailable state and description instead of falling back to synthetic `0% used` or `100% remaining` text.
- **Unavailable cards no longer leak derived quota details**: custom card slots, dual-bar status rendering, and tooltips now suppress percent, pace, budget, and reset details when the provider is not actually available.
- **Status-only providers keep descriptive status text**: status-only cards such as connection/auth status rows now preserve messages like `Connected` instead of falling through to quota percentage formatting.
- **Gitleaks baseline regenerated**: Fixed stale line numbers causing false positives on CI.
- **Update failure triage**: Improved diagnostics with stage-specific context and native error codes.

### Changed
- **ProviderBase template method**: Added `FetchJsonAsync<T>` for common HTTP send/status/deserialize pattern. Migrated DeepSeek, Kimi, and Xiaomi providers.
- **ProviderRefreshService refactored**: Grouped 14 constructor dependencies into `ProviderRefreshDependencies` record (14 → 6 params).
- **ProviderMetadataCatalog**: Uses reflection to discover provider definitions instead of hardcoded list.
- **Updater diagnostics**: Added correlation attempt ID, installer artifact diagnostics (path/size/SHA-256), and persisted last-attempt summary for post-failure triage.
- **opencode.json untracked**: Moved to `.gitignore` — local config with per-user secrets.
- **Bumped Meziantou.Analyzer** from 3.0.58 to 3.0.70.
## [2.3.4-beta.35] - 2026-05-03

### Changed
- **Updater diagnostics correlation**: each update attempt now carries a stable attempt ID through download, verification, and installer launch logs so support can tie UI failures to backend diagnostics quickly.
- **Installer artifact diagnostics**: successful downloads now log installer path, file size, and SHA-256 hash before launch for faster integrity checks during support incidents.
- **Persisted last-attempt summary**: Slim UI now writes a stable update-last-attempt.json diagnostics file with version, URL, attempt ID, result, failure reason, installer path/hash, and UTC timestamp.

### Fixed
- **Update failure triage gap**: update failures now report stage-specific context (download vs file prep vs launch, including Win32 native error codes) directly in diagnostics and user-facing failure reasons.
## [2.3.4] - 2026-04-26

### Added
- **Copilot monthly quota model**: GitHub Copilot now reports a monthly quota window and no longer renders the previous weekly/burst split.
- **MiniMax Coding Plan provider**: new `minimax-coding` provider for the MiniMax API plan tier.
- **Auth source panel shows exact config file**: each provider card in Settings now displays the exact file path that the key was discovered from (e.g. Roo Code `secrets.json`, OpenCode `auth.json`), with **Open** and **Edit** buttons to open the file or its folder directly. Removal instructions are shown alongside the source path.
- **Key lifecycle documentation**: user manual section 7 now covers key states, where to rotate keys in upstream sources (env vars, Roo Code, Kilo Code, OpenCode), and the note that removing a key here does not remove it from its upstream source.

### Fixed
- **Always-on-top leaking when disabled**: window no longer stays topmost after unchecking "Always On Top". Root cause was hardcoded `Topmost="True"` in XAML and asymmetric Win32 flag management.
- **Copilot raw snapshot**: stored quota API response instead of profile response.
- **OpenRouter card: dollar sign prefixed and "Credits" removed from card name**: currency amounts now display as `$7.50 remaining` instead of `7.50$ remaining`, and the card name is `Openrouter` instead of `Openrouter Credits`.
- **MiniMax coding plan model resolution**: coding-plan window cards now prefer the explicit text-generation model over the search model, and the owner grouping keeps token and coding plans separate.
- **Tooltip reset details**: burst and weekly limit reset times are now shown in tooltips when present, respecting the relative reset time setting.
- **Privacy and settings persistence hardening**: preferences/config writes now use atomic write semantics with retry behavior, and preferences loading can recover from backup when the primary file is unreadable.
- **Secret Scanning false positives on push**: Gitleaks push-mode baseline scan is now deterministic by removing `--redact` from the baseline-path execution path.
- **Unconfigured StandardApiKey provider cards no longer appear in main window**: root-cause fix across three layers — (1) `ProviderRefreshConfigSelector` never polls a StandardApiKey provider without a key, so no Missing-state rows are written; (2) `GetLatestHistoryAsync` filters history by configured provider IDs at the SQL level; (3) the compensating UI-layer filter has been removed. Session/external auth providers (GitHub Copilot, Codex) are unaffected.
- **MiniMax International not hidden by unconfigured China sibling**: the old canonical-ID filter incorrectly excluded `minimax-io` (International) when `minimax` (China) had no key. Now filtered at the provider ID level before grouping.
- **Show Used preference no longer resets on window close**: async-void `Closing` handler race condition and stale toggle reads caused the preference to silently revert on every close.
- **Privacy toggle works in Settings and Info dialogs**: `SettingsWindow` and `InfoDialog` now store the privacy-change event handler in a field, preventing the GC from collecting the weak-referenced delegate and silently breaking the toggle.
- **Snapshot cache invalidated on config save**: monitor now immediately invalidates the grouped usage cache after any config save or removal, preventing stale ETag responses to the UI.
- **Provider key deletion only suppresses after confirmed monitor deletion**: `SuppressedProviderIds` is updated only after the monitor HTTP call succeeds, not speculatively.
- **Preferences cache invalidated in `RemoveConfigAsync`**: stale in-memory configs no longer linger after key removal.
- **Deleted API key no longer reappears after restart**: `SuppressedProviderIds` is now persisted to disk after key deletion.
- **CLI `set-key` accepts key via stdin**: running `act set-key <provider-id>` without a key argument now prompts securely via stdin.
- **CORS restricted to required methods and headers**: Monitor's CORS policy now uses specific methods and headers instead of `AllowAnyMethod`/`AllowAnyHeader`.
- **ConfigService rejects unknown provider IDs**: `SaveConfigAsync` now validates the provider ID against `ProviderMetadataCatalog` and throws `ArgumentException` for unknown IDs.

### Changed
- **Consolidated auto-start settings**: removed redundant "Start Monitor with Windows" checkbox (Monitor always auto-starts with the UI). Single "Start with Windows" checkbox controls startup behavior.
- **Removed Monitor startup task from installer**: the installer no longer offers a separate Monitor startup option.
- **Provider ID alignment refactor**: removed config canonicalization layer, aligned provider IDs consistently, and removed dead provider normalization API and tests.
- **Display-name resolution centralized**: provider naming resolves through a single catalog path across UI and web surfaces.
- **Xiaomi and OpenRouter hidden from Settings when unconfigured**: providers without keys configured are no longer shown as empty slots in the Settings Providers tab.
- **Minimax display names standardized**: provider card labels updated for consistency across MiniMax variants.
- **Fire-and-forget exceptions logged**: unhandled exceptions from `CheckForUpdatesAsync` are now captured and logged.
- **SonarQube quality fixes**: resolved all medium and INFO severity issues.

## [2.3.3] - 2026-03-22

### Performance
- **Redundant polling fetch removed**: the 1-second delay + second `GetUsageForDisplayAsync` call in the UI polling tick has been removed. The next normal poll cycle handles the follow-up, eliminating unnecessary latency.

## [2.3.4-beta.28] - 2026-04-06

### Added
- **Subscription expiration notifications**: providers can now report an `Expired` state when a subscription or plan has lapsed. The provider card displays an orange "Expired" badge with a warning-tone status line. A system tray notification fires when expiration is detected (controlled by the new `NotifyOnSubscriptionExpired` preference, enabled by default). SyntheticProvider uses the new state when the API returns an empty response indicating no active subscription.

## [2.3.4-beta.27] - 2026-04-05

### Fixed
- **Deleted provider card no longer persists in main window**: clearing a StandardApiKey provider's API key (e.g. Synthetic) now hides the card from the main window immediately. Missing-state cards for StandardApiKey providers are filtered by `PrepareForMainWindow`. Session/external auth providers (GitHub Copilot, Codex) still show their authentication status.
- **ETag cache invalidated after config changes**: `MonitorService.InvalidateGroupedUsageCache()` is called after saving or removing provider configs in settings, so the main window fetches fresh data instead of stale 304 responses.
- **Preferences survive concurrent file access**: `PreferencesStore.LoadAsync` uses `FileShare.ReadWrite` so reads succeed when the Monitor holds the file open. Errors are surfaced via MessageBox instead of silently falling back to defaults — fixes "Show Used" resetting after recompilation.
- **kill-all.ps1 matches compiled process name**: added `AIUsageTracker` to the target list (previously only matched `AIUsageTracker.UI.Slim`).

### Changed
- **`.editorconfig` prefix typo fixed**: all `dot_diagnostic.*` entries corrected to `dotnet_diagnostic.*`. ~40 analyzer rules were silently disabled since the file was created. Six rules are now enforced at error/warning with zero violations:
  - **CA1031** (warning): 170 generic `catch (Exception)` blocks narrowed to specific types across Core, Infrastructure, Monitor, and UI.Slim. Unexpected exceptions now propagate.
  - **CA1062** (error): 67 null parameter guards added across all projects.
  - **CA1307** (error): 48 explicit `StringComparison.Ordinal` additions.
  - **CA2016** (error): 23 `CancellationToken` forwarding fixes in provider HTTP calls.
  - **CA2254** (error): 9 structured logging template fixes.
  - **VSTHRD111** (warning): 89 explicit `.ConfigureAwait(true)` in UI code, `.ConfigureAwait(false)` verified in all library code.
- **Architecture guardrail tests**: `ConfigureAwaitGuardrailTests` now enforces both directions — UI code cannot use `ConfigureAwait(false)`, library code cannot use `ConfigureAwait(true)`.
- **CLAUDE.md added**: documents build workflow (`scripts/kill-all.ps1`), architecture, data flow, settings modes, and lists analyzer rules that must never be weakened.
- **ADR-005 and ADR-006 added**: document the main window card filtering decision and the kill-all.ps1 fix.

## [2.3.4-beta.26] - 2026-04-04

### Added
- **OpenCode Go credits provider**: new HTTP-based provider querying `api.opencode.ai/v1/credits` showing credit usage as a quota bar. Auto-discovers key from opencode `auth.json`. Silently hides when the credits API is not available for the account (detected via `Content-Type` header).

### Fixed
- **Auth scan no longer creates ghost provider configs**: `ScanForKeysAsync` persisted empty skeleton entries (e.g. DeepSeek, Antigravity) for every known provider even without keys. Now only providers with actual credentials are saved.
- **OpenCode CLI discovery picks correct binary on Windows**: `where opencode` returns the extensionless bash shim first; now prefers `.cmd`/`.exe` variant.
- **Settings update check has Download & Install button**: previously showed "New version available" with no way to act. Now confirms, downloads with progress, and restarts.
- **Update channel no longer silently resets to Stable**: DI singleton used default channel before preferences loaded.
- **Privacy toggle works in Settings and Info dialogs**: same WeakReference GC bug as MainWindow, now fixed with stored delegate field.

### Changed
- **OpenCode Zen renamed to OpenCode**: CLI provider now displays as "OpenCode". HTTP provider displays as "OpenCode Go".
- **Zero actionable linter warnings**: fixed all MA, CA, IDE, and SA warnings across the solution.

## [2.3.4-beta.21] - 2026-04-02

### Added
- **Codex and Spark now show as dual-bar cards**: `codex` and `codex.spark` are standalone canonical providers, each rendering a compact dual-bar (5h burst + weekly rolling) that matches the Claude Code layout. The old flat four-card layout (burst + weekly × 2) is replaced by two independent dual-bar cards — one per provider.
- **ETag caching for grouped usage endpoint**: the Monitor API `/usage/grouped` endpoint now emits `ETag` + `Cache-Control: private, max-age=5` response headers. Clients that send `If-None-Match` receive `304 Not Modified` when the usage data has not changed, eliminating redundant payload transfer on every polling cycle. `MonitorService` in the client library handles `304` transparently and returns the previous snapshot from an in-process cache.
- **`CoReportedProviderIds` on provider definitions**: `ProviderDefinition.CoReportedProviderIds` declares additional provider IDs whose usage rows a parent provider co-emits. `ProviderMetadataCatalog.ExpandAcceptedUsageProviderIds` expands any active provider set with its co-reported IDs, so Spark cards pass the authority filter whenever Codex is active without requiring a shared family prefix.

### Changed
- **Codex/Spark card labels shortened**: quota-window card names changed from `"Codex 5-hour quota"` / `"Codex weekly quota"` / `"Spark 5-hour quota"` / `"Spark weekly quota"` to compact `"5h"` / `"Weekly"` labels — consistent with the dual-bar label style used by other window-based providers.

### Fixed
- **Polling no longer fires concurrently**: a new `_isPollingInProgress` flag in `MainWindow.Polling` prevents a second poll cycle from starting while the first is still in flight, avoiding race conditions during slow Monitor responses.

## [2.3.4-beta.20] - 2026-04-01

### Fixed
- **Clearing an API key now removes the provider**: wiping the API key text box and saving previously had no visible effect — the empty config was persisted and the provider card remained. The settings window now calls `RemoveConfigAsync` for standard API key providers with an empty key and immediately removes the card from the panel.

## [2.3.4-beta.19] - 2026-04-01

### Added
- **HTTP failure classification model**: structured `HttpFailureClassification` enum and `HttpFailureContext` record provide a shared vocabulary for HTTP/network failure types across all providers (`Authentication`, `Authorization`, `RateLimit`, `Network`, `Timeout`, `Server`, `Client`, `Deserialization`).
- **Centralized HTTP failure mapper**: `HttpFailureMapper` is the single source of truth for classifying HTTP responses and exceptions — used by `HttpRequestBuilderExtensions` and providers.
- **Classification-aware circuit-breaker backoff**: rate-limited providers now use the server-supplied `Retry-After` delay instead of blind exponential backoff. Rate limits without `Retry-After` use flat base backoff (1 min) rather than escalating exponential growth.
- **Operator diagnostics for open circuits**: `ProviderRefreshDiagnostic.LastFailureClassification` and `RefreshTelemetrySnapshot.OpenCircuitsByClassification` expose why circuits are open (auth failure, rate limit, server error, network issue).
- **Provider contract formalized**: `IProviderService.GetUsageAsync` documents the no-throw contract and optional `FailureContext` attachment convention; `DeepSeekProvider` and `GeminiProvider` are pilot adopters.

## [2.3.4-beta.18] - 2026-03-30

### Changed
- **Test release**: verifies beta.17's in-app update fix (FileStream lock + no UAC) works end-to-end.

## [2.3.4-beta.17] - 2026-03-30

### Fixed
- **Installer download failed with file lock on move**: `DownloadInstallerAsync` used `using var` (declaration-scoped) for the `FileStream`, keeping the file handle open until end-of-method. `File.Move` then failed with an `IOException` because the `.partial` file was still locked. Switched to block-scoped `using` so the stream is disposed before the move.

### Added
- **Download-then-move regression test**: end-to-end test downloads a real appcast XML to a `.partial` temp file using the same `FileStream` block pattern, then moves it to the final path. Catches the exact bug: if someone reverts to `using var`, the file lock causes the move to fail.

## [2.3.4-beta.16] - 2026-03-30

### Changed
- **Test release**: no code changes — verifies that beta.15's in-app update (without UAC elevation) can download and install beta.16 successfully.

## [2.3.4-beta.15] - 2026-03-30

### Fixed
- **Update download failed silently — installer used unnecessary UAC elevation**: `Verb = "runas"` forced a UAC prompt even though the Inno Setup installer uses `PrivilegesRequired=lowest`. The UAC prompt was hidden behind the topmost main window, causing the install to fail silently. Removed the `runas` verb.
- **Changelog and download progress windows hidden behind main window**: both now inherit `Topmost` from the main window.
- **Update failure reason was invisible**: `DownloadAndInstallUpdateAsync` now returns `UpdateInstallResult` with a specific failure reason (HTTP status, timeout, file I/O, UAC rejection) shown in both the error dialog and the diagnostic log.

## [2.3.4-beta.14] - 2026-03-30

### Fixed
- **Codex and Spark are now independent providers**: removed the parent-child hierarchy that caused endless layout bugs. "OpenAI (Codex)" and "OpenAI (GPT-5.3 Codex Spark)" are now two standalone providers, each with their own burst+rolling dual bars.
- **Spark card shows both 5-hour and weekly bars**: Spark previously collapsed its burst and rolling windows into a single card. Now emits separate burst+rolling usages so the dual-bar toggle works consistently.
- **Settings not persisted when closing window**: checkbox events during initialization overwrote preferences with defaults; closing via X button killed the auto-save timer before it fired.

### Added
- **Card catalog screenshot generator**: 16 screenshots showing every card setting permutation (presets, compact mode, background bar, dual bars, pace adjustment, show used, reset time, badge slots) with auto-generated markdown documentation. Run via `--card-catalog` or `scripts/generate_card_catalog.ps1`.

## [2.3.4-beta.13] - 2026-03-30

### Fixed
- **Update errors were invisible**: `ILogger` output from the update checker had no file sink in the UI app — download/install failures vanished silently. Added `[UPDATE]` diagnostic log entries at every decision point and the download URL is now shown in the error dialog.

### Added
- **End-to-end update pipeline tests**: 19 integration tests against the live GitHub Releases API and CDN verify the full update flow — beta update check, download URLs for all architectures return HTTP 200, release assets exist with non-zero sizes, appcast files are valid XML with correct versions and lengths, stable appcast URLs resolve, and the GitHub API contract hasn't changed.

## [2.3.4-beta.12] - 2026-03-30

### Fixed
- **OpenAI Codex showed dual-bar layout instead of 3 flat cards**: `BuildModels()` filtered flat model cards by `WindowKind == None`, but Codex uses `Burst`/`Rolling`/`ModelSpecific` — all cards fell through to `LegacyParentCardBuilder` which assembled a dual-bar. `FamilyMode.FlatWindowCards` is now checked first as an early return, projecting all cards as flat models regardless of `WindowKind`.
- **Beta appcast files committed with missing enclosure length**: the `appcast_beta*.xml` files had placeholder content instead of real release items with installer sizes. All 4 beta appcast files now contain the actual 2.3.4-beta.11 release data with correct byte counts.
- **Settings window silently reverted main window preference changes**: toggling "Show Used" on the main window and then changing "Pace-aware colours" in the already-open settings window overwrote "Show Used". The settings window was loading a separate `AppPreferences` from disk instead of using the shared in-memory instance.

### Added
- **End-to-end appcast regression tests**: `AppcastXmlConsistencyTests` validates all 8 committed appcast files on every test run — non-zero installer length for beta feeds, URL/version/architecture consistency, default feed identical to x64, and Sparkle attribute correctness. `UpdateChannelConfigurationEndToEndTests` verifies `generate-appcast.sh` reads `INSTALLER_SIZE_*` env vars correctly. `verify-release-artifacts.ps1` now checks `length > 0` in the publish pipeline.

## [2.3.4-beta.11] - 2026-03-30

### Fixed
- **Claude Code cards now show "Claude Code (Current Session)" etc.**: flat cards were displaying bare names ("Current Session", "Sonnet", "All Models") with no provider context. `FlatCardShowProviderPrefix` on `ProviderDefinition` enables prefixing for providers whose card names are generic.
- **Claude Code "Current Session" and "All Models" cards not appearing**: stale DB rows stored `WindowKind.Burst` / `WindowKind.Rolling` from older Monitor binaries. `GetLatestHistoryAsync` now re-derives `WindowKind` from the canonical `QuotaWindowDefinition` using `ChildProviderId` matching, so stale values are corrected on load without a DB migration.
- **OpenAI Codex "Spark" appeared as a standalone flat card**: `Spark` had no `WindowKind` in older DB rows (NULL → `None`), so it incorrectly passed the flat-model filter. The same `WindowKind` re-derivation now correctly marks it `ModelSpecific`, routing it to the combined "OpenAI (Codex)" card.
- **Flat-card projection gated on `FamilyMode`**: `GroupedUsageProjectionService.BuildModels` now uses a pure data-driven rule (`WindowKind == None`) instead of consulting `FamilyMode`, removing the `isFlatWindowCards`/`hasModelCards` guards.

## [2.3.4-beta.10] - 2026-03-29

### Fixed
- **Settings window showed provider as "Inactive" when running**: flat provider cards were being created with a namespaced `ProviderId` (e.g. `antigravity.gemini-pro`) instead of the provider's own `ProviderId`. The settings lookup now correctly finds the card because `ProviderId` is the provider identifier and `CardId` is the model identifier.
- **"Other providers (N)" sub-headers removed**: the active/inactive sub-grouping inside each section was removed. Only the two top-level sections ("Plans & Quotas" and "Pay As You Go") remain.

### Added
- **"Show model information when not running" checkbox**: AntiGravity (and other auto-detected flat-card providers) now have a "Models offline" checkbox in Settings. When enabled, the last-fetched per-model cards are shown with a stale indicator even when the process is not running.

## [2.3.4-beta.9] - 2026-03-28

### Changed
- **Flat provider card model**: replaced the `ProviderUsage` + `ProviderUsageDetail` parent-child structure with a flat list of independent cards. Each card has a stable `CardId` (database key), `GroupId` (rendering group), `WindowKind`, and `ModelName`. Grouping is now a rendering concern, not a data structure concern.
- **Claude Code**: All Models, Sonnet, Opus, and Current Session are now explicit named cards rather than sub-details of a single parent card.
- **Database migrations V12 and V13**: add `card_id`, `group_id`, `window_kind`, `model_name`, and `is_stale` columns to the history table.
- Removed `ProviderUsageDetail` and `ProviderUsageDetailType` entirely (−2 900 net lines).

### Fixed
- Beta update checker now correctly detects new versions.

## [2.3.4-beta.8] - 2026-03-27

### Changed
- Dependency updates: CommunityToolkit.Mvvm, SignalR.Client, Microsoft.Extensions.\*, System.\*, coverlet, Meziantou.Analyzer, Playwright, MSTest, System.Reactive, dotnet-sdk 8.0.419, codecov-action v6, codeql-action, setup-dotnet

### Fixed
- Resolve remaining CodeQL code scanning alerts: useless upcasts in JSON helpers, `Path.Combine` → `Path.Join` in MonitorLauncher, narrowed generic catch clauses

## [2.3.4-beta.7] - 2026-03-27

### Fixed
- **Quota bar color changes when toggling dual bars on/off**: bar rows now use the same pace-adjusted color as single-bar mode. Previously the dual bar rows used the raw used percentage for color while single-bar mode used the pace-projected value, causing a visible color shift when toggling.
- **Stale cache entries driving rendering**: `ProviderDetails` now only contains fresh, provider-level `QuotaWindow` entries. Stale DB entries with a wrong `detail_type` (from older Monitor binaries) and model-scoped quota windows are excluded — rendering is now driven entirely by what the provider class emits, not by cached data.

### Added
- **Windows startup settings in Settings → Layout**: two checkboxes — "Start Monitor with Windows" and "Start UI with Windows" — write directly to `HKCU\...\Run`, so they take effect immediately without reinstalling.
- **Installer startup options now use the registry**: the optional "Run at Windows Startup" installer tasks now write to the same registry Run key as the settings dialog, ensuring both mechanisms are in sync and the settings checkboxes correctly reflect what the installer set up.

## [2.3.4-beta.6] - 2026-03-27

### Fixed
- **Pace calculation wrong for Claude Code**: `NextResetTime` now uses the 7-day rolling reset (matching `PeriodDuration = 7d`). Previously it used the 5-hour burst reset, anchoring a 7-day period calculation to the wrong window — causing ~97% of the period to appear elapsed and distorting the pace projection.
- **Sonnet and weekly usage not visible on Claude Code card**: `ProviderUsage.Details` now flows directly as `ProviderDetails` without being split/filtered. Sonnet, Opus, and All Models details all appear on the parent card as expected.
- **Claude Code rendered as single parent card with dual quota bars**: the 5-hour burst and 7-day rolling windows are shown as dual bars on one card. Per-model child rows (which showed incorrect usage values) have been removed.
- **Dual bar label scraping**: bar labels now use `DualBarLabel` directly from the catalog definition instead of scraping them from the status text string.
- **CodeQL code scanning alerts**: resolved 92 CodeQL alerts across the codebase.

### Changed
- **ProviderDetails as single source of truth**: replaced the `ProviderQuotaDetails`/`Models` split with direct `ProviderUsage.Details` passthrough. The UI reads `QuotaWindow` details to drive dual bars and `Model` details to drive detail rows — no separate extraction step.
- **Unified JSON serialization**: `MonitorJsonSerializer` is the single entry point for all Monitor API serialization/deserialization.
- **Dead display modes removed**: `CollapsedDerivedProviders` and `SyntheticAggregateChildren` family modes deleted (~200 lines).

## [2.3.4-beta.5] - 2026-03-26

### Fixed
- **Pace badge / bar color disagreement**: bar color no longer turns red when the pace badge says "On pace". Both now derive from a single projection — structurally impossible to disagree.
- **Card designer preview not updating**: changing Display Options (usage rate, dual bars, pace colours, thresholds) now immediately updates the live preview.
- **Settings changes not applied to main window**: closing the Settings dialog (via Close button, X, or Alt+F4) now always reloads preferences. Root cause: `DialogResult` was never set, so the main window skipped the reload.
- **Tray icon colours ignore pace adjustment**: tray icons now use the same pace-adjusted colour as the main window, respecting the user's Enable Pace-Aware Colours setting.
- **Web dashboard uses different colour thresholds**: web UI now reads the shared `preferences.json` instead of hardcoded 50/90 values.
- **Dual/single bar toggle not taking effect**: toggling "Show dual quota bars" in Settings now correctly switches between dual and single bar rendering after dialog close.

### Added
- **Configurable card slots**: card designer slot choices (Primary Badge, Secondary Badge, Status Line, Reset Info) are now persisted in preferences and used by the real card renderer — preview matches main window exactly.
- **Slot rendering tests**: 8 regression tests verify that boolean toggles (ShowUsagePerHour, EnablePaceAdjustment, UseRelativeResetTime) are respected by slot-based rendering.

### Changed
- **Unified pace/colour service**: `ComputePaceColor()` replaces 5 separate methods (`CalculatePaceAdjustedColorPercent`, `GetColorIndicatorPercent`, `GetPaceBadge`, `GetPaceBadgeText`, `CalculateProjectedFinalPercent`). Single computation, consistent results.
- **Shared preferences service**: `IPreferencesStore` + `PreferencesStore` in Core/Infrastructure replaces 3 independent file readers (Desktop `UiPreferencesStore`, Monitor `JsonConfigLoader`, Web inline `File.ReadAllText`).
- **Card designer uses real renderer**: preview now calls `ProviderCardRenderer.CreateProviderCard()` — same rendering path as the main window. ~300 lines of duplicate card-building code deleted.
- **Dead MVVM layer removed** (~1,700 lines): `ProviderCardViewModel`, `SubProviderCardViewModel`, `CollapsibleSectionViewModel`, `ProviderCardResources.xaml`, `CollapsibleSectionResources.xaml`, and `MainViewModel.UpdateSections` were instantiated but never connected to the UI.
- **Settings apply without file round-trip**: main window reads `App.Preferences` in-memory instead of reloading from disk after settings close.

## [2.3.4-beta.4] - 2026-03-25

### Added
- **Pace badge delta text**: pace badges now show projected delta (e.g. "+12%", "-30%") alongside the tier label.

### Dependencies
- Bump Meziantou.Analyzer from 3.0.25 to 3.0.27.
- Bump github/codeql-action from 4.34.0 to 4.34.1.

## [2.3.4-beta.3] - 2026-03-24

### Added
- **Check for Updates button**: Settings > Updates tab now has a manual "Check for Updates" button with inline status feedback.
- **Dual quota bar toggle**: users can now disable dual bars and select whether the single bar reflects the rolling (weekly) or burst (hourly) window.

### Fixed
- **Reset timer showing 0m**: countdown timer was off by the local UTC offset due to SQLite/Dapper returning `DateTime` with `Kind=Unspecified`. Added Dapper `UtcDateTimeHandler` to tag all database reads as UTC.
- **UTC enforcement**: all internal timestamps now use UTC. `DateTime.Now` replaced with `DateTime.UtcNow` in providers (Gemini, Antigravity, Kimi, OpenRouter) and `ResetTimeParser`. Local time conversion only at display boundary.
- **Single-bar status and reset badges**: when dual bars are disabled, the status text and reset badge now reflect the selected quota window.
- **Tray tooltip consistency**: tray icon status text now matches the selected single-window mode when dual bars are off.

### Changed
- **Provider icon backdrop**: dark-theme provider icons now render on a rounded square backdrop instead of a white outline, with a slightly brighter fill for legibility.

## [2.3.4-beta.2] - 2026-03-23

### Fixed
- **Graceful shutdown via CancellationToken propagation**: in-flight provider HTTP requests are now properly cancelled during shutdown instead of being abandoned. Token threaded from job scheduler through the entire refresh pipeline to individual providers.
- **Thread-safe ProviderManager replacement**: `Volatile.Read` / `Interlocked.Exchange` prevent race conditions when ProviderManager is swapped during concurrency adjustments.
- **Hardcoded test credentials removed**: all `ApiKey` string literals across 22 test files replaced with `Guid.NewGuid()` to eliminate security scanner warnings.

### Performance
- **Grouped usage projection cache**: `/api/usage/grouped` endpoint caches the O(n²) projection for 30 seconds, eliminating redundant computation on repeated calls.
- **Config and preferences in-memory cache**: disk reads eliminated for repeat calls; cache invalidates automatically on save.
- **SignalR delta detection**: "UsageUpdated" broadcast suppressed when provider data hasn't meaningfully changed, reducing unnecessary UI updates.

### Changed
- **DI factory elimination**: `ProviderRefreshServiceFactory` removed; all sub-services registered as proper DI singletons, improving testability and lifetime management.
- **CI diagnostics**: OpenAPI contract check now captures Monitor stdout/stderr on startup failure.

## [2.3.4-beta.1] - 2026-03-23

### Fixed
- **Stale badge missing on parent providers**: providers like Antigravity that fetch successfully but have all-stale child data now show the stale badge.

## [2.3.3] - 2026-03-22

### Added
- **Pace projection badges**: 3-tier system — Headroom / On pace / Over pace — with projected end-of-period usage percentage.
- **Burst/weekly labels on dual bars**: providers with two quota windows show labels (e.g. "5h" / "Weekly") from metadata.
- **Stale data badge**: red "Stale" badge + dimmed card when provider data is outdated.
- **Card Designer** in Settings → Cards: customizable card slots, presets, compact mode.
- **Auto-collapse inactive providers** into expandable section.
- **Configurable reset time format**: absolute or relative, per user preference.

### Performance
- **Startup ~19s → ~3.5s**: monitor launches in parallel with UI initialization.

### Fixed
- **Pace calculation reworked**: simple linear projection replaces broken cubic formula. Single source of truth — no more duplicated pace math.
- **Codex reset badge**: no longer shows Spark's reset time on the parent card.
- **Stale detection broken**: was scanning detail-level flags instead of reading provider-level `IsStale`.
- Multiple startup bugs fixed (DI resolution, ConfigureAwait deadlock, HTTP timeout).
- Replaced fragile `ReferenceEquals` on catalog objects with value-based comparison.
- Eliminated redundant catalog lookups and unused fallback chains.

### Changed
- **~7,000 lines removed**: dead code, Polly stack, duplicate interfaces.
- **Settings UI redesigned**: new Cards/Layout tabs, two-column layouts.
- Dark SVG icons visible on dark themes.

## [2.3.2-beta.7] - 2026-03-20

### Fixed
- Pace-adjusted quota colours now apply correctly to model-specific detail cards (for example Claude Sonnet/Opus) by propagating declared period durations through the catalog pipeline.
- Legacy database compatibility bootstrap now ensures `provider_history.next_reset_time` exists before timestamp conversion, preventing migration failures on older schemas.
- Web usage/history mapping now handles both epoch and text timestamps consistently, restoring correct reliability and latest-row projections.

### Changed
- Removed fallback heuristics in quota/reset presentation paths; dual-bucket and reset badge rendering now resolve from provider metadata declarations.
- Simplified percentage parsing to explicit supported formats while preserving plain numeric values (for example `"50"`).
- Normalized formatting/newline/encoding and analyzer baseline configuration so release pre-commit validation passes cleanly.

### CI/CD
- **NuGet caching added to `publish` workflow**: All 6 matrix jobs (win-x64/x86/arm64, linux-x64, osx-x64/arm64) now share a NuGet package cache, eliminating redundant restores on every publish run.
- **Playwright browser caching**: Chromium (~300MB) is now cached in `web-tests-windows` keyed on the Web.Tests project file — skipped on cache hit.
- **Cross-platform test job now uses NuGet cache**: The Ubuntu core-test job was the only job without NuGet caching.
- **CodeQL runs on push to main/develop**: Previously weekly only; now also triggered on source code changes post-merge.
- **OSSF Scorecard**: Added supply-chain security scoring, publishes results to securityscorecards.dev and GitHub Code Scanning.
- **Gitleaks secret scanning**: Added secret scanning on every PR and push; scans only PR-introduced commits on pull requests, full history on push.
- **GitHub Actions updated**: trivy-action v0.29.0→v0.35.0, scorecard-action v2.4.0→v2.4.3, codeql-action/upload-sarif v3→v4.34.0 (consistent across all workflows), actions/cache v5.0.3→v5.0.4.
- **Resolved zizmor template-injection alerts**: `publish.yml` and `pr-size-check.yml` `${{ }}` expressions moved from inline shell/JS into `env:` vars.

## [2.3.2-beta.6] - 2026-03-20

### Fixed
- **Pace-adjusted colour not applied to Sonnet card**: `ResolveRollingWindowInfo()` path 2 searched only for `WindowKind.Rolling` details — which excluded the Sonnet card (`WindowKind.ModelSpecific`) — so `ColorIndicatorPercent` fell back to the raw used percentage and rendered yellow despite the user being well under pace.

### Refactored
- **Removed `ResolveRollingWindowInfo()` fallback chain**: `ProviderUsageDisplayCatalog.ExpandSyntheticAggregateChildren` now calls `EnrichWithPeriodDuration` on every non-aggregate usage before yielding it, setting `PeriodDuration` directly from the catalog's primary rolling window definition. `ProviderCardViewModel.ColorIndicatorPercent` and `PaceBadgeText` now read `Usage.PeriodDuration` and `Usage.NextResetTime` directly — one condition, no catalog lookup, no detail iteration.
- **`CreateAggregateDetailUsage` uses `detail.NextResetTime ?? parentUsage.NextResetTime`**: ensures the child card always has a reset time for pace calculation even when the provider detail's own reset time is absent.

## [2.3.2-beta.5] - 2026-03-20

### Fixed
- **Pace-adjusted bar still yellow when clearly under pace**: The quadratic forgiveness formula (`usedPercent² / expectedPercent`) produced a pace-adjusted value of ~60.2% for Sonnet at 73% used with 88.5% of the 7-day window elapsed — barely above the 60% yellow threshold despite being well under pace. Changed to a cubic formula (`usedPercent³ / expectedPercent²`) which gives 49.7% in the same scenario, correctly rendering the bar green. The new formula is more forgiving for providers that are meaningfully under pace while still warning when genuinely approaching the limit.

## [2.3.2-beta.4] - 2026-03-20

### Fixed
- **Quota-based provider cards permanently stuck yellow/red**: `PercentageToColorConverter` was computing `remaining = 100 − usedPercent` for quota-based providers and then checking `remaining ≥ yellowThreshold`. With default thresholds (yellow = 60, red = 80), any provider with more than 40% remaining was shown as yellow or red regardless of actual usage — e.g. 30% used → 70% remaining → 70 ≥ 60 → yellow. The fix removes the inversion: colour thresholds now always compare against the used percentage (pace-adjusted for rolling-window providers), consistent with the threshold labels in Settings. Affects all quota-based providers: Claude Code, GitHub Copilot, OpenAI Codex, Z.AI, Opencode Zen, and others.

### Security
- **Resolved all 64 GitHub code-scanning alerts** (zizmor): `dangerous-triggers` — added trusted-source repository guard to the `workflow_run` trigger in `build-performance-monitor.yml`; `artipacked` — added `persist-credentials: false` to checkout steps in `release.yml` and `dependency-updates.yml`; `excessive-permissions` — added `permissions: contents: read` at workflow level in `experimental-rust.yml`; `template-injection` — moved all inline `${{ }}` expressions in shell scripts and `github-script` blocks to `env:` vars across `tests.yml`, `build-performance-monitor.yml`, and `dependency-updates.yml`.

## [2.3.2-beta.3] - 2026-03-20

### Fixed
- **Pace adjustment not applied to Claude Code Sonnet/Opus cards**: The rolling-window pace indicator was correctly applied to the primary Claude Code card but not to the per-model Sonnet and Opus detail cards. All three cards now reflect pace-adjusted colours and thresholds consistently.

### Refactored
- **Provider metadata moved to `ProviderDefinition` (single source of truth)**: Static characteristics (`IsStatusOnly`, `IsCurrencyUsage`, `DisplayAsFraction`, `PlanType`, `IsQuotaBased`, `ProviderName`) are now declared once on `ProviderDefinition`. Per-instance assignments on `ProviderUsage` have been removed. The processing pipeline enforces definition values at the boundary — `PlanType` and `IsQuotaBased` are now overridden from the definition on every normalisation pass, not just at provider construction time.
- **`ProviderBase.CreateUnavailableUsage` sources metadata from definition**: Previously defaulted to `PlanType.Coding` and `IsQuotaBased = true` for all error paths, producing incorrect metadata on error cards for providers like Mistral and DeepSeek.
- **Eliminated post-fetch filtering in GeminiProvider**: Error results from failed account fetches are no longer added to the results list and then filtered out; only successful fetches enter the list. If all accounts fail a single unavailable card is returned.
- **GeminiProvider OAuth client retry made explicit**: The implicit `catch when clientId == CLI` silent retry is replaced by `ResolveOAuthClientsToTry()` + `DetectPreferredOAuthClientId()` — the fallback order is now declared upfront.
- **`ProviderUsageDisplayCatalog` single-pass filtering**: The two sequential filter passes (`ShouldShowInMainWindow` + hidden items) are merged into one `.Where()` predicate.
- **`ResolveDisplayLabel` simplified**: Collapsed from a 7-level fallback chain to 3 clear branches with documented precedence.

## [2.3.2-beta.2] - 2026-03-20

### Fixed
- **Pace adjustment not applied to Claude Code Sonnet/Opus cards**: The rolling-window pace indicator was correctly applied to the primary Claude Code card but not to the per-model Sonnet and Opus detail cards. All three cards now reflect pace-adjusted colours and thresholds consistently.

### Refactored
- **Provider metadata moved to `ProviderDefinition`**: Static characteristics (`IsStatusOnly`, `IsCurrencyUsage`, `DisplayAsFraction`, `PlanType`, `IsQuotaBased`, `ProviderName`) are now declared once on `ProviderDefinition` and sourced from there at runtime. Per-instance assignments on `ProviderUsage` objects have been removed. The processing pipeline ORs in definition flags so that any provider declaring a flag gets it applied even if the runtime object omits it.
- **`ProviderBase.CreateUnavailableUsage` now sources metadata from definition**: The helper previously defaulted to `PlanType.Coding` and `IsQuotaBased = true` for all error/unavailable paths regardless of the actual provider type, causing incorrect metadata on error cards for providers like Mistral and DeepSeek.

## [2.3.2-beta.1] - 2026-03-20

### Added
- **Pace-aware quota colours**: For providers with rolling quota windows (Claude Code 7-day, GitHub Copilot weekly, OpenAI/Codex weekly), the progress-bar colour and notification threshold now account for how much of the quota period has elapsed. A provider at 70% usage with only one day left of a 7-day window is considered on-budget and stays green — not yellow or red — because consumption is below the expected pace. An **"On pace"** badge appears in green when usage is meaningfully under pace. Can be toggled off under **Settings → Layout → Pace-Aware Quota Colours** (enabled by default).
- **Usage rate badge**: Provider cards can now show a live **req/hr** burn-rate badge derived from history without any extra API calls. Toggle it on under **Settings → Layout → Show Usage Rate (req/hr)** (off by default). The badge is hidden when fewer than 30 minutes of history exist or after a quota reset.

### Fixed
- **HTTP 429 rate-limit cards now show orange instead of red**: A rate-limited provider is a temporary state, not a configuration error. Cards now render with a Warning (orange) tone so you know to wait rather than investigate.
- **Monitor offline status now shows relative time**: The status bar shows `"Monitor offline — last sync 7m ago"` instead of a generic "Connection lost" message or an absolute timestamp.
- **Stale-detection failures on non-UTC machines**: `fetched_at` timestamps in `provider_history` and `raw_snapshots` are now stored as Unix epoch integers instead of ISO-8601 text strings, eliminating `DateTimeKind.Unspecified` comparison failures that caused the stale-data indicator to fire incorrectly on machines not set to UTC.

### Security
- **SQL injection hardening**: Table names and ORDER BY clauses in `WebDatabaseRawTableReader` are now validated against an allowlist; LIMIT parameters are bounds-checked (1–10,000). An architecture guardrail test (`ProductionCode_DoesNotUseUnguardedSqlInterpolation`) enforces this going forward.
- **Added CodeQL, Semgrep, and Trivy security scanning**: Three complementary scanners now run on a sensible schedule — Semgrep and Trivy secret-scanning gate every PR (fast, pattern-based), while CodeQL deep semantic analysis and Trivy full vulnerability scanning run weekly. Results are uploaded to GitHub Security as SARIF.

### CI/CD
- Screenshot baseline comparison now runs on `windows-2025` for both generation and comparison, eliminating false failures caused by WPF font rendering differences between Windows 10 and Windows Server 2025.

## [2.3.1] - 2026-03-19

### Fixed
- **OpenAI Codex data no longer updating**: Codex usage stopped refreshing on 2026-03-14 due to a change in the OpenAI API response format. The parser now handles the new response shape correctly.
- **Stale data shown silently after re-authentication**: When a provider's auth token expires or is missing, the app now stores a visible "re-authenticate" message instead of continuing to show old cached data.
- **Stale data indicator**: Provider cards that have not refreshed in over an hour now show a "last refreshed X ago — data may be outdated" notice.
- **Circuit-breaker providers hidden from UI**: When a provider is temporarily paused due to repeated failures, the UI now shows a "Temporarily paused — next check at HH:MM" message with the pause duration and last error.
- **Config and startup errors now visible in health endpoint**: Failures during config loading or startup are now reported in the monitor health endpoint instead of being silently swallowed.
- **Connectivity check returned misleading 404**: The provider connectivity check endpoint now returns 503 with a clear message when no usage data is available.

### Changed
- **`provider_history` write deduplication**: The database no longer stores rows when nothing has changed. Only `fetched_at` is updated on the existing row so the stale-data detector stays accurate. During idle periods this eliminates virtually all writes.
- **Automatic `provider_history` compaction**: Once per day, old history rows are downsampled — rows 7–90 days old to one per hour, rows older than 90 days to one per day. A `VACUUM` follows to reclaim freed disk space.
- **Monitor version logged on startup**: The monitor now logs its full version (including pre-release suffix) on every startup, making it easy to confirm from log files which build is running.

## [2.3.1-beta.4] - 2026-03-19

### Added
- **Integration tests for database read paths and pipeline**: Added 28 real-SQLite integration tests covering `GetHistoryAsync`, `GetHistoryByProviderAsync`, `GetRecentHistoryAsync`, and `GetLatestHistoryAsync` — verifying Dapper type mapping, stale-data detection, the full provider-data-to-database pipeline, and circuit-breaker deduplication behaviour. These tests would have caught the beta.3 `Int64`/`Int32` crash before release.

## [2.3.1-beta.3] - 2026-03-19

### Changed
- **`provider_history` write deduplication**: The database no longer stores rows when nothing has changed. Before each write, the last stored row for each provider is checked against the incoming data. If the quota numbers, availability, status message, reset time, and sub-quota details are all identical, no new row is inserted — instead, only `fetched_at` is updated on the existing row so the stale-data detector stays accurate. During idle periods this eliminates virtually all writes; only genuine state changes are recorded.
- **Automatic `provider_history` compaction**: Once per day, old history rows are downsampled: rows 7–90 days old are reduced to one per hour per provider; rows older than 90 days are reduced to one per day. A `VACUUM` runs afterwards to reclaim freed disk space. This acts as a safety valve for intensive-use periods where data changes on every poll.

## [2.3.1-beta.2] - 2026-03-18

### Fixed
- **OpenAI Codex data no longer updating**: Codex usage stopped refreshing on 2026-03-14 due to a change in the OpenAI API response format. The parser now handles the new response shape correctly. If your Codex card has been showing the same data for days, it will update automatically on the next refresh cycle.
- **Stale data shown silently after re-authentication**: When a provider's auth token expires or is missing, the app now stores a visible "re-authenticate" message instead of continuing to show old cached data. After a database wipe or first run, you will see an actionable message rather than an empty card.
- **Stale data indicator**: Provider cards that have not refreshed in over an hour now show a "last refreshed X ago — data may be outdated" notice, so you always know when the data is fresh versus cached.
- **Circuit-breaker providers hidden from UI**: When a provider is temporarily paused due to repeated failures, the UI now shows a "Temporarily paused — next check at HH:MM" message instead of silently serving stale cached data or showing nothing. The pause duration and last error are included so you know when it will retry.
- **Config and startup errors now visible in health endpoint**: Failures during config loading or startup (e.g. a corrupted config file) are now reported in the monitor health endpoint instead of being silently swallowed.
- **Connectivity check returned misleading 404**: The provider connectivity check endpoint now returns 503 with a clear message when no usage data is available, rather than a 404 that implied the endpoint itself was missing.

## [2.3.1-beta.1] - 2026-03-18

### Removed
- **AnthropicProvider**: Removed the non-functional stub provider that returned hardcoded responses with no real API integration.

### Changed
- **ProviderBase Helpers**: Added `CreateBearerRequest()` and `DeserializeJsonOrDefault<T>()` helpers to `ProviderBase`, eliminating repeated boilerplate across all provider implementations.

### CI/CD
- Updated all GitHub Actions to latest major versions (checkout v6, setup-dotnet v5, upload-artifact v7, download-artifact v8, github-script v8, cache v5, codecov v5, create-pull-request v8, paths-filter v4) to eliminate Node.js 20 deprecation warnings.
