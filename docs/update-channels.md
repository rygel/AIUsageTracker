# Update Channels

This is the authoritative description of how the app discovers and installs updates.
Read it before changing `GitHubUpdateChecker`, the appcast generator, or `publish.yml`.

## Both channels use the Sparkle appcast

The app checks for updates with NetSparkle (Sparkle) and reads an **appcast XML feed**.
The `UpdateChannel` setting only selects which feed is read:

| Channel | Feed URL | Served from | Written by |
|---------|----------|-------------|------------|
| `Stable` | `https://github.com/rygel/AIUsageTracker/releases/latest/download/appcast_{arch}.xml` | asset on the newest non-prerelease release | `publish.yml` on a stable tag |
| `Beta` | `https://raw.githubusercontent.com/rygel/AIUsageTracker/develop/appcast/appcast_beta_{arch}.xml` | `appcast/` on the `develop` branch | `publish.yml` on a beta tag |

`{arch}` is `x64`, `x86` or `arm64`.

## Current state (2026-12-21)

- The stable feed serves `2.4.7`, with the enclosure pointing at the published x64 installer and its byte size.
- The beta feed on `develop` carries the newest beta, `2.4.8-beta.5`, with the enclosure pointing at its published x64 installer and byte size. `2.4.7-beta.5` was the first build that reads this feed; older beta builds still update through the Releases API once.
- `2.4.7` stable ranks higher than any `2.4.7-beta.N`, so a 2.4.7 install on the Beta channel only sees betas numbered above it (starting with `2.4.8-beta.1`).
- `publish.yml` regenerates the channel feed on every release and commits it with `RELEASE_PAT`. If that secret is missing, the workflow warns and the feed exists only as a release asset, which means beta clients would stop seeing new betas.

## Why the beta feed is not `releases/latest`

GitHub's `releases/latest` resolves only to the newest **non-prerelease**. A beta feed on
`.../releases/latest/download/appcast_beta_x64.xml` can therefore never be current: until
2026-12-13 it served the committed 2.3.4-beta.33 file from April 2026. The beta feed lives on
`develop` instead, because that is the branch that produces beta releases.

## How a feed is produced

1. `publish.yml` builds the installers for the tag.
2. `generate-appcast` runs `scripts/generate-appcast.sh <version> <channel>` with the installer
   sizes from the build.
   - `sparkle:version` is `x.y.z` for stable and `x.y.z.N` for beta, so `beta.5 > beta.4`.
   - `sparkle:shortVersionString` carries the display version (`2.4.7`, `2.4.7-beta.5`).
   - The client compares `shortVersionString` when it is present.
3. The generated files for the other channel are deleted, so a release never carries a stale
   appcast for the channel it did not build.
4. The channel's files are committed to `main` (stable) or `develop` (beta) with `RELEASE_PAT`
   and attached to the release as assets.

Release notes shown in the app come from the GitHub release body
(`FetchReleaseNotesFromGitHubAsync`), which is the version section of `CHANGELOG.md`.

## winget is not an update channel

`publish.yml` has an optional winget submission step. It is distribution, not update delivery.
The package `AIConsumption.Tracker` has never been bootstrapped in `microsoft/winget-pkgs`,
and the repository has no `WINGET_TOKEN` secret, so the step checks for the manifest and skips.
Never describe winget as the updater.

## Verify a feed before claiming a release is live

```bash
# Stable: expect the version you just released and a real installer size.
curl -fsSL https://github.com/rygel/AIUsageTracker/releases/latest/download/appcast_x64.xml \
  | grep -E 'shortVersionString|enclosure'

# Beta: expect the newest beta on develop.
curl -fsSL https://raw.githubusercontent.com/rygel/AIUsageTracker/develop/appcast/appcast_beta_x64.xml \
  | grep -E 'shortVersionString|enclosure'
```

The `length` attribute must equal the installer byte size on the release page. A mismatch makes
Sparkle reject the download.

## History

- Before `2.4.7-beta.5` the beta channel called the GitHub Releases API directly
  (`GET /repos/rygel/AIUsageTracker/releases?per_page=10`) and compared tag names. The beta
  appcast files were generated and attached but never read.
- Older beta builds keep updating through that API path. Builds from `2.4.7-beta.5` onward read
  the beta appcast feed above.

## Rules for agents

- Read `AIUsageTracker.Infrastructure/Services/GitHubUpdateChecker.cs` before changing update
  behaviour or documentation.
- Do not invent or "fix" feed URLs from memory. Fetch them with `curl` first.
- Do not call winget, the Releases page, or the Releases API the update mechanism.
