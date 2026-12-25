using System.Security.Cryptography;
using System.Text;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public static class TotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int TimeStepSeconds = 30;
    private const int CodeDigits = 6;

    public static string GenerateSecret(int byteLength = 20)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return ToBase32(bytes);
    }

    public static string FormatManualKey(string base32Secret)
    {
        var normalized = NormalizeBase32(base32Secret);
        var parts = new List<string>();
        for (var i = 0; i < normalized.Length; i += 4)
        {
            parts.Add(normalized.Substring(i, Math.Min(4, normalized.Length - i)));
        }

        return string.Join(' ', parts);
    }

    public static string BuildOtpAuthUri(string accountLabel, string base32Secret, string issuer = "FrostPeak")
    {
        var encodedIssuer = Uri.EscapeDataString(issuer);
        var encodedLabel = Uri.EscapeDataString($"{issuer}:{accountLabel}");
        return $"otpauth://totp/{encodedLabel}?secret={Uri.EscapeDataString(NormalizeBase32(base32Secret))}&issuer={encodedIssuer}&digits={CodeDigits}&period={TimeStepSeconds}";
    }

    public static bool VerifyCode(string? base32Secret, string? rawCode, DateTimeOffset? now = null)
    {
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(rawCode))
        {
            return false;
        }

        var trimmed = rawCode.Trim();
        if (trimmed.Length != CodeDigits || !trimmed.All(char.IsAsciiDigit))
        {
            return false;
        }

        byte[] secretBytes;
        try
        {
            secretBytes = FromBase32(base32Secret);
        }
        catch
        {
            return false;
        }

        if (secretBytes.Length == 0)
        {
            return false;
        }

        var unixSeconds = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var currentStep = unixSeconds / TimeStepSeconds;

        for (long offset = -1; offset <= 1; offset++)
        {
            var expected = ComputeTotp(secretBytes, currentStep + offset);
            if (CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expected),
                Encoding.ASCII.GetBytes(trimmed)))
            {
                return true;
            }
        }

        return false;
    }

    private static string ComputeTotp(byte[] secret, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        for (var i = 7; i >= 0; i--)
        {
            counterBytes[i] = (byte)(counter & 0xff);
            counter >>= 8;
        }

        Span<byte> hash = stackalloc byte[20];
        using var hmac = new HMACSHA1(secret);
        hmac.TryComputeHash(counterBytes, hash, out _);

        var offset = hash[^1] & 0x0f;
        var binary =
            ((hash[offset] & 0x7f) << 24) |
            ((hash[offset + 1] & 0xff) << 16) |
            ((hash[offset + 2] & 0xff) << 8) |
            (hash[offset + 3] & 0xff);

        var otp = binary % 1_000_000;
        return otp.ToString("D6");
    }

    private static string NormalizeBase32(string secret) =>
        new(secret.Trim().ToUpperInvariant().Where(c => Base32Alphabet.Contains(c)).ToArray());

    private static string ToBase32(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                sb.Append(Base32Alphabet[(buffer >> bitsLeft) & 0x1f]);
            }
        }

        if (bitsLeft > 0)
        {
            sb.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1f]);
        }

        return sb.ToString();
    }

    private static byte[] FromBase32(string input)
    {
        var clean = NormalizeBase32(input);
        var bytes = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (var c in clean)
        {
            var val = Base32Alphabet.IndexOf(c);
            if (val < 0)
            {
                throw new FormatException("Invalid Base32 character.");
            }

            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                bytes.Add((byte)((buffer >> bitsLeft) & 0xff));
            }
        }

        return bytes.ToArray();
    }
}
