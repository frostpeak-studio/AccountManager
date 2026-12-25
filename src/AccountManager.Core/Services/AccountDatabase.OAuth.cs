using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed record OAuthAppRecord(
    string Id,
    string ClientId,
    string? ClientSecret,
    string DisplayName,
    string? IconUrl,
    string RedirectUrisText,
    DateTimeOffset CreatedAt)
{
    public IReadOnlyList<string> RedirectUriList =>
        RedirectUrisText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .ToArray();

    public string RedirectUrisSummary => string.Join("; ", RedirectUriList);

    public string SecretDisplay => string.IsNullOrWhiteSpace(ClientSecret) ? "(仅 PKCE)" : "••••••••••••";

    public string CreatedAtText => CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}

public sealed record OAuthTokenRecord(
    string Id,
    string UserId,
    string ClientId,
    string Scope,
    DateTimeOffset ExpiresAt,
    DateTimeOffset RefreshExpiresAt,
    DateTimeOffset? RevokedAt);

public sealed record OAuthAppMutationResult(
    bool Success,
    string? ErrorMessage,
    OAuthAppRecord? App);

public sealed partial class AccountDatabase
{
    public event Action? OAuthAppsChanged;

    private static void EnsureBuiltInAdminDashboardOAuthApp(SqliteConnection connection)
    {
        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM oauth_apps WHERE LOWER(client_id) = LOWER($clientId);";
        checkCmd.Parameters.AddWithValue("$clientId", KernelConstants.AdminDashboardClientId);
        var exists = Convert.ToInt64(checkCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;

        if (!exists)
        {
            var id = Guid.CreateVersion7().ToString();
            var secret = GenerateOAuthClientSecret();
            var nowText = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            const string defaultRedirectUris =
                "http://127.0.0.1/api/admin/v1/auth/oauth/callback\n" +
                "http://localhost/api/admin/v1/auth/oauth/callback";

            using var insertCmd = connection.CreateCommand();
            insertCmd.CommandText = """
                INSERT INTO oauth_apps (id, client_id, client_secret, display_name, icon_url, redirect_uris, created_at, sort_order)
                VALUES ($id, $clientId, $clientSecret, $displayName, NULL, $redirectUris, $createdAt, 2147483647);
                """;
            insertCmd.Parameters.AddWithValue("$id", id);
            insertCmd.Parameters.AddWithValue("$clientId", KernelConstants.AdminDashboardClientId);
            insertCmd.Parameters.AddWithValue("$clientSecret", secret);
            insertCmd.Parameters.AddWithValue("$displayName", "Admin Dashboard");
            insertCmd.Parameters.AddWithValue("$redirectUris", defaultRedirectUris);
            insertCmd.Parameters.AddWithValue("$createdAt", nowText);
            insertCmd.ExecuteNonQuery();
        }

        SyncEnvAdminCallbackUrls(connection);

        NormalizeOAuthAppSortOrders(connection);
    }

    private static void SyncEnvAdminCallbackUrls(SqliteConnection connection)
    {
        var rawEnv = Environment.GetEnvironmentVariable("AM_ADMIN_BASE_URL");
        if (string.IsNullOrWhiteSpace(rawEnv))
        {
            return;
        }

        var extraCallbacks = new List<string>();
        foreach (var part in rawEnv.Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var trimmed = part.TrimEnd('/');
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                string.IsNullOrEmpty(uri.Query) &&
                string.IsNullOrEmpty(uri.Fragment))
            {
                extraCallbacks.Add($"{trimmed}/api/admin/v1/auth/oauth/callback");
            }
        }

        if (extraCallbacks.Count == 0)
        {
            return;
        }

        string? existingText;
        using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.CommandText = "SELECT redirect_uris FROM oauth_apps WHERE LOWER(client_id) = LOWER($clientId) LIMIT 1;";
            fetchCmd.Parameters.AddWithValue("$clientId", KernelConstants.AdminDashboardClientId);
            existingText = fetchCmd.ExecuteScalar() as string;
        }

        var existingList = (existingText ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        var changed = false;
        foreach (var cb in extraCallbacks)
        {
            if (!existingList.Contains(cb))
            {
                existingList.Add(cb);
                changed = true;
            }
        }

        if (!changed)
        {
            return;
        }

        using var updateCmd = connection.CreateCommand();
        updateCmd.CommandText = "UPDATE oauth_apps SET redirect_uris = $uris WHERE LOWER(client_id) = LOWER($clientId);";
        updateCmd.Parameters.AddWithValue("$uris", string.Join('\n', existingList));
        updateCmd.Parameters.AddWithValue("$clientId", KernelConstants.AdminDashboardClientId);
        updateCmd.ExecuteNonQuery();
    }

