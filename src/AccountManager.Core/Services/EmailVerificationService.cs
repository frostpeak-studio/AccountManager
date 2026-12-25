using System.Collections.Concurrent;
using System.Security.Cryptography;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed class EmailVerificationService
{
    public const int CodeLength = 6;
    public const int CooldownSeconds = 60;
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private const int MaxVerifyAttempts = 5;

    private sealed record VerificationEntry(
        string Code,
        DateTimeOffset SentAt,
        DateTimeOffset ExpiresAt,
        int FailedAttempts);

    private readonly ConcurrentDictionary<string, VerificationEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    public (bool Allowed, int RetryAfterSeconds, string? Code) IssueCode(string normalizedEmail)
    {
        var now = DateTimeOffset.UtcNow;
        if (_entries.TryGetValue(normalizedEmail, out var existing))
        {
            var elapsed = now - existing.SentAt;
            if (elapsed.TotalSeconds < CooldownSeconds)
            {
                var remaining = Math.Max(1, (int)Math.Ceiling(CooldownSeconds - elapsed.TotalSeconds));
                return (false, remaining, null);
            }
        }

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var entry = new VerificationEntry(code, now, now.Add(CodeLifetime), 0);
        _entries[normalizedEmail] = entry;
        return (true, 0, code);
    }

    public void Invalidate(string normalizedEmail)
    {
        _entries.TryRemove(normalizedEmail, out _);
    }

    public (bool Valid, string? ErrorCode, string? ErrorMessage) VerifyCode(string normalizedEmail, string? rawCode, bool consume)
    {
        var trimmedCode = (rawCode ?? string.Empty).Trim();
        if (trimmedCode.Length != CodeLength || !trimmedCode.All(char.IsAsciiDigit))
        {
            return (false, "INVALID_EMAIL_CODE", "请输入 6 位数字验证码。");
        }

        if (!_entries.TryGetValue(normalizedEmail, out var entry))
        {
            return (false, "EMAIL_CODE_NOT_FOUND", "请先获取邮箱验证码。");
        }

        var now = DateTimeOffset.UtcNow;
        if (now > entry.ExpiresAt)
        {
            _entries.TryRemove(normalizedEmail, out _);
            return (false, "EMAIL_CODE_EXPIRED", "验证码已过期，请重新获取。");
        }

        if (!CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(trimmedCode),
                System.Text.Encoding.ASCII.GetBytes(entry.Code)))
        {
            var nextAttempts = entry.FailedAttempts + 1;
            if (nextAttempts >= MaxVerifyAttempts)
            {
                _entries.TryRemove(normalizedEmail, out _);
                return (false, "EMAIL_CODE_EXPIRED", "验证码错误次数过多，请重新获取。");
            }

            _entries[normalizedEmail] = entry with { FailedAttempts = nextAttempts };
            return (false, "INVALID_EMAIL_CODE", "邮箱验证码不正确。");
        }

        if (consume)
        {
            _entries.TryRemove(normalizedEmail, out _);
        }

        return (true, null, null);
    }
}
