# Release Process Guide

This document describes the complete release process for AI Usage Tracker.

> **Update delivery:** both channels ship updates through the Sparkle appcast. Stable reads the
> feed attached to the newest stable release; beta reads the feed committed to `develop`.
> The authoritative description, including why the beta feed cannot use `releases/latest`, is
> [update-channels.md](update-channels.md). winget is an optional distribution step, not the updater.

## Overview

The release process uses GitHub Actions to automate validation and release creation. The workflow is designed with **security in mind** for a public repository.

## Tagging: Automatic, With a Protected-Tag Fallback

Tags and `main` are protected. `auto-tag-release.yml` creates and pushes the tag after a version-file
merge to `develop` (beta) or `main` (stable). It authenticates with the `RELEASE_PAT` secret, because
the default `GITHUB_TOKEN` is rejected with `Cannot create ref due to creations being restricted`.
That was verified on 2026-12-13 with `v2.4.7-beta.5`, which was tagged without a manual push.

What the protection still gives you:

1. **Only the PAT owner can release** - the workflow runs with a maintainer's token, not an arbitrary PR's.
2. **Tags stay protected** - the ruleset still blocks creation from any other token.
3. **Audit trail** - the tag and the workflow run record who released what and when.

### If the tag is not created

If `RELEASE_PAT` is missing or expired, the workflow fails instead of silently skipping. Push the tag
manually as an admin:

```bash
git tag -a vX.Y.Z -m "Release X.Y.Z"
git push origin vX.Y.Z
```

## Prerequisites

- All changes for the release must be merged to `main`
- CHANGELOG.md must be updated with the new version
- Version files must be updated (see step 1 below)
- Inno Setup 6 must be installed locally if you want to validate installer compilation before tagging

### Optional Local Installer Validation (Recommended)

Before creating a release tag, run:

```powershell
.\scripts\validate-setup-build.ps1 -Version 1.8.7-alpha.2
```

This compiles `scripts/setup.iss` for `x64`, `x86`, and `arm64` using local fixture publish folders, so installer script errors are caught locally instead of only in publish CI.

## Release Steps

### Step 1: Update Version Files (via Pull Request)

**IMPORTANT**: Due to branch protection rules, version files cannot be updated directly by the workflow. You must create a PR manually first.

#### Changelog readability requirement

When updating `CHANGELOG.md`, write entries for end users first (not only for developers):

- Use plain language and avoid unnecessary implementation details.
- Start with user-visible outcomes and why they matter.
- Keep bullets concise and easy to scan.
- Organize items under clear `Added`, `Changed`, and `Fixed` sections.
- Keep internal-only notes brief and secondary.

Create a feature branch and update these files:

#### 1.1 Shared Version Source
Update `Directory.Build.props`:

Example changes:
```xml
<TrackerVersion>1.8.7-alpha.2</TrackerVersion>
<TrackerAssemblyVersion>1.8.7</TrackerAssemblyVersion>
```

#### 1.2 README.md
Update the version badge:
```markdown
![Version](https://img.shields.io/badge/version-1.8.7--alpha.2-orange)
```

#### 1.3 Installer Script
Update `scripts/setup.iss`:
```pascal
#define MyAppVersion "1.8.7-alpha.2"
```

#### 1.4 Publish Script
Update `scripts/publish-app.ps1`:
```powershell
# Usage: .\scripts\publish-app.ps1 -Runtime win-x64 -Version 1.8.7-alpha.2
```

#### 1.5 Create and Merge PR
```bash
# Create branch
git checkout -b feature/v1.8.7-alpha.2-version-update

# Stage and commit changes
git add .
git commit -m "chore(release): update version files to v1.8.7-alpha.2"
git push -u origin feature/v1.8.7-alpha.2-version-update

# Create PR (or use GitHub UI)
gh pr create --base main --head feature/v1.8.7-alpha.2-version-update \
  --title "chore(release): update version files to v1.8.7-alpha.2"

# Merge the PR
```

### Step 2: Trigger Release Workflow

After the version update PR is merged to `main`, trigger the release workflow:

**Via GitHub UI:**
1. Go to Actions > Create Release
2. Click "Run workflow"
3. Enter version: `1.8.7-alpha.2`
4. Check "Skip automatic file updates" (since files are already updated)
5. Click "Run workflow"

**Via CLI:**
```bash
gh workflow run "Create Release" --repo rygel/AIUsageTracker \
  -f version="1.8.7-alpha.2" \
  -f skip_file_updates="true"
```

