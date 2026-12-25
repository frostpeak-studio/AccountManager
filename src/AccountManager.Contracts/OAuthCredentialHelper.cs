using System.Security.Cryptography;

namespace AccountManager.Contracts;

public static class OAuthCredentialHelper
{
    public static string GenerateOAuthClientId()
    {
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        return $"fp_{Convert.ToHexString(bytes).ToLowerInvariant()}";
    }

    public static string GenerateOAuthClientSecret()
    {
        Span<byte> bytes = stackalloc byte[24];
        RandomNumberGenerator.Fill(bytes);
        return "fps_" + ToBase64Url(bytes);
    }

    private static string ToBase64Url(ReadOnlySpan<byte> data) =>
        Convert.ToBase64String(data)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
