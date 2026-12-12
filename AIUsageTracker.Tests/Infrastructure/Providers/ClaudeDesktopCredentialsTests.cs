// <copyright file="ClaudeDesktopCredentialsTests.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AIUsageTracker.Infrastructure.Providers;

namespace AIUsageTracker.Tests.Infrastructure.Providers;

public sealed class ClaudeDesktopCredentialsTests
{
    private const string ClaudeCodeScope = "user:inference user:profile user:sessions:claude_code";

    [Fact]
    public void DecryptOscryptEnvelope_ReadsGcmEnvelope()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plaintext = Encoding.UTF8.GetBytes("""{"scope":"claude_code"}""");
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(key, 16))
        {
            aes.Encrypt(nonce, plaintext, ciphertext, tag);
        }

        var envelope = Convert.ToBase64String(
            Encoding.ASCII.GetBytes("v10").Concat(nonce).Concat(ciphertext).Concat(tag).ToArray());

        var decrypted = ClaudeDesktopCredentials.DecryptOscryptEnvelope(envelope, key);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void DecryptOscryptEnvelope_RejectsForeignEnvelope()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var envelope = Convert.ToBase64String(new byte[64]);

        Assert.Throws<FormatException>(() => ClaudeDesktopCredentials.DecryptOscryptEnvelope(envelope, key));
    }

    [Fact]
    public void DecryptOscryptEnvelope_RejectsWrongKeyLength()
    {
        var envelope = Convert.ToBase64String(new byte[64]);

        Assert.Throws<CryptographicException>(() => ClaudeDesktopCredentials.DecryptOscryptEnvelope(envelope, new byte[16]));
    }

    [Fact]
    public void ParseTokenCache_ReadsTokenExpiryAndScope()
    {
        var expiresAt = DateTimeOffset.UtcNow.AddHours(4).ToUnixTimeMilliseconds();
        var json = $$"""
            {
              "acct:one:https://api.anthropic.com:{{ClaudeCodeScope}}": {
                "token": "sk-ant-oat01-one",
                "expiresAt": {{expiresAt}},
                "subscriptionType": "max"
              },
              "acct:two:https://api.anthropic.com:user:profile": {
                "token": "sk-ant-oat01-two",
                "expiresAt": {{expiresAt}}
              }
            }
            """;

        var entries = ClaudeDesktopCredentials.ParseTokenCache(Encoding.UTF8.GetBytes(json));

        Assert.Equal(2, entries.Count);
        var claudeCode = Assert.Single(entries, entry => entry.HasClaudeCodeScope);
        Assert.Equal("sk-ant-oat01-one", claudeCode.Token);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(expiresAt).UtcDateTime, claudeCode.ExpiresAtUtc);
    }

    [Fact]
    public void ParseTokenCache_SkipsEntriesWithoutToken()
    {
        const string json = """
            {
              "acct:one:https://api.anthropic.com:user:profile": { "token": "" },
              "acct:two:https://api.anthropic.com:user:profile": { "expiresAt": 1 }
            }
            """;

        var entries = ClaudeDesktopCredentials.ParseTokenCache(Encoding.UTF8.GetBytes(json));

        Assert.Empty(entries);
    }

    [Fact]
    public void ParseTokenCache_ReturnsEmptyForNonObjectJson()
    {
        var entries = ClaudeDesktopCredentials.ParseTokenCache("[]"u8.ToArray());

        Assert.Empty(entries);
    }

    [Fact]
    public void SelectBestToken_PrefersClaudeCodeScope()
    {
        var now = DateTime.UtcNow;
        var live = now.AddHours(1);
        var candidates = new[]
        {
            new ClaudeDesktopCredentials.CachedToken("profile-only", live.AddDays(30), HasClaudeCodeScope: false),
            new ClaudeDesktopCredentials.CachedToken("claude-code", live, HasClaudeCodeScope: true),
        };

        var best = ClaudeDesktopCredentials.SelectBestToken(candidates, now);

        Assert.NotNull(best);
        Assert.Equal("claude-code", best!.Token);
    }

    [Fact]
    public void SelectBestToken_PrefersLiveOverExpired()
    {
        var now = DateTime.UtcNow;
        var candidates = new[]
        {
            new ClaudeDesktopCredentials.CachedToken("expired", now.AddHours(-1), HasClaudeCodeScope: true),
            new ClaudeDesktopCredentials.CachedToken("live", now.AddMinutes(5), HasClaudeCodeScope: true),
        };

        var best = ClaudeDesktopCredentials.SelectBestToken(candidates, now);

        Assert.NotNull(best);
        Assert.Equal("live", best!.Token);
    }

    [Fact]
    public void SelectBestToken_PrefersLatestExpiry()
    {
        var now = DateTime.UtcNow;
        var candidates = new[]
        {
            new ClaudeDesktopCredentials.CachedToken("sooner", now.AddHours(1), HasClaudeCodeScope: true),
            new ClaudeDesktopCredentials.CachedToken("later", now.AddDays(2), HasClaudeCodeScope: true),
        };

        var best = ClaudeDesktopCredentials.SelectBestToken(candidates, now);

        Assert.NotNull(best);
        Assert.Equal("later", best!.Token);
    }

    [Fact]
    public void SelectBestToken_ReturnsNullWithoutCandidates()
    {
        Assert.Null(ClaudeDesktopCredentials.SelectBestToken([], DateTime.UtcNow));
    }
}
