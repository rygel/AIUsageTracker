// <copyright file="ClaudeDesktopCredentials.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AIUsageTracker.Infrastructure.Providers;

/// <summary>
/// Reads the OAuth session that the Claude desktop app stores for the signed-in user.
/// The Claude Code CLI writes a plain <c>%USERPROFILE%\.claude\.credentials.json</c>, but a
/// desktop-only install has no such file: the desktop app keeps its tokens in
/// <c>%APPDATA%\Claude\config.json</c>, encrypted with a key from <c>Local State</c> that is
/// wrapped by DPAPI for the current Windows user.
/// </summary>
internal static class ClaudeDesktopCredentials
{
    /// <summary>Prefix of an OSCrypt v10 envelope (AES-256-GCM with a 12-byte nonce).</summary>
    private const string OscryptV10Prefix = "v10";

    private const int GcmNonceLength = 12;
    private const int GcmTagLength = 16;
    private const int Aes256KeyLength = 32;

    /// <summary>Token cache keys written by the desktop app, newest first.</summary>
    private static readonly string[] TokenCacheProperties = ["oauth:tokenCacheV2", "oauth:tokenCache"];

    /// <summary>
    /// Returns the best Claude OAuth access token cached by the desktop app.
    /// </summary>
    /// <param name="accessToken">The token, or null when none is available.</param>
    /// <param name="expiresAtUtc">The token expiry, when the cache records one.</param>
    /// <returns>True when a token was found.</returns>
    internal static bool TryGetAccessToken(out string? accessToken, out DateTime? expiresAtUtc)
    {
        accessToken = null;
        expiresAtUtc = null;

        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var now = DateTime.UtcNow;
        var candidates = new List<CachedToken>();

        foreach (var root in ConfigRoots())
        {
            try
            {
                var masterKey = ReadMasterKey(root);
                if (masterKey is null)
                {
                    continue;
                }

                var configPath = Path.Combine(root, "config.json");
                if (!File.Exists(configPath))
                {
                    continue;
                }

                using var document = JsonDocument.Parse(File.ReadAllText(configPath));
                foreach (var propertyName in TokenCacheProperties)
                {
                    if (!document.RootElement.TryGetProperty(propertyName, out var envelopeElement))
                    {
                        continue;
                    }

                    var envelope = envelopeElement.GetString();
                    if (string.IsNullOrWhiteSpace(envelope))
                    {
                        continue;
                    }

                    var plaintext = DecryptOscryptEnvelope(envelope, masterKey);
                    candidates.AddRange(ParseTokenCache(plaintext));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                or CryptographicException or FormatException or NotSupportedException)
            {
                // A single unreadable store must not stop the other roots from being tried.
                continue;
            }
        }

        var best = SelectBestToken(candidates, now);
        if (best is null || string.IsNullOrWhiteSpace(best.Token))
        {
            return false;
        }

        accessToken = best.Token;
        expiresAtUtc = best.ExpiresAtUtc;
        return true;
    }

    /// <summary>
    /// Picks the token to use: Claude Code scope first, then a live token, then the latest expiry.
    /// </summary>
    /// <param name="candidates">Every cached token that was found.</param>
    /// <param name="nowUtc">The current UTC time.</param>
    /// <returns>The best token, or null when there is nothing usable.</returns>
    internal static CachedToken? SelectBestToken(IEnumerable<CachedToken> candidates, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        CachedToken? best = null;
        foreach (var candidate in candidates)
        {
            if (IsBetter(candidate, best, nowUtc))
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// Decrypts an OSCrypt v10 envelope: base64("v10" || nonce || ciphertext || tag).
    /// </summary>
    /// <param name="envelope">The stored envelope.</param>
    /// <param name="masterKey">The 32-byte AES key from the OS credential store.</param>
    /// <returns>The decrypted plaintext.</returns>
    internal static byte[] DecryptOscryptEnvelope(string envelope, byte[] masterKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(envelope);
        ArgumentNullException.ThrowIfNull(masterKey);

        if (masterKey.Length != Aes256KeyLength)
        {
            throw new CryptographicException($"OSCrypt key must be {Aes256KeyLength.ToString(CultureInfo.InvariantCulture)} bytes.");
        }

        var blob = Convert.FromBase64String(envelope.Trim());
        var prefix = Encoding.ASCII.GetBytes(OscryptV10Prefix);
        if (blob.Length <= prefix.Length + GcmNonceLength + GcmTagLength || !blob.AsSpan(0, prefix.Length).SequenceEqual(prefix))
        {
            throw new FormatException("Expected an OSCrypt v10 envelope.");
        }

        var body = blob.AsSpan(prefix.Length);
        var nonce = body[..GcmNonceLength];
        var ciphertext = body[GcmNonceLength..^GcmTagLength];
        var tag = body[^GcmTagLength..];
        var plaintext = new byte[ciphertext.Length];

        using var aes = new AesGcm(masterKey, GcmTagLength);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }

    /// <summary>
    /// Parses one decrypted token cache. Keys look like
    /// <c>&lt;clientId&gt;:&lt;accountUuid&gt;:&lt;baseUrl&gt;:&lt;scopes&gt;</c>.
    /// </summary>
    /// <param name="plaintext">The decrypted cache JSON.</param>
    /// <returns>Every token entry in the cache.</returns>
    internal static List<CachedToken> ParseTokenCache(byte[] plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);

        var results = new List<CachedToken>();
        using var document = JsonDocument.Parse(plaintext);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return results;
        }

        foreach (var entry in document.RootElement.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var token = ReadString(entry.Value, "token");
            if (string.IsNullOrWhiteSpace(token))
            {
                continue;
            }

            DateTime? expiresAtUtc = null;
            if (entry.Value.TryGetProperty("expiresAt", out var expiresElement))
            {
                if (expiresElement.ValueKind == JsonValueKind.Number && expiresElement.TryGetInt64(out var millis))
                {
                    expiresAtUtc = DateTimeOffset.FromUnixTimeMilliseconds(millis).UtcDateTime;
                }
                else if (expiresElement.ValueKind == JsonValueKind.String
                    && long.TryParse(expiresElement.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out millis))
                {
                    expiresAtUtc = DateTimeOffset.FromUnixTimeMilliseconds(millis).UtcDateTime;
                }
            }

            results.Add(new CachedToken(
                token,
                expiresAtUtc,
                entry.Name.Contains("user:sessions:claude_code", StringComparison.Ordinal)));
        }

        return results;
    }

    private static bool IsBetter(CachedToken candidate, CachedToken? current, DateTime nowUtc)
    {
        if (current is null)
        {
            return true;
        }

        // Claude Code scope first, then a live token, then the latest expiry.
        var candidateLive = candidate.ExpiresAtUtc is null || candidate.ExpiresAtUtc > nowUtc;
        var currentLive = current.ExpiresAtUtc is null || current.ExpiresAtUtc > nowUtc;

        if (candidate.HasClaudeCodeScope != current.HasClaudeCodeScope)
        {
            return candidate.HasClaudeCodeScope;
        }

        if (candidateLive != currentLive)
        {
            return candidateLive;
        }

        return (candidate.ExpiresAtUtc ?? DateTime.MaxValue) > (current.ExpiresAtUtc ?? DateTime.MaxValue);
    }

    private static IEnumerable<string> ConfigRoots()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (!string.IsNullOrEmpty(appData))
        {
            yield return Path.Combine(appData, "Claude");
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(localAppData))
        {
            yield break;
        }

        yield return Path.Combine(localAppData, "Claude-Data", "claude_pzs8sxrjxfjjc");

        // Microsoft Store builds keep the same profile under the package LocalCache.
        var packages = Path.Combine(localAppData, "Packages");
        if (!Directory.Exists(packages))
        {
            yield break;
        }

        foreach (var packageDirectory in Directory.EnumerateDirectories(packages))
        {
            var name = Path.GetFileName(packageDirectory);
            if (!name.StartsWith("Claude", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var roaming = Path.Combine(packageDirectory, "LocalCache", "Roaming", "Claude");
            if (Directory.Exists(roaming))
            {
                yield return roaming;
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static byte[]? ReadMasterKey(string configRoot)
    {
        var localStatePath = Path.Combine(configRoot, "Local State");
        if (!File.Exists(localStatePath))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(localStatePath));
        if (!document.RootElement.TryGetProperty("os_crypt", out var osCrypt)
            || !osCrypt.TryGetProperty("encrypted_key", out var keyElement))
        {
            return null;
        }

        var encoded = keyElement.GetString();
        if (string.IsNullOrWhiteSpace(encoded))
        {
            return null;
        }

        var wrapped = Convert.FromBase64String(encoded.Trim());
        var dpapiPrefix = Encoding.ASCII.GetBytes("DPAPI");
        if (!wrapped.AsSpan().StartsWith(dpapiPrefix))
        {
            return null;
        }

        var unprotected = ProtectedData.Unprotect(
            wrapped[dpapiPrefix.Length..],
            optionalEntropy: null,
            DataProtectionScope.CurrentUser);

        return unprotected.Length == Aes256KeyLength ? unprotected : null;
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    internal sealed record CachedToken(string Token, DateTime? ExpiresAtUtc, bool HasClaudeCodeScope);
}
