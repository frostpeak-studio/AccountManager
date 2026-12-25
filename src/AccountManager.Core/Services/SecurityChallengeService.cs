using System.Collections.Concurrent;
using System.Security.Cryptography;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed class SecurityChallengeService
{
    public sealed record PendingTwoFactorChallenge(
        string Token,
        string UserId,
        string Method,
        string? Email,
        DateTimeOffset ExpiresAt,
        string? Purpose = null);

    private sealed record PendingTotpSetup(
        string Secret,
        DateTimeOffset ExpiresAt);

    private sealed record VerifiedStepUpRecord(
        string UserId,
        string SessionId,
        string Purpose,
        DateTimeOffset ExpiresAt);

    public sealed record PendingLoginSession(
        string Token,
        string UserId,
        string? ReauthTicket,
        bool HasPasskey,
        bool HasAuthenticator,
        bool HasEmailCode,
        string? MaskedEmail,
        DateTimeOffset ExpiresAt,
        string? StepUpPurpose = null);

    private readonly ConcurrentDictionary<string, PendingTwoFactorChallenge> _twoFactorChallenges = new();
    private readonly ConcurrentDictionary<string, PendingTotpSetup> _totpSetups = new();
    private readonly ConcurrentDictionary<string, VerifiedStepUpRecord> _stepUpTokens = new();
    private readonly ConcurrentDictionary<string, PendingLoginSession> _loginSessions = new();

    public PendingTwoFactorChallenge CreateTwoFactorChallenge(string userId, string method, string? email, string? purpose = null)
    {
        CleanupExpired();
        var token = WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var challenge = new PendingTwoFactorChallenge(
            token,
            userId,
            method,
            email,
            DateTimeOffset.UtcNow.AddMinutes(5),
            purpose);
        _twoFactorChallenges[token] = challenge;
        return challenge;
    }

    public PendingTwoFactorChallenge? PeekTwoFactorChallenge(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        if (_twoFactorChallenges.TryGetValue(token, out var challenge) &&
            challenge.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return challenge;
        }

        return null;
    }

    public void ConsumeTwoFactorChallenge(string token)
    {
        _twoFactorChallenges.TryRemove(token, out _);
    }

    public string CreateTotpSetupSecret(string userId)
    {
        CleanupExpired();
        var secret = TotpService.GenerateSecret();
        _totpSetups[userId] = new PendingTotpSetup(secret, DateTimeOffset.UtcNow.AddMinutes(10));
        return secret;
    }

    public string? GetPendingTotpSecret(string userId)
    {
        if (_totpSetups.TryGetValue(userId, out var setup) &&
            setup.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return setup.Secret;
        }

        return null;
    }

    public void ClearPendingTotpSetup(string userId)
    {
        _totpSetups.TryRemove(userId, out _);
    }

    public string CreateStepUpToken(string userId, string sessionId, string purpose)
    {
        CleanupExpired();
        var token = $"fpst_{WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(24))}";
        _stepUpTokens[token] = new VerifiedStepUpRecord(
            userId,
            sessionId,
            purpose,
            DateTimeOffset.UtcNow.AddMinutes(5));
        return token;
    }

    public bool ConsumeStepUpToken(string? token, string userId, string sessionId, string purpose)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        if (_stepUpTokens.TryRemove(token.Trim(), out var record) &&
            record.ExpiresAt > DateTimeOffset.UtcNow &&
            string.Equals(record.UserId, userId, StringComparison.Ordinal) &&
            string.Equals(record.SessionId, sessionId, StringComparison.Ordinal) &&
            string.Equals(record.Purpose, purpose, StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }

    public PendingLoginSession CreateLoginSession(
        string userId,
        string? reauthTicket,
        bool hasPasskey,
        bool hasAuthenticator,
        bool hasEmailCode,
        string? maskedEmail,
        string? stepUpPurpose = null)
    {
        CleanupExpired();
        var token = $"fplt_{WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(24))}";
        var session = new PendingLoginSession(
            token,
            userId,
            string.IsNullOrWhiteSpace(reauthTicket) ? null : reauthTicket.Trim(),
            hasPasskey,
            hasAuthenticator,
            hasEmailCode,
            maskedEmail,
            DateTimeOffset.UtcNow.AddMinutes(10),
            string.IsNullOrWhiteSpace(stepUpPurpose) ? null : stepUpPurpose.Trim());
        _loginSessions[token] = session;
        return session;
    }

    public PendingLoginSession? GetLoginSession(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        if (_loginSessions.TryGetValue(token.Trim(), out var session))
        {
            if (session.ExpiresAt > DateTimeOffset.UtcNow)
            {
                return session;
            }
            _loginSessions.TryRemove(session.Token, out _);
        }

        return null;
    }

    public PendingLoginSession? ConsumeLoginSession(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        if (_loginSessions.TryRemove(token.Trim(), out var session) &&
            session.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return session;
        }

        return null;
    }

    private void CleanupExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kvp in _twoFactorChallenges)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                _twoFactorChallenges.TryRemove(kvp.Key, out _);
            }
        }

        foreach (var kvp in _totpSetups)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                _totpSetups.TryRemove(kvp.Key, out _);
            }
        }

        foreach (var kvp in _stepUpTokens)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                _stepUpTokens.TryRemove(kvp.Key, out _);
            }
        }

        foreach (var kvp in _loginSessions)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                _loginSessions.TryRemove(kvp.Key, out _);
            }
        }
    }
}
