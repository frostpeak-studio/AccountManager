using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed class WebAuthnService
{
    public const int ChallengeTtlMinutes = 5;

    private sealed record PendingChallenge(
        string ChallengeBase64Url,
        string? UserId,
        string ExpectedType,
        string ExpectedRpId,
        DateTimeOffset ExpiresAt);

    public sealed record VerifiedAttestation(
        string CredentialIdBase64Url,
        string PublicKeyBase64,
        int Algorithm,
        uint SignCount);

    public sealed record VerifiedAssertion(uint NewSignCount);

    private readonly ConcurrentDictionary<string, PendingChallenge> _challenges = new();

    public string IssueChallenge(string? userId, string expectedType, string rpId)
    {
        CleanupExpired();
        var challengeBytes = RandomNumberGenerator.GetBytes(32);
        var challenge = Base64UrlEncode(challengeBytes);
        _challenges[challenge] = new PendingChallenge(
            challenge,
            userId,
            expectedType,
            rpId,
            DateTimeOffset.UtcNow.AddMinutes(ChallengeTtlMinutes));
        return challenge;
    }

    public VerifiedAttestation? VerifyAttestation(
        string? userId,
        string? clientDataJsonBase64Url,
        string? attestationObjectBase64Url,
        string expectedOrigin,
        string expectedRpId,
        out string errorCode,
        out string errorMessage)
    {
        errorCode = "INVALID_PASSKEY";
        errorMessage = "通行密钥注册校验失败。";

        if (string.IsNullOrWhiteSpace(clientDataJsonBase64Url) ||
            string.IsNullOrWhiteSpace(attestationObjectBase64Url))
        {
            errorMessage = "缺少通行密钥验证数据。";
            return null;
        }

        byte[] clientDataBytes;
        byte[] attestationBytes;
        try
        {
            clientDataBytes = Base64UrlDecode(clientDataJsonBase64Url);
            attestationBytes = Base64UrlDecode(attestationObjectBase64Url);
        }
        catch
        {
            errorMessage = "通行密钥编码格式无效。";
            return null;
        }

        if (!ValidateAndConsumeClientData(clientDataBytes, "webauthn.create", userId, expectedOrigin, expectedRpId, out errorCode, out errorMessage))
        {
            return null;
        }

        try
        {
            var reader = new CborReader(attestationBytes, CborConformanceMode.Lax);
            var mapCount = reader.ReadStartMap();
            byte[]? authData = null;

            for (var i = 0; mapCount is null || i < mapCount.Value; i++)
            {
                if (mapCount is null && reader.PeekState() == CborReaderState.EndMap)
                {
                    break;
                }

                var key = reader.ReadTextString();
                if (string.Equals(key, "authData", StringComparison.Ordinal))
                {
                    authData = reader.ReadByteString();
                }
                else
                {
                    reader.SkipValue();
                }
            }
            reader.ReadEndMap();

            if (authData is null || authData.Length < 55)
            {
                errorMessage = "通行密钥凭证数据不完整。";
                return null;
            }

            var rpIdHash = authData.AsSpan(0, 32);
            var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expectedRpId));
            if (!CryptographicOperations.FixedTimeEquals(rpIdHash, expectedHash))
            {
                errorMessage = "通行密钥域名不匹配。";
                return null;
            }

            var flags = authData[32];
            var userPresent = (flags & 0x01) != 0;
            var attestedCredFlag = (flags & 0x40) != 0;
            if (!userPresent || !attestedCredFlag)
            {
                errorMessage = "通行密钥未包含有效身份凭证。";
                return null;
            }

            var signCount = BinaryPrimitives.ReadUInt32BigEndian(authData.AsSpan(33, 4));
            var credIdLength = BinaryPrimitives.ReadUInt16BigEndian(authData.AsSpan(53, 2));
            if (credIdLength == 0 || authData.Length < 55 + credIdLength)
            {
                errorMessage = "通行密钥凭证 ID 无效。";
                return null;
            }

            var credentialIdBytes = authData.AsSpan(55, credIdLength).ToArray();
            var coseKeySpan = authData.AsMemory(55 + credIdLength);

            var (spkiBytes, algorithm) = ParseCosePublicKeyToSpki(coseKeySpan);
            return new VerifiedAttestation(
                Base64UrlEncode(credentialIdBytes),
                Convert.ToBase64String(spkiBytes),
                algorithm,
                signCount);
        }
        catch (Exception)
        {
            errorMessage = "不支持的通行密钥算法或格式。";
            return null;
        }
    }

    public VerifiedAssertion? VerifyAssertion(
        string? clientDataJsonBase64Url,
        string? authenticatorDataBase64Url,
        string? signatureBase64Url,
        string publicKeyBase64,
        int algorithm,
        uint storedSignCount,
        string expectedOrigin,
        string expectedRpId,
        out string errorCode,
        out string errorMessage)
    {
        errorCode = "INVALID_PASSKEY";
        errorMessage = "通行密钥登录校验失败。";

        if (string.IsNullOrWhiteSpace(clientDataJsonBase64Url) ||
            string.IsNullOrWhiteSpace(authenticatorDataBase64Url) ||
            string.IsNullOrWhiteSpace(signatureBase64Url))
        {
            errorMessage = "缺少通行密钥签名数据。";
            return null;
        }

        byte[] clientDataBytes;
        byte[] authData;
        byte[] signature;
        byte[] spkiBytes;
        try
        {
            clientDataBytes = Base64UrlDecode(clientDataJsonBase64Url);
            authData = Base64UrlDecode(authenticatorDataBase64Url);
            signature = Base64UrlDecode(signatureBase64Url);
            spkiBytes = Convert.FromBase64String(publicKeyBase64);
        }
        catch
        {
            errorMessage = "通行密钥响应数据格式无效。";
            return null;
        }

        if (!ValidateAndConsumeClientData(clientDataBytes, "webauthn.get", expectedUserId: null, expectedOrigin, expectedRpId, out errorCode, out errorMessage))
        {
            return null;
        }

        if (authData.Length < 37)
        {
            errorMessage = "验证器数据不完整。";
            return null;
        }

        var rpIdHash = authData.AsSpan(0, 32);
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expectedRpId));
        if (!CryptographicOperations.FixedTimeEquals(rpIdHash, expectedHash))
        {
            errorMessage = "通行密钥域名校验失败。";
            return null;
        }

        var flags = authData[32];
        if ((flags & 0x01) == 0)
        {
            errorMessage = "未检测到用户验证确认。";
            return null;
        }

        var newSignCount = BinaryPrimitives.ReadUInt32BigEndian(authData.AsSpan(33, 4));
        if (storedSignCount > 0 && newSignCount > 0 && newSignCount <= storedSignCount)
        {
            errorMessage = "通行密钥签名计数器异常，请更换或重新创建密钥。";
            return null;
        }

        var clientDataHash = SHA256.HashData(clientDataBytes);
        var signedPayload = new byte[authData.Length + clientDataHash.Length];
        Buffer.BlockCopy(authData, 0, signedPayload, 0, authData.Length);
        Buffer.BlockCopy(clientDataHash, 0, signedPayload, authData.Length, clientDataHash.Length);

        bool verified;
        try
        {
            if (algorithm == -7)
            {
                using var ecdsa = ECDsa.Create();
                ecdsa.ImportSubjectPublicKeyInfo(spkiBytes, out _);
                verified = ecdsa.VerifyData(signedPayload, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            }
            else if (algorithm == -257)
            {
                using var rsa = RSA.Create();
                rsa.ImportSubjectPublicKeyInfo(spkiBytes, out _);
                verified = rsa.VerifyData(signedPayload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            else
            {
                verified = false;
            }
        }
        catch
        {
            verified = false;
        }

        if (!verified)
        {
            errorMessage = "通行密钥签名验证未通过。";
            return null;
        }

        return new VerifiedAssertion(newSignCount);
    }

    private bool ValidateAndConsumeClientData(
        byte[] clientDataBytes,
        string expectedType,
        string? expectedUserId,
        string expectedOrigin,
        string expectedRpId,
        out string errorCode,
        out string errorMessage)
    {
        errorCode = "INVALID_PASSKEY";
        errorMessage = "通行密钥验证失败。";

        try
        {
            using var doc = JsonDocument.Parse(clientDataBytes);
            var root = doc.RootElement;
            var type = root.GetProperty("type").GetString();
            var challenge = root.GetProperty("challenge").GetString();
            var origin = root.GetProperty("origin").GetString();

            if (!string.Equals(type, expectedType, StringComparison.Ordinal))
            {
                errorMessage = "通行密钥操作类型不匹配。";
                return false;
            }

            if (string.IsNullOrWhiteSpace(challenge) || !_challenges.TryRemove(challenge, out var pending))
            {
                errorCode = "PASSKEY_CHALLENGE_EXPIRED";
                errorMessage = "通行密钥验证已超时，请重试。";
                return false;
            }

            if (pending.ExpiresAt <= DateTimeOffset.UtcNow ||
                !string.Equals(pending.ExpectedType, expectedType, StringComparison.Ordinal) ||
                !string.Equals(pending.ExpectedRpId, expectedRpId, StringComparison.OrdinalIgnoreCase) ||
                (expectedUserId is not null && !string.Equals(pending.UserId, expectedUserId, StringComparison.Ordinal)))
            {
                errorCode = "PASSKEY_CHALLENGE_EXPIRED";
                errorMessage = "通行密钥验证状态无效，请重试。";
                return false;
            }

            if (string.IsNullOrWhiteSpace(origin) || !IsOriginCompatible(origin, expectedOrigin, expectedRpId))
            {
                errorMessage = "当前访问来源与通行密钥域名不一致。";
                return false;
            }

            return true;
        }
        catch
        {
            errorMessage = "无法解析通行密钥客户端数据。";
            return false;
        }
    }

    private static bool IsOriginCompatible(string actualOrigin, string expectedOrigin, string expectedRpId)
    {
        if (string.Equals(actualOrigin, expectedOrigin, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Uri.TryCreate(actualOrigin, UriKind.Absolute, out var actualUri) &&
               string.Equals(actualUri.Host, expectedRpId, StringComparison.OrdinalIgnoreCase);
    }

    private static (byte[] SpkiBytes, int Algorithm) ParseCosePublicKeyToSpki(ReadOnlyMemory<byte> coseMemory)
    {
        var reader = new CborReader(coseMemory, CborConformanceMode.Lax);
        var count = reader.ReadStartMap();

        int? kty = null;
        int? alg = null;
        int? crv = null;
        byte[]? x = null;
        byte[]? y = null;
        byte[]? n = null;
        byte[]? e = null;

        for (var i = 0; count is null || i < count.Value; i++)
        {
            if (count is null && reader.PeekState() == CborReaderState.EndMap)
            {
                break;
            }

            var label = reader.ReadInt32();
            switch (label)
            {
                case 1:
                    kty = reader.ReadInt32();
                    break;
                case 3:
                    alg = reader.ReadInt32();
                    break;
                case -1:
                    if (kty == 3) n = reader.ReadByteString();
                    else crv = reader.ReadInt32();
                    break;
                case -2:
                    if (kty == 3) e = reader.ReadByteString();
                    else x = reader.ReadByteString();
                    break;
                case -3:
                    y = reader.ReadByteString();
                    break;
                default:
                    reader.SkipValue();
                    break;
            }
        }
        reader.ReadEndMap();

        if (kty == 2 && alg == -7 && crv == 1 && x is not null && y is not null)
        {
            using var ecdsa = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = x, Y = y }
            });
            return (ecdsa.ExportSubjectPublicKeyInfo(), -7);
        }

        if (kty == 3 && alg == -257 && n is not null && e is not null)
        {
            using var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = n, Exponent = e });
            return (rsa.ExportSubjectPublicKeyInfo(), -257);
        }

        throw new NotSupportedException("Unsupported COSE key algorithm.");
    }

    public static string Base64UrlEncode(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static byte[] Base64UrlDecode(string base64Url)
    {
        var padded = base64Url.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }

    private void CleanupExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kvp in _challenges)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                _challenges.TryRemove(kvp.Key, out _);
            }
        }
    }
}