### Step 3: Create Git Tag Manually

After the validation workflow passes, you must create the git tag manually:

```bash
# Ensure you're on latest main
git checkout main
git pull origin main

# Create and push the tag
git tag v1.8.7-alpha.2
git push origin v1.8.7-alpha.2
```

**Important**: Only repository admins can push tags due to protection rules.

### Step 4: Automatic Build and Release

Pushing the tag triggers the `Publish & Distribute` workflow (`publish.yml`), which:
1. Builds win-x64, win-x86 and win-arm64 installers and zips. Linux and macOS builds also run, but only Windows assets are attached to the release.
2. Regenerates the appcast for the channel and deletes the other channel's feed files.
3. Verifies the release artifacts with `scripts/verify-release-artifacts.ps1` and writes `release-checksums-v<version>.txt`.
4. Commits the channel appcast to `main` (stable) or `develop` (beta) using `RELEASE_PAT`.
5. Creates the GitHub release (or pre-release for beta) with the installers, zips, appcast files and checksums, using the version section of `CHANGELOG.md` as the release body.
6. Submits to winget only if the package manifest already exists. `AIConsumption.Tracker` has not been bootstrapped, so this step is skipped.

The workflow does **not** run installer or upgrade smoke tests, generate an SBOM, or publish `SHA256SUMS.txt`. Those items were planned but are not implemented. Tests run on pushes to `main`/`develop`, not on the tag, so run `dotnet test` before merging the version bump.

Monitor progress at: `https://github.com/rygel/AIUsageTracker/actions`

### Step 5: Post-Release

After the release is complete:

1. **Download and test** the installer from the GitHub release
2. **Update winget** package (if applicable)
3. **Announce** the release to users

## Troubleshooting

### Workflow fails with "Protected branch update failed"
This means you didn't use `skip_file_updates=true`. The workflow tried to push version updates directly to main, which is blocked by branch protection.

**Fix**: Ensure the version files are already updated in main via PR, then re-run with `skip_file_updates=true`.

### Workflow fails with "version does not match"
One or more version files doesn't match the input version.

**Fix**: Check which file failed validation and update it manually via PR.

### Workflow fails with "CHANGELOG.md missing version section"
The changelog doesn't have an entry for this version.

**Fix**: Add a changelog entry via PR before triggering the release.

### Publish workflow fails during pre-publish validation
The tag version and repository version files are out of sync.

**Fix**: Ensure `Directory.Build.props`, `README.md` badge, `scripts/setup.iss`, `scripts/publish-app.ps1`, and `CHANGELOG.md` all match the tag version, then push a corrected tag.

### Publish workflow fails while verifying artifacts
`scripts/verify-release-artifacts.ps1` rejects a release when an installer or appcast file is missing or its size does not match. Check the run log, then re-run `publish.yml` with `workflow_dispatch` and the tag.

## Files Managed by Release Workflow

`auto-tag-release.yml` creates the git tag (`vX.Y.Z` or `vX.Y.Z-beta.N`) with `RELEASE_PAT`.

`publish.yml` produces:
- The GitHub release (pre-release for a beta tag) with the version section of `CHANGELOG.md` as its body
- Installers and zips for win-x64, win-x86 and win-arm64
- The channel appcast files: `appcast/appcast*.xml` (stable) or `appcast/appcast_beta*.xml` (beta)
- `release-checksums-v<version>.txt`

It also commits the channel appcast to `main` (stable) or `develop` (beta), which is what the
clients read. See [update-channels.md](update-channels.md).

The following must be updated manually before triggering:
- `Directory.Build.props` (`TrackerVersion`, `TrackerAssemblyVersion`)
- `README.md` (version badge)
- `scripts/setup.iss` (MyAppVersion)
- `scripts/publish-app.ps1` (example version)
- `CHANGELOG.md` (version entry)

## Version Numbering

Use a consistent release string for `TrackerVersion` and use its base numeric part for `TrackerAssemblyVersion`.

Examples:
- `1.8.7`
- `1.8.7-alpha.2` (with `TrackerAssemblyVersion` set to `1.8.7`)

## Related Documentation

- [CHANGELOG.md](../CHANGELOG.md) - Release notes and version history
- [AGENTS.md](AGENTS.md) - Development guidelines including release notes guidelines
- `.github/workflows/release.yml` - Release workflow definition
