using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed partial class OidcKeyService : IDisposable
{
    public sealed record JwkDto(
        [property: JsonPropertyName("kty")] string Kty,
        [property: JsonPropertyName("use")] string Use,
        [property: JsonPropertyName("alg")] string Alg,
        [property: JsonPropertyName("kid")] string Kid,
        [property: JsonPropertyName("n")] string N,
        [property: JsonPropertyName("e")] string E);

    public sealed record JwksResponse(
        [property: JsonPropertyName("keys")] JwkDto[] Keys);

    internal sealed record PersistedKeyData(string KeyId, string PrivateKeyPkcs8Base64);

    [JsonSourceGenerationOptions(WriteIndented = true)]
    [JsonSerializable(typeof(PersistedKeyData))]
    private sealed partial class OidcKeyJsonContext : JsonSerializerContext;

    private readonly RSA _rsa;
    private readonly string _keyId;
    private readonly string _modulusB64Url;
    private readonly string _exponentB64Url;

    public OidcKeyService(string keyFilePath)
    {
        var loaded = LoadOrCreateKey(keyFilePath);
        _keyId = loaded.KeyId;
        _rsa = loaded.Rsa;

        var pub = _rsa.ExportParameters(includePrivateParameters: false);
        _modulusB64Url = WebAuthnService.Base64UrlEncode(pub.Modulus!);
        _exponentB64Url = WebAuthnService.Base64UrlEncode(pub.Exponent!);
    }

    public JwksResponse GetJwks() => new(
        [
            new JwkDto("RSA", "sig", "RS256", _keyId, _modulusB64Url, _exponentB64Url)
        ]);

    public static bool HasScope(string? scopeString, string targetScope)
    {
        if (string.IsNullOrWhiteSpace(scopeString))
        {
            return false;
        }

        return scopeString
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(s => string.Equals(s, targetScope, StringComparison.OrdinalIgnoreCase));
    }

    public string CreateIdToken(
        string issuer,
        UserRecord user,
        string clientId,
        string scope,
        string? nonce,
        DateTimeOffset authTime,
        int lifetimeSeconds = 3600,
        string? acr = null,
        IReadOnlyList<string>? amr = null)
    {
        var now = DateTimeOffset.UtcNow;
        byte[] headerBytes;
        using (var headerStream = new MemoryStream())
        {
            using (var writer = new Utf8JsonWriter(headerStream))
            {
                writer.WriteStartObject();
                writer.WriteString("alg", "RS256");
                writer.WriteString("typ", "JWT");
                writer.WriteString("kid", _keyId);
                writer.WriteEndObject();
            }
            headerBytes = headerStream.ToArray();
        }

        byte[] payloadBytes;
        using (var payloadStream = new MemoryStream())
        {
            using (var writer = new Utf8JsonWriter(payloadStream))
            {
                writer.WriteStartObject();
                writer.WriteString("iss", issuer.TrimEnd('/'));
                writer.WriteString("sub", user.Id);
                writer.WriteString("aud", clientId);
                writer.WriteNumber("iat", now.ToUnixTimeSeconds());
                writer.WriteNumber("exp", now.AddSeconds(lifetimeSeconds).ToUnixTimeSeconds());
                writer.WriteNumber("auth_time", authTime.ToUnixTimeSeconds());

                if (!string.IsNullOrWhiteSpace(nonce))
                {
                    writer.WriteString("nonce", nonce);
                }

                if (!string.IsNullOrWhiteSpace(acr))
                {
                    writer.WriteString("acr", acr.Trim());
                }

                if (amr is { Count: > 0 })
                {
                    writer.WriteStartArray("amr");
                    foreach (var method in amr)
                    {
                        writer.WriteStringValue(method);
                    }
                    writer.WriteEndArray();
                }

                if (HasScope(scope, "profile"))
                {
                    if (user.FullNameDisplay != "-")
                    {
                        writer.WriteString("name", user.FullNameDisplay);
                    }
                    if (!string.IsNullOrWhiteSpace(user.FirstName))
                    {
                        writer.WriteString("given_name", user.FirstName);
                    }
                    if (!string.IsNullOrWhiteSpace(user.MiddleName))
                    {
                        writer.WriteString("middle_name", user.MiddleName);
                    }
                    if (!string.IsNullOrWhiteSpace(user.LastName))
                    {
                        writer.WriteString("family_name", user.LastName);
                    }
                    if (!string.IsNullOrWhiteSpace(user.Username))
                    {
                        writer.WriteString("preferred_username", user.Username);
                    }
                    if (!string.IsNullOrWhiteSpace(user.Gender))
                    {
                        writer.WriteString("gender", user.Gender);
                    }
                    if (!string.IsNullOrWhiteSpace(user.BirthDate))
                    {
                        writer.WriteString("birthdate", user.BirthDate);
                    }
                    writer.WriteString("locale", user.PreferredLanguage);
                }

                if (HasScope(scope, "email") && !string.IsNullOrWhiteSpace(user.Email))
                {
                    writer.WriteString("email", user.Email);
                    writer.WriteBoolean("email_verified", true);
                }

                writer.WriteEndObject();
            }
            payloadBytes = payloadStream.ToArray();
        }

        var headerB64 = WebAuthnService.Base64UrlEncode(headerBytes);
        var payloadB64 = WebAuthnService.Base64UrlEncode(payloadBytes);
        var signingInput = $"{headerB64}.{payloadB64}";

        var signature = _rsa.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        var sigB64 = WebAuthnService.Base64UrlEncode(signature);

        return $"{signingInput}.{sigB64}";
    }

    public (bool Valid, string? Subject, string? ErrorMessage) ValidateIdTokenHint(string? idTokenHint)
    {
        if (string.IsNullOrWhiteSpace(idTokenHint))
        {
            return (false, null, "id_token_hint 不能为空。");
        }

        var parts = idTokenHint.Trim().Split('.');
        if (parts.Length != 3 ||
            string.IsNullOrWhiteSpace(parts[0]) ||
            string.IsNullOrWhiteSpace(parts[1]) ||
            string.IsNullOrWhiteSpace(parts[2]))
        {
            return (false, null, "id_token_hint 格式无效。");
        }

        try
        {
            var headerJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[0]));
            using var headerDoc = JsonDocument.Parse(headerJson);
            if (!headerDoc.RootElement.TryGetProperty("alg", out var algProp) ||
                !string.Equals(algProp.GetString(), "RS256", StringComparison.Ordinal))
            {
                return (false, null, "id_token_hint 签名算法不受支持。");
            }

            var sigBytes = Base64UrlDecode(parts[2]);
            var signingInput = Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}");
            if (!_rsa.VerifyData(signingInput, sigBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            {
                return (false, null, "id_token_hint 签名验证失败。");
            }

            var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
            using var payloadDoc = JsonDocument.Parse(payloadJson);
            if (!payloadDoc.RootElement.TryGetProperty("sub", out var subProp) ||
                subProp.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(subProp.GetString()))
            {
                return (false, null, "id_token_hint 缺少有效的 sub 声明。");
            }

            return (true, subProp.GetString()!.Trim(), null);
        }
        catch
        {
            return (false, null, "id_token_hint 解析或验证失败。");
        }
    }

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
            case 0: break;
            default: throw new FormatException("Invalid Base64Url length.");
        }
        return Convert.FromBase64String(padded);
    }

    public void Dispose()
    {
        _rsa.Dispose();
    }

    private static (string KeyId, RSA Rsa) LoadOrCreateKey(string keyFilePath)
    {
        if (File.Exists(keyFilePath))
        {
            try
            {
                var json = File.ReadAllText(keyFilePath);
                var data = JsonSerializer.Deserialize(json, OidcKeyJsonContext.Default.PersistedKeyData);
                if (data is not null &&
                    !string.IsNullOrWhiteSpace(data.KeyId) &&
                    !string.IsNullOrWhiteSpace(data.PrivateKeyPkcs8Base64))
                {
                    var rsa = RSA.Create();
                    rsa.ImportPkcs8PrivateKey(Convert.FromBase64String(data.PrivateKeyPkcs8Base64), out _);
                    return (data.KeyId, rsa);
                }
            }
            catch
            {

            }
        }

        var newRsa = RSA.Create(2048);
        var pub = newRsa.ExportParameters(includePrivateParameters: false);
        var thumbprint = SHA256.HashData(pub.Modulus!);
        var keyId = $"fpk_{Convert.ToHexStringLower(thumbprint.AsSpan(0, 8))}";
        var pkcs8Base64 = Convert.ToBase64String(newRsa.ExportPkcs8PrivateKey());

        var dir = Path.GetDirectoryName(keyFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(
            keyFilePath,
            JsonSerializer.Serialize(new PersistedKeyData(keyId, pkcs8Base64), OidcKeyJsonContext.Default.PersistedKeyData));

        return (keyId, newRsa);
    }
}
