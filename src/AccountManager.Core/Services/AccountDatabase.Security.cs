using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed record PasskeyRecord(
    string Id,
    string UserId,
    string CredentialId,
    string PublicKey,
    int Algorithm,
    uint SignCount,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt);

public sealed record SessionRecord(
    string Id,
    string UserId,
    string DeviceType,
    string DeviceName,
    string? IpAddress,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActiveAt);

public sealed record SecurityEventRecord(
    string Id,
    string UserId,
    string EventType,
    string? DeviceType,
    string? Detail,
    DateTimeOffset CreatedAt);

public sealed record UserSecuritySettings(
    bool TwoStepEnabled,
    DateTimeOffset? TwoStepEnabledAt,
    bool AuthenticatorEnabled,
    DateTimeOffset? AuthenticatorAddedAt);

public sealed partial class AccountDatabase
{
    public const int MaxSecurityLabelLength = 64;
    public const int SecurityEventRetentionDays = 30;

    private static string GetSecurityEventsCutoffIso() =>
        DateTimeOffset.UtcNow.AddDays(-SecurityEventRetentionDays).ToString("O", CultureInfo.InvariantCulture);

    public void RecordSecurityEvent(string userId, string eventType, string? deviceType = null, string? detail = null)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(eventType))
        {
            return;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO security_events (id, user_id, event_type, device_type, detail, created_at)
            VALUES ($id, $userId, $eventType, $deviceType, $detail, $createdAt);
            """;
        cmd.Parameters.AddWithValue("$id", Guid.CreateVersion7().ToString());
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$eventType", eventType);
        cmd.Parameters.AddWithValue("$deviceType", (object?)NormalizeOptionalField(deviceType) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$detail", (object?)NormalizeOptionalField(detail) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();

        PruneExpiredSecurityEvents(connection);
    }

    public int GetSecurityEventsCount(string userId)
    {
        using var connection = OpenConnection();
        PruneExpiredSecurityEvents(connection, userId);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM security_events WHERE user_id = $userId AND created_at >= $cutoff;";
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$cutoff", GetSecurityEventsCutoffIso());
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public IReadOnlyList<SecurityEventRecord> GetSecurityEvents(string userId, int limit = 100)
    {
        using var connection = OpenConnection();
        PruneExpiredSecurityEvents(connection, userId);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, event_type, device_type, detail, created_at
            FROM security_events
            WHERE user_id = $userId AND created_at >= $cutoff
            ORDER BY created_at DESC
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$cutoff", GetSecurityEventsCutoffIso());
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));

        var list = new List<SecurityEventRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new SecurityEventRecord(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                ParseIsoTimestamp(reader.GetString(5))));
        }

        return list;
    }

    private static void PruneExpiredSecurityEvents(SqliteConnection connection, string? userId = null)
    {
        using var pruneCmd = connection.CreateCommand();
        if (string.IsNullOrWhiteSpace(userId))
        {
            pruneCmd.CommandText = "DELETE FROM security_events WHERE created_at < $cutoff;";
        }
        else
        {
            pruneCmd.CommandText = "DELETE FROM security_events WHERE user_id = $userId AND created_at < $cutoff;";
            pruneCmd.Parameters.AddWithValue("$userId", userId);
        }
        pruneCmd.Parameters.AddWithValue("$cutoff", GetSecurityEventsCutoffIso());
        pruneCmd.ExecuteNonQuery();
    }

    public UserSecuritySettings GetUserSecuritySettings(string userId)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT two_step_enabled, two_step_enabled_at, totp_secret, totp_enabled_at
            FROM users
            WHERE id = $id
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", userId);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return new UserSecuritySettings(false, null, false, null);
        }

        var twoStepEnabled = !reader.IsDBNull(0) && reader.GetInt64(0) == 1;
        var twoStepAt = reader.IsDBNull(1) ? (DateTimeOffset?)null : ParseIsoTimestamp(reader.GetString(1));
        var hasTotp = !reader.IsDBNull(2) && !string.IsNullOrWhiteSpace(reader.GetString(2));
        var totpAt = reader.IsDBNull(3) ? (DateTimeOffset?)null : ParseIsoTimestamp(reader.GetString(3));
        return new UserSecuritySettings(twoStepEnabled, twoStepAt, hasTotp, totpAt);
    }

    public UserSecuritySettings SetTwoStepEnabled(string userId, bool enabled)
    {
        var now = enabled ? DateTimeOffset.UtcNow : (DateTimeOffset?)null;
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE users
            SET two_step_enabled = $enabled,
                two_step_enabled_at = $enabledAt
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
        cmd.Parameters.AddWithValue("$enabledAt", now.HasValue ? now.Value.ToString("O", CultureInfo.InvariantCulture) : DBNull.Value);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();

        return GetUserSecuritySettings(userId);
    }

    public string? GetTotpSecret(string userId)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT totp_secret FROM users WHERE id = $id LIMIT 1;";
        cmd.Parameters.AddWithValue("$id", userId);
        return cmd.ExecuteScalar() as string;
    }

    public UserSecuritySettings EnableTotp(string userId, string base32Secret)
    {
        var nowText = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE users
            SET totp_secret = $secret,
                totp_enabled_at = $enabledAt
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$secret", base32Secret);
        cmd.Parameters.AddWithValue("$enabledAt", nowText);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();

        return GetUserSecuritySettings(userId);
    }

    public UserSecuritySettings DisableTotp(string userId)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE users
            SET totp_secret = NULL,
                totp_enabled_at = NULL
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();

        return GetUserSecuritySettings(userId);
    }

    public SessionRecord CreateSession(string userId, string deviceType, string? ipAddress, string? userAgent)
    {
        var sessionId = Guid.CreateVersion7().ToString();
        var now = DateTimeOffset.UtcNow;
        var nowText = now.ToString("O", CultureInfo.InvariantCulture);
        var normalizedType = string.IsNullOrWhiteSpace(deviceType) ? "Unknown" : deviceType;
        var defaultName = normalizedType;

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO user_sessions (id, user_id, device_type, device_name, user_agent, ip_address, created_at, last_active_at, revoked_at)
            VALUES ($id, $userId, $deviceType, $deviceName, $userAgent, $ipAddress, $createdAt, $lastActiveAt, NULL);
            """;
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$deviceType", normalizedType);
        cmd.Parameters.AddWithValue("$deviceName", defaultName);
        cmd.Parameters.AddWithValue("$userAgent", (object?)NormalizeOptionalField(userAgent) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$ipAddress", (object?)NormalizeOptionalField(ipAddress) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$createdAt", nowText);
        cmd.Parameters.AddWithValue("$lastActiveAt", nowText);
        cmd.ExecuteNonQuery();

        return new SessionRecord(sessionId, userId, normalizedType, defaultName, ipAddress, now, now);
    }

    public bool IsSessionActive(string userId, string sessionId)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT last_active_at
            FROM user_sessions
            WHERE id = $id AND user_id = $userId AND revoked_at IS NULL
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.Parameters.AddWithValue("$userId", userId);

        if (cmd.ExecuteScalar() is not string lastActiveText)
        {
            return false;
        }

        var lastActive = ParseIsoTimestamp(lastActiveText);
        if ((DateTimeOffset.UtcNow - lastActive).TotalSeconds >= 60)
        {
            using var touchCmd = connection.CreateCommand();
            touchCmd.CommandText = "UPDATE user_sessions SET last_active_at = $now WHERE id = $id;";
            touchCmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            touchCmd.Parameters.AddWithValue("$id", sessionId);
            touchCmd.ExecuteNonQuery();
        }

        return true;
    }

    public IReadOnlyList<SessionRecord> GetActiveSessions(string userId)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, device_type, device_name, ip_address, created_at, last_active_at
            FROM user_sessions
            WHERE user_id = $userId AND revoked_at IS NULL
            ORDER BY last_active_at DESC;
            """;
        cmd.Parameters.AddWithValue("$userId", userId);

        var list = new List<SessionRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new SessionRecord(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                ParseIsoTimestamp(reader.GetString(5)),
                ParseIsoTimestamp(reader.GetString(6))));
        }

        return list;
    }

    public (bool Success, string? ErrorCode, string? ErrorMessage, SessionRecord? Session) RenameSession(
        string userId,
        string sessionId,
        string? rawName)
    {
        var name = NormalizeOptionalField(rawName);
        if (name is null)
        {
            return (false, "MISSING_DEVICE_NAME", "请输入设备名称。", null);
        }

        if (name.Length > MaxSecurityLabelLength)
        {
            return (false, "DEVICE_NAME_TOO_LONG", "设备名称不能超过 64 个字符。", null);
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE user_sessions
            SET device_name = $name
            WHERE id = $id AND user_id = $userId AND revoked_at IS NULL;
            """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.Parameters.AddWithValue("$userId", userId);
        if (cmd.ExecuteNonQuery() != 1)
        {
            return (false, "NOT_FOUND", "设备会话不存在或已失效。", null);
        }

        var updated = GetActiveSessions(userId).FirstOrDefault(s => s.Id == sessionId);
        return (true, null, null, updated);
    }

    public SessionRecord? RevokeSession(string userId, string sessionId)
    {
        var existing = GetActiveSessions(userId).FirstOrDefault(s => s.Id == sessionId);
        if (existing is null)
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE user_sessions
            SET revoked_at = $revokedAt
            WHERE id = $id AND user_id = $userId AND revoked_at IS NULL;
            """;
        cmd.Parameters.AddWithValue("$revokedAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.ExecuteNonQuery();

        return existing;
    }

    public (bool Success, string? ErrorCode, string? ErrorMessage, PasskeyRecord? Passkey) AddPasskey(
        string userId,
        string credentialId,
        string publicKey,
        int algorithm,
        uint signCount,
        string? rawName)
    {
        var name = NormalizeOptionalField(rawName) ?? "Passkey";
        if (name.Length > MaxSecurityLabelLength)
        {
            return (false, "PASSKEY_NAME_TOO_LONG", "通行密钥名称不能超过 64 个字符。", null);
        }

        var id = Guid.CreateVersion7().ToString();
        var now = DateTimeOffset.UtcNow;
        var nowText = now.ToString("O", CultureInfo.InvariantCulture);

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO user_passkeys (id, user_id, credential_id, public_key, algorithm, sign_count, name, created_at, last_used_at)
            VALUES ($id, $userId, $credentialId, $publicKey, $algorithm, $signCount, $name, $createdAt, NULL);
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$credentialId", credentialId);
        cmd.Parameters.AddWithValue("$publicKey", publicKey);
        cmd.Parameters.AddWithValue("$algorithm", algorithm);
        cmd.Parameters.AddWithValue("$signCount", (long)signCount);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$createdAt", nowText);
        cmd.ExecuteNonQuery();

        return (true, null, null, new PasskeyRecord(id, userId, credentialId, publicKey, algorithm, signCount, name, now, null));
    }

    public IReadOnlyList<PasskeyRecord> GetPasskeys(string userId)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, credential_id, public_key, algorithm, sign_count, name, created_at, last_used_at
            FROM user_passkeys
            WHERE user_id = $userId
            ORDER BY created_at DESC;
            """;
        cmd.Parameters.AddWithValue("$userId", userId);

        var list = new List<PasskeyRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(ReadPasskeyRecord(reader));
        }

        return list;
    }

    public PasskeyRecord? GetPasskeyByCredentialId(string credentialId)
    {
        if (string.IsNullOrWhiteSpace(credentialId))
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, credential_id, public_key, algorithm, sign_count, name, created_at, last_used_at
            FROM user_passkeys
            WHERE credential_id = $credId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$credId", credentialId);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadPasskeyRecord(reader) : null;
    }

    public void UpdatePasskeyUsage(string passkeyId, uint newSignCount)
    {
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE user_passkeys
            SET sign_count = $signCount,
                last_used_at = $lastUsedAt
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$signCount", (long)newSignCount);
        cmd.Parameters.AddWithValue("$lastUsedAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$id", passkeyId);
        cmd.ExecuteNonQuery();
    }

    public (bool Success, string? ErrorCode, string? ErrorMessage, PasskeyRecord? Passkey) RenamePasskey(
        string userId,
        string passkeyId,
        string? rawName)
    {
        var name = NormalizeOptionalField(rawName);
        if (name is null)
        {
            return (false, "MISSING_PASSKEY_NAME", "请输入通行密钥名称。", null);
        }

        if (name.Length > MaxSecurityLabelLength)
        {
            return (false, "PASSKEY_NAME_TOO_LONG", "通行密钥名称不能超过 64 个字符。", null);
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE user_passkeys
            SET name = $name
            WHERE id = $id AND user_id = $userId;
            """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$id", passkeyId);
        cmd.Parameters.AddWithValue("$userId", userId);
        if (cmd.ExecuteNonQuery() != 1)
        {
            return (false, "NOT_FOUND", "通行密钥不存在。", null);
        }

        var updated = GetPasskeys(userId).FirstOrDefault(p => p.Id == passkeyId);
        return (true, null, null, updated);
    }

    public UserRecord? FindUserByIdentifier(string? rawIdentifier)
    {
        var identifier = rawIdentifier?.Trim();
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, created_at, is_admin
            FROM users
            WHERE LOWER(username) = LOWER($identifier) OR LOWER(email) = LOWER($identifier)
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$identifier", identifier);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadUserRecord(reader, createdAtOrdinal: 9, isAdminOrdinal: 10) : null;
    }

    public UserRecord? FindUserByLoginHint(string? rawHint)
    {
        var hint = rawHint?.Trim();
        if (string.IsNullOrWhiteSpace(hint))
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, created_at, is_admin
            FROM users
            WHERE id = $hint OR LOWER(username) = LOWER($hint) OR LOWER(email) = LOWER($hint)
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$hint", hint);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadUserRecord(reader, createdAtOrdinal: 9, isAdminOrdinal: 10) : null;
    }

    public SessionRecord? GetActiveSession(string userId, string sessionId)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, device_type, device_name, ip_address, created_at, last_active_at
            FROM user_sessions
            WHERE id = $id AND user_id = $userId AND revoked_at IS NULL
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", sessionId);
        cmd.Parameters.AddWithValue("$userId", userId);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new SessionRecord(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            ParseIsoTimestamp(reader.GetString(5)),
            ParseIsoTimestamp(reader.GetString(6)));
    }

    public PasskeyRecord? DeletePasskey(string userId, string passkeyId)
    {
        var existing = GetPasskeys(userId).FirstOrDefault(p => p.Id == passkeyId);
        if (existing is null)
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM user_passkeys WHERE id = $id AND user_id = $userId;";
        cmd.Parameters.AddWithValue("$id", passkeyId);
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.ExecuteNonQuery();

        return existing;
    }

    private static PasskeyRecord ReadPasskeyRecord(SqliteDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetInt32(4),
            (uint)reader.GetInt64(5),
            reader.GetString(6),
            ParseIsoTimestamp(reader.GetString(7)),
            reader.IsDBNull(8) ? null : ParseIsoTimestamp(reader.GetString(8)));

    private static DateTimeOffset ParseIsoTimestamp(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    public (bool IsNewDevice, string DeviceToken) EnsureKnownDevice(
        string userId,
        string? existingDeviceToken,
        string deviceType)
    {
        var normalizedType = string.IsNullOrWhiteSpace(deviceType) ? "Unknown" : deviceType.Trim();
        var trimmedCookie = existingDeviceToken?.Trim();
        var hasValidCookie = !string.IsNullOrWhiteSpace(trimmedCookie) &&
                             trimmedCookie.Length is >= 24 and <= 128;
        var rawToken = hasValidCookie
            ? trimmedCookie!
            : $"fpdev_{WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(24))}";
        var tokenHash = HashDeviceToken(rawToken);
        var nowText = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        using var connection = OpenConnection();
        if (hasValidCookie)
        {
            using var checkCmd = connection.CreateCommand();
            checkCmd.CommandText = """
                SELECT id
                FROM user_known_devices
                WHERE user_id = $userId AND device_token_hash = $hash
                LIMIT 1;
                """;
            checkCmd.Parameters.AddWithValue("$userId", userId);
            checkCmd.Parameters.AddWithValue("$hash", tokenHash);
            if (checkCmd.ExecuteScalar() is string existingId)
            {
                using var touchCmd = connection.CreateCommand();
                touchCmd.CommandText = """
                    UPDATE user_known_devices
                    SET device_type = $deviceType, last_seen_at = $lastSeenAt
                    WHERE id = $id;
                    """;
                touchCmd.Parameters.AddWithValue("$deviceType", normalizedType);
                touchCmd.Parameters.AddWithValue("$lastSeenAt", nowText);
                touchCmd.Parameters.AddWithValue("$id", existingId);
                touchCmd.ExecuteNonQuery();

                return (false, rawToken);
            }
        }

        using var insertCmd = connection.CreateCommand();
        insertCmd.CommandText = """
            INSERT INTO user_known_devices (id, user_id, device_token_hash, device_type, created_at, last_seen_at)
            VALUES ($id, $userId, $hash, $deviceType, $createdAt, $lastSeenAt)
            ON CONFLICT(user_id, device_token_hash) DO UPDATE SET
                device_type = excluded.device_type,
                last_seen_at = excluded.last_seen_at;
            """;
        insertCmd.Parameters.AddWithValue("$id", Guid.CreateVersion7().ToString());
        insertCmd.Parameters.AddWithValue("$userId", userId);
        insertCmd.Parameters.AddWithValue("$hash", tokenHash);
        insertCmd.Parameters.AddWithValue("$deviceType", normalizedType);
        insertCmd.Parameters.AddWithValue("$createdAt", nowText);
        insertCmd.Parameters.AddWithValue("$lastSeenAt", nowText);
        insertCmd.ExecuteNonQuery();

        return (true, rawToken);
    }

    public UserNotificationPreferences GetUserNotificationPreferences(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new UserNotificationPreferences(true, true, true, true);
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT notify_login, notify_logout, notify_oauth, notify_security
            FROM users
            WHERE id = $userId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$userId", userId);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return new UserNotificationPreferences(true, true, true, true);
        }

        return new UserNotificationPreferences(
            Login: reader.IsDBNull(0) || reader.GetInt64(0) != 0,
            Logout: reader.IsDBNull(1) || reader.GetInt64(1) != 0,
            OAuthAuthorize: reader.IsDBNull(2) || reader.GetInt64(2) != 0,
            SecurityChange: reader.IsDBNull(3) || reader.GetInt64(3) != 0);
    }

    public UserNotificationPreferences UpdateUserNotificationPreferences(string userId, UserNotificationPreferences prefs)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return prefs;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE users
            SET notify_login = $login,
                notify_logout = $logout,
                notify_oauth = $oauth,
                notify_security = $security
            WHERE id = $userId;
            """;
        cmd.Parameters.AddWithValue("$login", prefs.Login ? 1 : 0);
        cmd.Parameters.AddWithValue("$logout", prefs.Logout ? 1 : 0);
        cmd.Parameters.AddWithValue("$oauth", prefs.OAuthAuthorize ? 1 : 0);
        cmd.Parameters.AddWithValue("$security", prefs.SecurityChange ? 1 : 0);
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.ExecuteNonQuery();

        return prefs;
    }

    private static string HashDeviceToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}

public sealed record UserNotificationPreferences(
    bool Login,
    bool Logout,
    [property: JsonPropertyName("oauthAuthorize")] bool OAuthAuthorize,
    bool SecurityChange);