    public bool TryAutoRegisterAdminCallbackUri(string? rawCallbackUri, bool allowAdminPublicAccess)
    {
        if (!allowAdminPublicAccess || string.IsNullOrWhiteSpace(rawCallbackUri))
        {
            return false;
        }

        var candidate = rawCallbackUri.Trim();
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(parsed.Query) ||
            !string.IsNullOrEmpty(parsed.Fragment) ||
            !string.Equals(parsed.AbsolutePath, "/api/admin/v1/auth/oauth/callback", StringComparison.Ordinal))
        {
            return false;
        }

        if (IsLoopbackHost(parsed.Host))
        {
            return false;
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        string? existingText;
        using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT redirect_uris FROM oauth_apps WHERE LOWER(client_id) = LOWER($clientId) LIMIT 1;";
            fetchCmd.Parameters.AddWithValue("$clientId", KernelConstants.AdminDashboardClientId);
            existingText = fetchCmd.ExecuteScalar() as string;
            if (existingText is null)
            {
                return false;
            }
        }

        var existingList = existingText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        if (existingList.Contains(candidate))
        {
            return true;
        }

        var hasNonLoopback = existingList.Any(u =>
            Uri.TryCreate(u, UriKind.Absolute, out var existingUri) &&
            !IsLoopbackHost(existingUri.Host));

        if (hasNonLoopback)
        {
            return false;
        }

        existingList.Add(candidate);

        using (var updateCmd = connection.CreateCommand())
        {
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = "UPDATE oauth_apps SET redirect_uris = $uris WHERE LOWER(client_id) = LOWER($clientId);";
            updateCmd.Parameters.AddWithValue("$uris", string.Join('\n', existingList));
            updateCmd.Parameters.AddWithValue("$clientId", KernelConstants.AdminDashboardClientId);
            updateCmd.ExecuteNonQuery();
        }

