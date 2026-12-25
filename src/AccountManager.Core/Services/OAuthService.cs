using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed class OAuthService
{
    public const int CodeTtlMinutes = 5;
    public const int ReauthTicketTtlMinutes = 10;
    public const string AcrReauthShort = "reauth";
    public const string AcrReauthUrn = "urn:frostpeak:reauth";

    public sealed record PendingAuthorizationCode(
        string Code,
        string UserId,
        string ClientId,
        string RedirectUri,
        string Scope,
        string? CodeChallenge,
        string? CodeChallengeMethod,
        string? Nonce,
        DateTimeOffset AuthTime,
        DateTimeOffset ExpiresAt,
        string? Acr = null,
        IReadOnlyList<string>? Amr = null);

    public sealed record OAuthReauthTicket(
        string TicketId,
        string ClientId,
        string RedirectUri,
        string? State,
        string? Nonce,
        string? HintedUserId,
        bool StrictUserLock,
        bool ReauthMode,
        string? SatisfiedAcr,
        DateTimeOffset ExpiresAt,
        bool Completed = false,
        string? CompletedUserId = null,
        string? CompletedSessionId = null,
        DateTimeOffset? AuthTime = null,
        IReadOnlyList<string>? Amr = null);

    private readonly ConcurrentDictionary<string, PendingAuthorizationCode> _codes = new();
    private readonly ConcurrentDictionary<string, OAuthReauthTicket> _reauthTickets = new();
    private readonly Lock _ticketLock = new();

    public string IssueAuthorizationCode(
        string userId,
        string clientId,
        string redirectUri,
        string scope,
        string? codeChallenge,
        string? codeChallengeMethod,
        string? nonce = null,
        DateTimeOffset? authTime = null,
        string? acr = null,
        IReadOnlyList<string>? amr = null)
    {
        CleanupExpired();
        var code = $"fpac_{WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(24))}";
        var now = DateTimeOffset.UtcNow;
        _codes[code] = new PendingAuthorizationCode(
            code,
            userId,
            clientId,
            redirectUri,
            string.IsNullOrWhiteSpace(scope) ? "profile email" : scope.Trim(),
            string.IsNullOrWhiteSpace(codeChallenge) ? null : codeChallenge.Trim(),
            string.IsNullOrWhiteSpace(codeChallengeMethod) ? null : codeChallengeMethod.Trim(),
            string.IsNullOrWhiteSpace(nonce) ? null : nonce.Trim(),
            authTime ?? now,
            now.AddMinutes(CodeTtlMinutes),
            string.IsNullOrWhiteSpace(acr) ? null : acr.Trim(),
            amr is { Count: > 0 } ? amr : null);
        return code;
    }

    public OAuthReauthTicket CreateReauthTicket(
        string clientId,
        string redirectUri,
        string? state,
        string? nonce,
        string? hintedUserId,
        bool strictUserLock,
        bool reauthMode,
        string? satisfiedAcr)
    {
        CleanupExpired();
        var ticketId = $"fprtkt_{WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(24))}";
        var ticket = new OAuthReauthTicket(
            ticketId,
            clientId,
            redirectUri,
            string.IsNullOrEmpty(state) ? null : state,
            string.IsNullOrEmpty(nonce) ? null : nonce,
            string.IsNullOrWhiteSpace(hintedUserId) ? null : hintedUserId,
            strictUserLock,
            reauthMode,
            string.IsNullOrWhiteSpace(satisfiedAcr) ? null : satisfiedAcr,
            DateTimeOffset.UtcNow.AddMinutes(ReauthTicketTtlMinutes));

        _reauthTickets[ticketId] = ticket;
        return ticket;
    }

    public OAuthReauthTicket? GetReauthTicket(string? ticketId)
    {
        if (string.IsNullOrWhiteSpace(ticketId))
        {
            return null;
        }

        if (_reauthTickets.TryGetValue(ticketId.Trim(), out var ticket))
        {
            if (ticket.ExpiresAt > DateTimeOffset.UtcNow)
            {
                return ticket;
            }
            _reauthTickets.TryRemove(ticket.TicketId, out _);
        }

        return null;
    }

    public bool TryCompleteReauthTicket(
        string? ticketId,
        string userId,
        string? sessionId,
        DateTimeOffset authTime,
        IReadOnlyList<string> amr,
        out OAuthReauthTicket? updated)
    {
        updated = null;
        if (string.IsNullOrWhiteSpace(ticketId))
        {
            return false;
        }

        lock (_ticketLock)
        {
            if (!_reauthTickets.TryGetValue(ticketId.Trim(), out var ticket) || ticket.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                _reauthTickets.TryRemove(ticketId.Trim(), out _);
                return false;
            }

            if (ticket.StrictUserLock &&
                !string.IsNullOrWhiteSpace(ticket.HintedUserId) &&
                !string.Equals(ticket.HintedUserId, userId, StringComparison.Ordinal))
            {
                return false;
            }

            updated = ticket with
            {
                Completed = true,
                CompletedUserId = userId,
                CompletedSessionId = sessionId,
                AuthTime = authTime,
                Amr = amr
            };
            _reauthTickets[ticket.TicketId] = updated;
            return true;
        }
    }

    public OAuthReauthTicket? ConsumeReauthTicket(string? ticketId)
    {
        if (string.IsNullOrWhiteSpace(ticketId))
        {
            return null;
        }

        if (_reauthTickets.TryRemove(ticketId.Trim(), out var ticket) && ticket.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return ticket;
        }

        return null;
    }

    public static string? ResolveRequestedReauthAcr(string? acrValues)
    {
        if (string.IsNullOrWhiteSpace(acrValues))
        {
            return null;
        }

        string? matched = null;
        foreach (var rawToken in acrValues.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.Equals(rawToken, AcrReauthUrn, StringComparison.Ordinal))
            {
                return AcrReauthUrn;
            }
            if (string.Equals(rawToken, AcrReauthShort, StringComparison.Ordinal))
            {
                matched ??= AcrReauthShort;
            }
        }

        return matched;
    }

    public PendingAuthorizationCode? ConsumeAuthorizationCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        if (_codes.TryRemove(code.Trim(), out var pending) && pending.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return pending;
        }

        return null;
    }

    public static bool IsRedirectUriAllowed(OAuthAppRecord app, string? rawRedirectUri)
    {
        if (string.IsNullOrWhiteSpace(rawRedirectUri))
        {
            return false;
        }

        if (!Uri.TryCreate(rawRedirectUri.Trim(), UriKind.Absolute, out var requested) ||
            !string.IsNullOrEmpty(requested.Fragment))
        {
            return false;
        }

        foreach (var allowedRaw in app.RedirectUriList)
        {
            if (!Uri.TryCreate(allowedRaw, UriKind.Absolute, out var allowed))
            {
                continue;
            }

            if (string.Equals(requested.AbsoluteUri, allowed.AbsoluteUri, StringComparison.Ordinal))
            {
                return true;
            }

            var isLoopbackHost =
                string.Equals(allowed.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(allowed.Host, "[::1]", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(allowed.Host, "localhost", StringComparison.OrdinalIgnoreCase);

            var isLoopbackHttp =
                isLoopbackHost &&
                string.Equals(allowed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(requested.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(allowed.Host, requested.Host, StringComparison.OrdinalIgnoreCase) &&
                allowed.IsDefaultPort &&
                string.Equals(allowed.AbsolutePath, requested.AbsolutePath, StringComparison.Ordinal) &&
                string.Equals(allowed.Query, requested.Query, StringComparison.Ordinal);

            if (isLoopbackHttp)
            {
                return true;
            }
        }

        return false;
    }

    public static bool VerifyPkce(string? codeChallenge, string? codeChallengeMethod, string? codeVerifier)
    {
        if (string.IsNullOrWhiteSpace(codeChallenge))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(codeVerifier) || codeVerifier.Length < 43 || codeVerifier.Length > 128)
        {
            return false;
        }

        var method = string.IsNullOrWhiteSpace(codeChallengeMethod) ? "plain" : codeChallengeMethod;
        if (string.Equals(method, "S256", StringComparison.OrdinalIgnoreCase))
        {
            var hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
            var computed = WebAuthnService.Base64UrlEncode(hash);
            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(computed),
                Encoding.ASCII.GetBytes(codeChallenge));
        }

        if (string.Equals(method, "plain", StringComparison.OrdinalIgnoreCase))
        {
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(codeVerifier),
                Encoding.UTF8.GetBytes(codeChallenge));
        }

        return false;
    }

    public static string AppendQueryParams(string baseUri, IReadOnlyDictionary<string, string?> parameters)
    {
        var builder = new StringBuilder(baseUri);
        var hasQuery = baseUri.Contains('?', StringComparison.Ordinal);
        foreach (var kvp in parameters)
        {
            if (string.IsNullOrEmpty(kvp.Value))
            {
                continue;
            }

            builder.Append(hasQuery ? '&' : '?');
            hasQuery = true;
            builder.Append(Uri.EscapeDataString(kvp.Key));
            builder.Append('=');
            builder.Append(Uri.EscapeDataString(kvp.Value));
        }

        return builder.ToString();
    }

    private void CleanupExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kvp in _codes)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                _codes.TryRemove(kvp.Key, out _);
            }
        }
        foreach (var kvp in _reauthTickets)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                _reauthTickets.TryRemove(kvp.Key, out _);
            }
        }
    }
}