        transaction.Commit();
        OAuthAppsChanged?.Invoke();
        return true;
    }

    private static bool IsLoopbackHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        var trimmed = host.Trim().Trim('[', ']');
        return string.Equals(trimmed, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "::1", StringComparison.OrdinalIgnoreCase);
    }

    private static void NormalizeOAuthAppSortOrders(SqliteConnection connection)
    {
        var ids = new List<string>();
        using (var selectCmd = connection.CreateCommand())
        {
            selectCmd.CommandText = """
                SELECT id
                FROM oauth_apps
                WHERE LOWER(client_id) <> LOWER($adminClientId)
                ORDER BY CASE WHEN sort_order = 0 THEN 1 ELSE 0 END ASC, sort_order ASC, created_at DESC;
                """;
            selectCmd.Parameters.AddWithValue("$adminClientId", KernelConstants.AdminDashboardClientId);
            using var reader = selectCmd.ExecuteReader();
            while (reader.Read())
            {
                ids.Add(reader.GetString(0));
            }
        }

        for (var i = 0; i < ids.Count; i++)
        {
            using var updateCmd = connection.CreateCommand();
            updateCmd.CommandText = "UPDATE oauth_apps SET sort_order = $order WHERE id = $id;";
            updateCmd.Parameters.AddWithValue("$order", i + 1);
            updateCmd.Parameters.AddWithValue("$id", ids[i]);
            updateCmd.ExecuteNonQuery();
        }
    }

    public static string GenerateOAuthClientId() =>
        OAuthCredentialHelper.GenerateOAuthClientId();

    public static string GenerateOAuthClientSecret() =>
        OAuthCredentialHelper.GenerateOAuthClientSecret();

    public IReadOnlyList<OAuthAppRecord> SearchOAuthApps(string? query)
    {
        var trimmed = query?.Trim();
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();

        if (string.IsNullOrEmpty(trimmed))
        {
            cmd.CommandText = """
                SELECT id, client_id, client_secret, display_name, icon_url, redirect_uris, created_at
                FROM oauth_apps
                ORDER BY CASE WHEN LOWER(client_id) = 'admindashboard' THEN 1 ELSE 0 END ASC, sort_order ASC, created_at DESC;
                """;
        }
        else
        {
            var pattern = $"%{EscapeLike(trimmed)}%";
            cmd.CommandText = """
                SELECT id, client_id, client_secret, display_name, icon_url, redirect_uris, created_at
                FROM oauth_apps
                WHERE display_name LIKE $pattern ESCAPE '\'
                   OR client_id LIKE $pattern ESCAPE '\'
                   OR redirect_uris LIKE $pattern ESCAPE '\'
                ORDER BY CASE WHEN LOWER(client_id) = 'admindashboard' THEN 1 ELSE 0 END ASC, sort_order ASC, created_at DESC;
                """;
            cmd.Parameters.AddWithValue("$pattern", pattern);
        }

        var list = new List<OAuthAppRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(ReadOAuthAppRecord(reader));
        }

        return list;
    }

    public OAuthAppRecord? GetOAuthAppByClientId(string? clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, client_id, client_secret, display_name, icon_url, redirect_uris, created_at
            FROM oauth_apps
            WHERE client_id = $clientId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$clientId", clientId.Trim());

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadOAuthAppRecord(reader) : null;
    }

    public OAuthAppMutationResult CreateOAuthApp(
        string? rawDisplayName,
        string? rawIconUrl,
        string? rawClientId,
        string? rawClientSecret,
        string? rawRedirectUris)
    {
        var (ok, err, displayName, iconUrl, clientId, clientSecret, redirectUris) =
            ValidateOAuthAppFields(rawDisplayName, rawIconUrl, rawClientId, rawClientSecret, rawRedirectUris);
        if (!ok)
        {
            return new OAuthAppMutationResult(false, err, null);
        }

        var id = Guid.CreateVersion7().ToString();
        var now = DateTimeOffset.UtcNow;
        var nowText = now.ToString("O", CultureInfo.InvariantCulture);

        using var connection = OpenConnection();
        string? existingClientId;
        using (var existingCmd = connection.CreateCommand())
        {
            existingCmd.CommandText = "SELECT client_id FROM oauth_apps WHERE id = $id LIMIT 1;";
            existingCmd.Parameters.AddWithValue("$id", id);
            existingClientId = existingCmd.ExecuteScalar() as string;
            if (string.IsNullOrWhiteSpace(existingClientId))
            {
                return new OAuthAppMutationResult(false, "该应用不存在或已被删除。", null);
            }
        }

        if (string.Equals(existingClientId, KernelConstants.AdminDashboardClientId, StringComparison.OrdinalIgnoreCase))
        {
            clientId = KernelConstants.AdminDashboardClientId;
        }
        else if (string.Equals(clientId, KernelConstants.AdminDashboardClientId, StringComparison.OrdinalIgnoreCase))
        {
            return new OAuthAppMutationResult(false, "Client ID \"admindashboard\" 为管理面板保留，不可占用。", null);
        }

        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM oauth_apps WHERE LOWER(client_id) = LOWER($clientId);";
        checkCmd.Parameters.AddWithValue("$clientId", clientId!);
        if (Convert.ToInt64(checkCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
        {
            return new OAuthAppMutationResult(false, "该 Client ID 已存在，请更换一个。", null);
        }

        int nextOrder;
        using (var maxCmd = connection.CreateCommand())
        {
            maxCmd.CommandText = """
                SELECT COALESCE(MAX(sort_order), 0)
                FROM oauth_apps
                WHERE LOWER(client_id) <> LOWER($adminClientId);
                """;
            maxCmd.Parameters.AddWithValue("$adminClientId", KernelConstants.AdminDashboardClientId);
            nextOrder = Convert.ToInt32(maxCmd.ExecuteScalar(), CultureInfo.InvariantCulture) + 1;
        }

        using var insertCmd = connection.CreateCommand();
        insertCmd.CommandText = """
            INSERT INTO oauth_apps (id, client_id, client_secret, display_name, icon_url, redirect_uris, created_at, sort_order)
            VALUES ($id, $clientId, $clientSecret, $displayName, $iconUrl, $redirectUris, $createdAt, $sortOrder);
            """;
        insertCmd.Parameters.AddWithValue("$id", id);
        insertCmd.Parameters.AddWithValue("$clientId", clientId!);
        insertCmd.Parameters.AddWithValue("$clientSecret", (object?)clientSecret ?? DBNull.Value);
        insertCmd.Parameters.AddWithValue("$displayName", displayName!);
        insertCmd.Parameters.AddWithValue("$iconUrl", (object?)iconUrl ?? DBNull.Value);
        insertCmd.Parameters.AddWithValue("$redirectUris", redirectUris!);
        insertCmd.Parameters.AddWithValue("$createdAt", nowText);
        insertCmd.Parameters.AddWithValue("$sortOrder", nextOrder);
        insertCmd.ExecuteNonQuery();

        OAuthAppsChanged?.Invoke();
        return new OAuthAppMutationResult(
            true,
            null,
            new OAuthAppRecord(id, clientId!, clientSecret, displayName!, iconUrl, redirectUris!, now));
    }

    public OAuthAppMutationResult UpdateOAuthApp(
        string id,
        string? rawDisplayName,
        string? rawIconUrl,
        string? rawClientId,
        string? rawClientSecret,
        string? rawRedirectUris)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return new OAuthAppMutationResult(false, "无效的应用 ID。", null);
        }

        var (ok, err, displayName, iconUrl, clientId, clientSecret, redirectUris) =
            ValidateOAuthAppFields(rawDisplayName, rawIconUrl, rawClientId, rawClientSecret, rawRedirectUris);
        if (!ok)
        {
            return new OAuthAppMutationResult(false, err, null);
        }

        using var connection = OpenConnection();
        string? existingClientId;
        using (var existingCmd = connection.CreateCommand())
        {
            existingCmd.CommandText = "SELECT client_id FROM oauth_apps WHERE id = $id LIMIT 1;";
            existingCmd.Parameters.AddWithValue("$id", id);
            existingClientId = existingCmd.ExecuteScalar() as string;
            if (string.IsNullOrWhiteSpace(existingClientId))
            {
                return new OAuthAppMutationResult(false, "该应用不存在或已被删除。", null);
            }
        }

        if (string.Equals(existingClientId, KernelConstants.AdminDashboardClientId, StringComparison.OrdinalIgnoreCase))
        {
            clientId = KernelConstants.AdminDashboardClientId;
        }
        else if (string.Equals(clientId, KernelConstants.AdminDashboardClientId, StringComparison.OrdinalIgnoreCase))
        {
            return new OAuthAppMutationResult(false, "Client ID \"admindashboard\" 为管理面板保留，不可占用。", null);
        }

        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM oauth_apps WHERE LOWER(client_id) = LOWER($clientId) AND id <> $id;";
        checkCmd.Parameters.AddWithValue("$clientId", clientId!);
        checkCmd.Parameters.AddWithValue("$id", id);
        if (Convert.ToInt64(checkCmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
        {
            return new OAuthAppMutationResult(false, "该 Client ID 已被其他应用使用。", null);
        }

        using var updateCmd = connection.CreateCommand();
        updateCmd.CommandText = """
            UPDATE oauth_apps
            SET client_id = $clientId,
                client_secret = $clientSecret,
                display_name = $displayName,
                icon_url = $iconUrl,
                redirect_uris = $redirectUris
            WHERE id = $id;
            """;
        updateCmd.Parameters.AddWithValue("$clientId", clientId!);
        updateCmd.Parameters.AddWithValue("$clientSecret", (object?)clientSecret ?? DBNull.Value);
        updateCmd.Parameters.AddWithValue("$displayName", displayName!);
        updateCmd.Parameters.AddWithValue("$iconUrl", (object?)iconUrl ?? DBNull.Value);
        updateCmd.Parameters.AddWithValue("$redirectUris", redirectUris!);
        updateCmd.Parameters.AddWithValue("$id", id);
        if (updateCmd.ExecuteNonQuery() != 1)
        {
            return new OAuthAppMutationResult(false, "该应用不存在或已被删除。", null);
        }

        OAuthAppsChanged?.Invoke();
        return new OAuthAppMutationResult(true, null, GetOAuthAppByClientId(clientId));
    }

    public OAuthAppMutationResult DeleteOAuthApp(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return new OAuthAppMutationResult(false, "无效的应用 ID。", null);
        }

        using var connection = OpenConnection();
        string? clientId;
        using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.CommandText = "SELECT client_id FROM oauth_apps WHERE id = $id LIMIT 1;";
            fetchCmd.Parameters.AddWithValue("$id", id);
            clientId = fetchCmd.ExecuteScalar() as string;
            if (string.IsNullOrWhiteSpace(clientId))
            {
                return new OAuthAppMutationResult(false, "该应用不存在或已被删除。", null);
            }
        }

        if (string.Equals(clientId, KernelConstants.AdminDashboardClientId, StringComparison.OrdinalIgnoreCase))
        {
            return new OAuthAppMutationResult(false, "管理面板内置授权应用不可删除。", null);
        }

        using (var revokeCmd = connection.CreateCommand())
        {
            revokeCmd.CommandText = "UPDATE oauth_tokens SET revoked_at = $now WHERE client_id = $clientId AND revoked_at IS NULL;";
            revokeCmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            revokeCmd.Parameters.AddWithValue("$clientId", clientId);
            revokeCmd.ExecuteNonQuery();
        }

        using (var delCmd = connection.CreateCommand())
        {
            delCmd.CommandText = "DELETE FROM oauth_apps WHERE id = $id;";
            delCmd.Parameters.AddWithValue("$id", id);
            delCmd.ExecuteNonQuery();
        }

        OAuthAppsChanged?.Invoke();
        return new OAuthAppMutationResult(true, null, null);
    }

    public OAuthAppMutationResult MoveOAuthApp(string id, bool moveUp)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return new OAuthAppMutationResult(false, "无效的应用 ID。", null);
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        var orderedIds = new List<string>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = """
                SELECT id
                FROM oauth_apps
                WHERE LOWER(client_id) <> LOWER($adminClientId)
                ORDER BY sort_order ASC, created_at DESC;
                """;
            cmd.Parameters.AddWithValue("$adminClientId", KernelConstants.AdminDashboardClientId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                orderedIds.Add(reader.GetString(0));
            }
        }

        var index = orderedIds.FindIndex(x => string.Equals(x, id, StringComparison.Ordinal));
        if (index < 0)
        {
            return new OAuthAppMutationResult(false, "内置管理面板应用始终位于底部，无法移动。", null);
        }

        var targetIndex = moveUp ? index - 1 : index + 1;
        if (targetIndex < 0 || targetIndex >= orderedIds.Count)
        {
            return new OAuthAppMutationResult(true, null, null);
        }

        (orderedIds[index], orderedIds[targetIndex]) = (orderedIds[targetIndex], orderedIds[index]);

        for (var i = 0; i < orderedIds.Count; i++)
        {
            using var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = "UPDATE oauth_apps SET sort_order = $order WHERE id = $id;";
            updateCmd.Parameters.AddWithValue("$order", i + 1);
            updateCmd.Parameters.AddWithValue("$id", orderedIds[i]);
            updateCmd.ExecuteNonQuery();
        }

        transaction.Commit();
        OAuthAppsChanged?.Invoke();
        return new OAuthAppMutationResult(true, null, null);
    }

    public (string AccessToken, string RefreshToken, int ExpiresInSeconds) IssueOAuthTokens(
        string userId,
        string clientId,
        string scope)
    {
        const int expiresInSeconds = 3600;
        var accessToken = $"fpat_{WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(32))}";
        var refreshToken = $"fprt_{WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(32))}";
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddSeconds(expiresInSeconds);
        var refreshExpiresAt = now.AddDays(30);

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO oauth_tokens (id, user_id, client_id, access_token_hash, refresh_token_hash, scope, expires_at, refresh_expires_at, revoked_at, created_at)
            VALUES ($id, $userId, $clientId, $accessHash, $refreshHash, $scope, $expiresAt, $refreshExpiresAt, NULL, $createdAt);
            """;
        cmd.Parameters.AddWithValue("$id", Guid.CreateVersion7().ToString());
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$clientId", clientId);
        cmd.Parameters.AddWithValue("$accessHash", HashOpaqueToken(accessToken));
        cmd.Parameters.AddWithValue("$refreshHash", HashOpaqueToken(refreshToken));
        cmd.Parameters.AddWithValue("$scope", string.IsNullOrWhiteSpace(scope) ? "profile email" : scope.Trim());
        cmd.Parameters.AddWithValue("$expiresAt", expiresAt.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$refreshExpiresAt", refreshExpiresAt.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$createdAt", now.ToString("O", CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();

        return (accessToken, refreshToken, expiresInSeconds);
    }

    public OAuthTokenRecord? GetValidAccessToken(string? rawAccessToken)
    {
        if (string.IsNullOrWhiteSpace(rawAccessToken))
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, client_id, scope, expires_at, refresh_expires_at, revoked_at
            FROM oauth_tokens
            WHERE access_token_hash = $hash
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$hash", HashOpaqueToken(rawAccessToken.Trim()));

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var record = ReadOAuthTokenRecord(reader);
        if (record.RevokedAt.HasValue || record.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            return null;
        }

        return record;
    }

    public OAuthTokenRecord? ConsumeRefreshToken(string? rawRefreshToken, string clientId)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return null;
        }

        var hash = HashOpaqueToken(rawRefreshToken.Trim());
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, client_id, scope, expires_at, refresh_expires_at, revoked_at
            FROM oauth_tokens
            WHERE refresh_token_hash = $hash AND client_id = $clientId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$hash", hash);
        cmd.Parameters.AddWithValue("$clientId", clientId);

        OAuthTokenRecord? record = null;
        using (var reader = cmd.ExecuteReader())
        {
            if (reader.Read())
            {
                record = ReadOAuthTokenRecord(reader);
            }
        }

        if (record is null || record.RevokedAt.HasValue || record.RefreshExpiresAt <= DateTimeOffset.UtcNow)
        {
            return null;
        }

        using var revokeCmd = connection.CreateCommand();
        revokeCmd.CommandText = "UPDATE oauth_tokens SET revoked_at = $now WHERE id = $id;";
        revokeCmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        revokeCmd.Parameters.AddWithValue("$id", record.Id);
        revokeCmd.ExecuteNonQuery();

        return record;
    }

    public bool RevokeOAuthToken(string? rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return false;
        }

        var hash = HashOpaqueToken(rawToken.Trim());
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE oauth_tokens
            SET revoked_at = $now
            WHERE (access_token_hash = $hash OR refresh_token_hash = $hash) AND revoked_at IS NULL;
            """;
        cmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$hash", hash);
        return cmd.ExecuteNonQuery() > 0;
    }

    private static (bool Ok, string? ErrorMessage, string? DisplayName, string? IconUrl, string? ClientId, string? ClientSecret, string? RedirectUris)
        ValidateOAuthAppFields(string? rawDisplayName, string? rawIconUrl, string? rawClientId, string? rawClientSecret, string? rawRedirectUris)
    {
        var displayName = NormalizeOptionalField(rawDisplayName);
        if (displayName is null)
        {
            return (false, "请输入应用名称。", null, null, null, null, null);
        }
        if (displayName.Length > 64)
        {
            return (false, "应用名称不能超过 64 个字符。", null, null, null, null, null);
        }

        var iconUrl = NormalizeOptionalField(rawIconUrl);
        if (iconUrl is not null)
        {
            if (iconUrl.Length > 1024)
            {
                return (false, "应用图标地址不能超过 1024 个字符。", null, null, null, null, null);
            }

            var isValidIcon =
                iconUrl.StartsWith("/", StringComparison.Ordinal) ||
                iconUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) ||
                (Uri.TryCreate(iconUrl, UriKind.Absolute, out var iconUri) &&
                 (iconUri.Scheme == Uri.UriSchemeHttp || iconUri.Scheme == Uri.UriSchemeHttps));
            if (!isValidIcon)
            {
                return (false, "应用图标地址无效（支持 http/https URL、相对路径或 data:image/）。", null, null, null, null, null);
            }
        }

        var clientId = NormalizeOptionalField(rawClientId);
        if (clientId is null)
        {
            return (false, "请输入 Client ID。", null, null, null, null, null);
        }
        if (clientId.Length > 64 || clientId.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-' && c != '.'))
        {
            return (false, "Client ID 仅允许使用英文字母、数字及 _ - . 字符（最长 64 位）。", null, null, null, null, null);
        }

        var clientSecret = NormalizeOptionalField(rawClientSecret);
        if (clientSecret is not null && clientSecret.Length > 128)
        {
            return (false, "Client Secret 不能超过 128 个字符。", null, null, null, null, null);
        }

        var uriLines = (rawRedirectUris ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (uriLines.Length == 0)
        {
            return (false, "请至少填写一个允许的回调地址（Redirect URI）。", null, null, null, null, null);
        }

        foreach (var line in uriLines)
        {
            if (!Uri.TryCreate(line, UriKind.Absolute, out var parsed) || !string.IsNullOrEmpty(parsed.Fragment))
            {
                return (false, $"回调地址无效（必须为完整 URI 且不能包含 # 片段）：{line}", null, null, null, null, null);
            }
        }

        return (true, null, displayName, iconUrl, clientId, clientSecret, string.Join('\n', uriLines));
    }

    private static string HashOpaqueToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static OAuthAppRecord ReadOAuthAppRecord(SqliteDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.GetString(5),
            ParseIsoTimestamp(reader.GetString(6)));

    private static OAuthTokenRecord ReadOAuthTokenRecord(SqliteDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            ParseIsoTimestamp(reader.GetString(4)),
            ParseIsoTimestamp(reader.GetString(5)),
            reader.IsDBNull(6) ? null : ParseIsoTimestamp(reader.GetString(6)));
}
