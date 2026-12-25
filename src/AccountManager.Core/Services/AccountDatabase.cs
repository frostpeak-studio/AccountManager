using System.Globalization;
using System.IO;
using System.Net.Mail;
using Microsoft.Data.Sqlite;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed record UserRecord(
    string Id,
    string? Email,
    string? Username,
    string? FirstName,
    string? MiddleName,
    string? LastName,
    string? BirthDate,
    string? Gender,
    string PreferredLanguage,
    DateTimeOffset CreatedAt,
    bool IsAdmin = false)
{
    public string PrimaryAccount => Username ?? Email ?? Id;

    public string FullNameDisplay
    {
        get
        {
            var full = string.Join(" ", new[] { FirstName, MiddleName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return string.IsNullOrWhiteSpace(full) ? "-" : full;
        }
    }

    public string CreatedAtText => CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public string EmailDisplay => string.IsNullOrWhiteSpace(Email) ? "-" : Email;

    public string UsernameDisplay => string.IsNullOrWhiteSpace(Username) ? "-" : Username;

    public string BirthDateDisplay => string.IsNullOrWhiteSpace(BirthDate) ? "-" : BirthDate;

    public string GenderDisplay => LocalizationService.FormatGender(Gender);
}

public sealed record AuthOperationResult(bool Success, string? ErrorMessage, UserRecord? User, string? ErrorCode = null);

public sealed partial class AccountDatabase
{
    public const int MaxIdentifierLength = 64;
    public const int MaxNameLength = 64;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 64;

    private static readonly HashSet<string> AllowedGenders = new(StringComparer.OrdinalIgnoreCase)
    {
        "male",
        "female",
        "other",
        "prefer_not_to_say"
    };

    private readonly string _connectionString;

    public event Action? AccountsChanged;

    public AccountDatabase(string dbPath)
    {
        var directory = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true
        };
        _connectionString = builder.ToString();

        InitializeSchema();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();

        return connection;
    }

    private void InitializeSchema()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS users (
                id TEXT PRIMARY KEY,
                email TEXT UNIQUE,
                username TEXT UNIQUE,
                first_name TEXT NULL,
                middle_name TEXT NULL,
                last_name TEXT NULL,
                birth_date TEXT NULL,
                gender TEXT NULL,
                preferred_language TEXT NOT NULL DEFAULT 'en-US',
                is_admin INTEGER NOT NULL DEFAULT 0,
                notify_login INTEGER NOT NULL DEFAULT 1,
                notify_logout INTEGER NOT NULL DEFAULT 1,
                notify_oauth INTEGER NOT NULL DEFAULT 1,
                notify_security INTEGER NOT NULL DEFAULT 1,
                password_hash TEXT NOT NULL,
                created_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_users_created_at ON users(created_at DESC);

            CREATE TABLE IF NOT EXISTS user_passkeys (
                id TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                credential_id TEXT NOT NULL UNIQUE,
                public_key TEXT NOT NULL,
                algorithm INTEGER NOT NULL,
                sign_count INTEGER NOT NULL DEFAULT 0,
                name TEXT NOT NULL,
                created_at TEXT NOT NULL,
                last_used_at TEXT NULL,
                FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS idx_user_passkeys_user ON user_passkeys(user_id, created_at DESC);

            CREATE TABLE IF NOT EXISTS user_sessions (
                id TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                device_type TEXT NOT NULL,
                device_name TEXT NOT NULL,
                user_agent TEXT NULL,
                ip_address TEXT NULL,
                created_at TEXT NOT NULL,
                last_active_at TEXT NOT NULL,
                revoked_at TEXT NULL,
                FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS idx_user_sessions_user ON user_sessions(user_id, revoked_at, last_active_at DESC);

            CREATE TABLE IF NOT EXISTS security_events (
                id TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                event_type TEXT NOT NULL,
                device_type TEXT NULL,
                detail TEXT NULL,
                created_at TEXT NOT NULL,
                FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS idx_security_events_user ON security_events(user_id, created_at DESC);

            CREATE TABLE IF NOT EXISTS oauth_apps (
                id TEXT PRIMARY KEY,
                client_id TEXT NOT NULL UNIQUE,
                client_secret TEXT NULL,
                display_name TEXT NOT NULL,
                icon_url TEXT NULL,
                redirect_uris TEXT NOT NULL,
                created_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_oauth_apps_created ON oauth_apps(created_at DESC);

            CREATE TABLE IF NOT EXISTS oauth_tokens (
                id TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                client_id TEXT NOT NULL,
                access_token_hash TEXT NOT NULL UNIQUE,
                refresh_token_hash TEXT NULL UNIQUE,
                scope TEXT NOT NULL,
                expires_at TEXT NOT NULL,
                refresh_expires_at TEXT NOT NULL,
                revoked_at TEXT NULL,
                created_at TEXT NOT NULL,
                FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS idx_oauth_tokens_user ON oauth_tokens(user_id, revoked_at);

            CREATE TABLE IF NOT EXISTS user_known_devices (
                id TEXT PRIMARY KEY,
                user_id TEXT NOT NULL,
                device_token_hash TEXT NOT NULL,
                device_type TEXT NOT NULL,
                created_at TEXT NOT NULL,
                last_seen_at TEXT NOT NULL,
                FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE,
                UNIQUE(user_id, device_token_hash)
            );

            CREATE INDEX IF NOT EXISTS idx_user_known_devices_user ON user_known_devices(user_id, last_seen_at DESC);
            """;
        command.ExecuteNonQuery();

        EnsureColumnExists(connection, "users", "first_name", "TEXT NULL");
        EnsureColumnExists(connection, "users", "middle_name", "TEXT NULL");
        EnsureColumnExists(connection, "users", "last_name", "TEXT NULL");
        EnsureColumnExists(connection, "users", "birth_date", "TEXT NULL");
        EnsureColumnExists(connection, "users", "gender", "TEXT NULL");
        EnsureColumnExists(connection, "users", "preferred_language", "TEXT NOT NULL DEFAULT 'en-US'");
        EnsureColumnExists(connection, "users", "is_admin", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumnExists(connection, "users", "notify_login", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumnExists(connection, "users", "notify_logout", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumnExists(connection, "users", "notify_oauth", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumnExists(connection, "users", "notify_security", "INTEGER NOT NULL DEFAULT 1");
        EnsureColumnExists(connection, "users", "two_step_enabled", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumnExists(connection, "users", "two_step_enabled_at", "TEXT NULL");
        EnsureColumnExists(connection, "users", "totp_secret", "TEXT NULL");
        EnsureColumnExists(connection, "users", "totp_enabled_at", "TEXT NULL");
        EnsureColumnExists(connection, "oauth_apps", "icon_url", "TEXT NULL");
        EnsureColumnExists(connection, "oauth_apps", "sort_order", "INTEGER NOT NULL DEFAULT 0");
        EnsureBuiltInAdminDashboardOAuthApp(connection);
    }

    private static void EnsureColumnExists(
        SqliteConnection connection,
        string tableName,
        string columnName,
        string columnDefinition)
    {
        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = $"PRAGMA table_info({tableName});";
        using (var reader = checkCmd.ExecuteReader())
        {
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }

        using var alterCmd = connection.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        alterCmd.ExecuteNonQuery();
    }

    public (bool EmailAvailable, bool UsernameAvailable, string? ErrorCode, string? ErrorMessage) CheckAvailability(
        string? rawEmail,
        string? rawUsername)
    {
        var email = NormalizeOptionalField(rawEmail);
        var username = NormalizeOptionalField(rawUsername);

        string? normalizedEmail = null;
        if (email is not null)
        {
            if (email.Length > MaxIdentifierLength)
            {
                return (false, true, "EMAIL_TOO_LONG", "邮箱不能超过 64 个字符。");
            }

            normalizedEmail = NormalizeEmail(email);
            if (normalizedEmail is null)
            {
                return (false, true, "INVALID_EMAIL", "请输入有效的邮箱地址。");
            }
        }

        if (username is not null)
        {
            if (username.Length > MaxIdentifierLength)
            {
                return (true, false, "USERNAME_TOO_LONG", "用户名不能超过 64 个字符。");
            }

            if (!IsAlphanumeric(username))
            {
                return (true, false, "INVALID_USERNAME", "用户名只能包含字母和数字。");
            }
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        var emailAvailable = normalizedEmail is null ||
            !IsFieldTaken(connection, transaction, "email", normalizedEmail, excludeUserId: null);
        if (!emailAvailable)
        {
            return (false, true, "EMAIL_CONFLICT", "该邮箱已被注册。");
        }

        var usernameAvailable = username is null ||
            !IsFieldTaken(connection, transaction, "username", username, excludeUserId: null);
        if (!usernameAvailable)
        {
            return (true, false, "USERNAME_CONFLICT", "该用户名已被占用。");
        }

        return (true, true, null, null);
    }

    public AuthOperationResult Register(
        string? rawFirstName,
        string? rawMiddleName,
        string? rawLastName,
        string? rawBirthDate,
        string? rawGender,
        string? rawEmail,
        string? rawUsername,
        string? password,
        string? rawPreferredLanguage = null)
    {
        var (profileOk, profileErr, profileErrCode, firstName, middleName, lastName, birthDate, gender) =
            ValidateProfileFields(rawFirstName, rawMiddleName, rawLastName, rawBirthDate, rawGender, requireProfile: true);
        if (!profileOk)
        {
            return new AuthOperationResult(false, profileErr, null, profileErrCode);
        }

        var (idOk, idErr, idErrCode, username, email) =
            ValidateAndNormalizeIdentifiers(rawUsername, rawEmail, requireEmail: true);
        if (!idOk)
        {
            return new AuthOperationResult(false, idErr, null, idErrCode);
        }

        var (pwOk, pwErrorMsg, pwErrorCode) = ValidatePassword(password);
        if (!pwOk)
        {
            return new AuthOperationResult(false, pwErrorMsg, null, pwErrorCode);
        }

        var preferredLanguage = NormalizeLanguage(rawPreferredLanguage);
        var userId = Guid.CreateVersion7().ToString();
        var now = DateTimeOffset.UtcNow;
        var nowText = now.ToString("O", CultureInfo.InvariantCulture);
        var passwordHash = PasswordHasher.HashPassword(password!);

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        var conflict = CheckIdentifierConflicts(connection, transaction, username, email, excludeUserId: null);
        if (conflict is not null)
        {
            return conflict;
        }

        var isAdmin = CountUsers(connection, transaction) == 0;
        InsertUserRow(connection, transaction, userId, email, username, firstName, middleName, lastName, birthDate, gender, preferredLanguage, isAdmin, passwordHash, nowText);
        transaction.Commit();

        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, new UserRecord(userId, email, username, firstName, middleName, lastName, birthDate, gender, preferredLanguage, now, isAdmin));
    }

    public AuthOperationResult CreateAccount(
        string? rawUsername,
        string? rawEmail,
        string? rawPassword,
        string? rawFirstName = null,
        string? rawMiddleName = null,
        string? rawLastName = null,
        string? rawBirthDate = null,
        string? rawGender = null,
        string? rawPreferredLanguage = null)
    {
        var (profileOk, profileErr, profileErrCode, firstName, middleName, lastName, birthDate, gender) =
            ValidateProfileFields(rawFirstName, rawMiddleName, rawLastName, rawBirthDate, rawGender, requireProfile: false);
        if (!profileOk)
        {
            return new AuthOperationResult(false, profileErr, null, profileErrCode);
        }

        var (ok, errorMsg, errorCode, username, email) =
            ValidateAndNormalizeIdentifiers(rawUsername, rawEmail, requireEmail: false);
        if (!ok)
        {
            return new AuthOperationResult(false, errorMsg, null, errorCode);
        }

        string effectivePassword;
        if (string.IsNullOrEmpty(rawPassword))
        {
            effectivePassword = (username ?? email)!;
        }
        else
        {
            var (pwOk, pwErrorMsg, pwErrorCode) = ValidatePassword(rawPassword);
            if (!pwOk)
            {
                return new AuthOperationResult(false, pwErrorMsg, null, pwErrorCode);
            }

            effectivePassword = rawPassword;
        }

        var preferredLanguage = NormalizeLanguage(rawPreferredLanguage);
        var userId = Guid.CreateVersion7().ToString();
        var now = DateTimeOffset.UtcNow;
        var nowText = now.ToString("O", CultureInfo.InvariantCulture);
        var passwordHash = PasswordHasher.HashPassword(effectivePassword);

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        var conflict = CheckIdentifierConflicts(connection, transaction, username, email, excludeUserId: null);
        if (conflict is not null)
        {
            return conflict;
        }

        var isAdmin = CountUsers(connection, transaction) == 0;
        InsertUserRow(connection, transaction, userId, email, username, firstName, middleName, lastName, birthDate, gender, preferredLanguage, isAdmin, passwordHash, nowText);
        transaction.Commit();

        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, new UserRecord(userId, email, username, firstName, middleName, lastName, birthDate, gender, preferredLanguage, now, isAdmin));
    }

    public AuthOperationResult UpdateAccount(
        string userId,
        string? rawEmail,
        string? rawUsername,
        string? rawNewPassword,
        string? rawFirstName = null,
        string? rawMiddleName = null,
        string? rawLastName = null,
        string? rawBirthDate = null,
        string? rawGender = null,
        bool? isAdmin = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new AuthOperationResult(false, "无效的账户 ID。", null, "VALIDATION_ERROR");
        }

        var (profileOk, profileErr, profileErrCode, firstName, middleName, lastName, birthDate, gender) =
            ValidateProfileFields(rawFirstName, rawMiddleName, rawLastName, rawBirthDate, rawGender, requireProfile: false);
        if (!profileOk)
        {
            return new AuthOperationResult(false, profileErr, null, profileErrCode);
        }

        var (ok, errorMsg, errorCode, username, email) =
            ValidateAndNormalizeIdentifiers(rawUsername, rawEmail, requireEmail: false);
        if (!ok)
        {
            return new AuthOperationResult(false, errorMsg, null, errorCode);
        }

        string? newPasswordHash = null;
        if (!string.IsNullOrEmpty(rawNewPassword))
        {
            var (pwOk, pwErrorMsg, pwErrorCode) = ValidatePassword(rawNewPassword);
            if (!pwOk)
            {
                return new AuthOperationResult(false, pwErrorMsg, null, pwErrorCode);
            }

            newPasswordHash = PasswordHasher.HashPassword(rawNewPassword);
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        DateTimeOffset createdAt;
        string preferredLanguage;
        bool existingIsAdmin;
        using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT preferred_language, created_at, is_admin FROM users WHERE id = $id LIMIT 1;";
            fetchCmd.Parameters.AddWithValue("$id", userId);
            using var reader = fetchCmd.ExecuteReader();
            if (!reader.Read())
            {
                return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
            }

            preferredLanguage = reader.IsDBNull(0) ? "zh-CN" : NormalizeLanguage(reader.GetString(0));
            createdAt = DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            existingIsAdmin = !reader.IsDBNull(2) && reader.GetInt64(2) != 0;
        }

        var nextIsAdmin = isAdmin ?? existingIsAdmin;

        var conflict = CheckIdentifierConflicts(connection, transaction, username, email, excludeUserId: userId);
        if (conflict is not null)
        {
            return conflict;
        }

        using (var updateCmd = connection.CreateCommand())
        {
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = newPasswordHash is null
                ? """
                  UPDATE users
                  SET email = $email,
                      username = $username,
                      first_name = $firstName,
                      middle_name = $middleName,
                      last_name = $lastName,
                      birth_date = $birthDate,
                      gender = $gender,
                      is_admin = $isAdmin
                  WHERE id = $id;
                  """
                : """
                  UPDATE users
                  SET email = $email,
                      username = $username,
                      first_name = $firstName,
                      middle_name = $middleName,
                      last_name = $lastName,
                      birth_date = $birthDate,
                      gender = $gender,
                      is_admin = $isAdmin,
                      password_hash = $passwordHash
                  WHERE id = $id;
                  """;

            updateCmd.Parameters.AddWithValue("$email", (object?)email ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("$username", (object?)username ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("$firstName", (object?)firstName ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("$middleName", (object?)middleName ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("$lastName", (object?)lastName ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("$birthDate", (object?)birthDate ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("$gender", (object?)gender ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("$isAdmin", nextIsAdmin ? 1 : 0);
            updateCmd.Parameters.AddWithValue("$id", userId);
            if (newPasswordHash is not null)
            {
                updateCmd.Parameters.AddWithValue("$passwordHash", newPasswordHash);
            }

            updateCmd.ExecuteNonQuery();
        }

        transaction.Commit();
        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, new UserRecord(userId, email, username, firstName, middleName, lastName, birthDate, gender, preferredLanguage, createdAt, nextIsAdmin));
    }

    public bool UpdatePreferredLanguage(string userId, string? rawLanguage)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        var normalized = NormalizeLanguage(rawLanguage);
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE users SET preferred_language = $lang WHERE id = $id;";
        cmd.Parameters.AddWithValue("$lang", normalized);
        cmd.Parameters.AddWithValue("$id", userId);
        return cmd.ExecuteNonQuery() == 1;
    }

    public AuthOperationResult UpdateProfileName(string userId, string? rawFirstName, string? rawMiddleName, string? rawLastName)
    {
        var existing = GetUserById(userId);
        if (existing is null)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        var (ok, err, code, firstName, middleName, lastName, _, _) =
            ValidateProfileFields(rawFirstName, rawMiddleName, rawLastName, existing.BirthDate, existing.Gender, requireProfile: true);
        if (!ok)
        {
            return new AuthOperationResult(false, err, null, code);
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE users
            SET first_name = $firstName, middle_name = $middleName, last_name = $lastName
            WHERE id = $id;
            """;
        cmd.Parameters.AddWithValue("$firstName", (object?)firstName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$middleName", (object?)middleName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$lastName", (object?)lastName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();

        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, GetUserById(userId));
    }

    public AuthOperationResult UpdateUsername(string userId, string? rawUsername)
    {
        var existing = GetUserById(userId);
        if (existing is null)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        var (ok, err, code, username, _) =
            ValidateAndNormalizeIdentifiers(rawUsername, existing.Email, requireEmail: !string.IsNullOrWhiteSpace(existing.Email));
        if (!ok)
        {
            return new AuthOperationResult(false, err, null, code);
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        var conflict = CheckIdentifierConflicts(connection, transaction, username, email: null, excludeUserId: userId);
        if (conflict is not null)
        {
            return conflict;
        }

        using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = "UPDATE users SET username = $username WHERE id = $id;";
            cmd.Parameters.AddWithValue("$username", (object?)username ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$id", userId);
            cmd.ExecuteNonQuery();
        }

        transaction.Commit();
        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, GetUserById(userId));
    }

    public AuthOperationResult UpdateGender(string userId, string? rawGender)
    {
        var existing = GetUserById(userId);
        if (existing is null)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        var normalized = NormalizeOptionalField(rawGender)?.ToLowerInvariant();
        if (normalized is null || !AllowedGenders.Contains(normalized))
        {
            return new AuthOperationResult(false, "请选择有效的性别选项。", null, "INVALID_GENDER");
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE users SET gender = $gender WHERE id = $id;";
        cmd.Parameters.AddWithValue("$gender", normalized);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();

        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, GetUserById(userId));
    }

    public AuthOperationResult UpdateBirthDate(string userId, string? rawBirthDate)
    {
        var existing = GetUserById(userId);
        if (existing is null)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        var (ok, err, code, _, _, _, birthDate, _) =
            ValidateProfileFields(existing.FirstName ?? "user", existing.MiddleName, existing.LastName, rawBirthDate, existing.Gender ?? "prefer_not_to_say", requireProfile: true);
        if (!ok)
        {
            return new AuthOperationResult(false, err, null, code);
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE users SET birth_date = $birthDate WHERE id = $id;";
        cmd.Parameters.AddWithValue("$birthDate", (object?)birthDate ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();

        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, GetUserById(userId));
    }

    public AuthOperationResult UpdateEmail(string userId, string? rawEmail)
    {
        var existing = GetUserById(userId);
        if (existing is null)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        var (ok, err, code, _, email) =
            ValidateAndNormalizeIdentifiers(existing.Username, rawEmail, requireEmail: true);
        if (!ok)
        {
            return new AuthOperationResult(false, err, null, code);
        }

        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        var conflict = CheckIdentifierConflicts(connection, transaction, username: null, email: email, excludeUserId: userId);
        if (conflict is not null)
        {
            return conflict;
        }

        using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = "UPDATE users SET email = $email WHERE id = $id;";
            cmd.Parameters.AddWithValue("$email", (object?)email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$id", userId);
            cmd.ExecuteNonQuery();
        }

        transaction.Commit();
        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, GetUserById(userId));
    }

    public AuthOperationResult ChangePassword(string userId, string? currentPassword, string? newPassword)
    {
        if (string.IsNullOrEmpty(currentPassword))
        {
            return new AuthOperationResult(false, "请输入当前密码。", null, "INVALID_CREDENTIALS");
        }

        var (pwOk, pwErr, pwCode) = ValidatePassword(newPassword);
        if (!pwOk)
        {
            return new AuthOperationResult(false, pwErr, null, pwCode);
        }

        using var connection = OpenConnection();
        using var fetchCmd = connection.CreateCommand();
        fetchCmd.CommandText = "SELECT password_hash FROM users WHERE id = $id LIMIT 1;";
        fetchCmd.Parameters.AddWithValue("$id", userId);
        if (fetchCmd.ExecuteScalar() is not string storedHash)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        if (!PasswordHasher.VerifyPassword(currentPassword, storedHash))
        {
            return new AuthOperationResult(false, "当前密码不正确。", null, "INVALID_CREDENTIALS");
        }

        var newHash = PasswordHasher.HashPassword(newPassword!);
        using var updateCmd = connection.CreateCommand();
        updateCmd.CommandText = "UPDATE users SET password_hash = $hash WHERE id = $id;";
        updateCmd.Parameters.AddWithValue("$hash", newHash);
        updateCmd.Parameters.AddWithValue("$id", userId);
        updateCmd.ExecuteNonQuery();

        return new AuthOperationResult(true, null, GetUserById(userId));
    }

    public AuthOperationResult SetPassword(string userId, string? newPassword)
    {
        var (pwOk, pwErr, pwCode) = ValidatePassword(newPassword);
        if (!pwOk)
        {
            return new AuthOperationResult(false, pwErr, null, pwCode);
        }

        var newHash = PasswordHasher.HashPassword(newPassword!);
        using var connection = OpenConnection();
        using var updateCmd = connection.CreateCommand();
        updateCmd.CommandText = "UPDATE users SET password_hash = $hash WHERE id = $id;";
        updateCmd.Parameters.AddWithValue("$hash", newHash);
        updateCmd.Parameters.AddWithValue("$id", userId);
        if (updateCmd.ExecuteNonQuery() != 1)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        return new AuthOperationResult(true, null, GetUserById(userId));
    }

    public AuthOperationResult DeleteAccount(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new AuthOperationResult(false, "无效的账户 ID。", null, "VALIDATION_ERROR");
        }

        using var connection = OpenConnection();
        using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT is_admin FROM users WHERE id = $id LIMIT 1;";
            checkCmd.Parameters.AddWithValue("$id", userId);
            var scalar = checkCmd.ExecuteScalar();
            if (scalar is null || scalar == DBNull.Value)
            {
                return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
            }

            if (Convert.ToInt64(scalar, CultureInfo.InvariantCulture) != 0)
            {
                return new AuthOperationResult(false, "若要删除账户，请先降级为非管理员账户。", null, "ADMIN_CANNOT_DELETE");
            }
        }

        using var deleteCmd = connection.CreateCommand();
        deleteCmd.CommandText = "DELETE FROM users WHERE id = $id;";
        deleteCmd.Parameters.AddWithValue("$id", userId);
        if (deleteCmd.ExecuteNonQuery() != 1)
        {
            return new AuthOperationResult(false, "该账户不存在或已被删除。", null, "NOT_FOUND");
        }

        AccountsChanged?.Invoke();
        return new AuthOperationResult(true, null, null);
    }

    public AuthOperationResult Authenticate(string? rawIdentifier, string? password)
    {
        var identifier = rawIdentifier?.Trim();
        if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrEmpty(password))
        {
            return new AuthOperationResult(false, "请输入账号和密码。", null, "INVALID_CREDENTIALS");
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, password_hash, created_at, is_admin
            FROM users
            WHERE LOWER(username) = LOWER($identifier) OR LOWER(email) = LOWER($identifier)
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$identifier", identifier);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return new AuthOperationResult(false, "账号或密码错误。", null, "INVALID_CREDENTIALS");
        }

        var passwordHash = reader.GetString(9);
        if (!PasswordHasher.VerifyPassword(password, passwordHash))
        {
            return new AuthOperationResult(false, "账号或密码错误。", null, "INVALID_CREDENTIALS");
        }

        var user = ReadUserRecord(reader, createdAtOrdinal: 10, isAdminOrdinal: 11);
        return new AuthOperationResult(true, null, user);
    }

    public AuthOperationResult AuthenticateByUserId(string userId, string? password)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrEmpty(password))
        {
            return new AuthOperationResult(false, "请输入密码。", null, "INVALID_CREDENTIALS");
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, password_hash, created_at, is_admin
            FROM users
            WHERE id = $id
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", userId);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return new AuthOperationResult(false, "账户不存在或已被删除。", null, "INVALID_CREDENTIALS");
        }

        var passwordHash = reader.GetString(9);
        if (!PasswordHasher.VerifyPassword(password, passwordHash))
        {
            return new AuthOperationResult(false, "密码错误。", null, "INVALID_CREDENTIALS");
        }

        var user = ReadUserRecord(reader, createdAtOrdinal: 10, isAdminOrdinal: 11);
        return new AuthOperationResult(true, null, user);
    }

    public UserRecord? GetUserById(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, created_at, is_admin
            FROM users
            WHERE id = $id
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", userId);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadUserRecord(reader, createdAtOrdinal: 9, isAdminOrdinal: 10) : null;
    }

    public IReadOnlyList<UserRecord> SearchUsers(string? query)
    {
        var trimmed = query?.Trim();
        using var connection = OpenConnection();
        using var cmd = connection.CreateCommand();

        if (string.IsNullOrEmpty(trimmed))
        {
            cmd.CommandText = """
                SELECT id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, created_at, is_admin
                FROM users
                ORDER BY created_at DESC;
                """;
        }
        else
        {
            var pattern = $"%{EscapeLike(trimmed)}%";
            cmd.CommandText = """
                SELECT id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, created_at, is_admin
                FROM users
                WHERE id LIKE $pattern ESCAPE '\'
                   OR COALESCE(username, '') LIKE $pattern ESCAPE '\'
                   OR COALESCE(email, '') LIKE $pattern ESCAPE '\'
                   OR COALESCE(first_name, '') LIKE $pattern ESCAPE '\'
                   OR COALESCE(middle_name, '') LIKE $pattern ESCAPE '\'
                   OR COALESCE(last_name, '') LIKE $pattern ESCAPE '\'
                ORDER BY created_at DESC;
                """;
            cmd.Parameters.AddWithValue("$pattern", pattern);
        }

        var results = new List<UserRecord>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            results.Add(ReadUserRecord(reader, createdAtOrdinal: 9, isAdminOrdinal: 10));
        }

        return results;
    }

    private static UserRecord ReadUserRecord(SqliteDataReader reader, int createdAtOrdinal, int isAdminOrdinal)
    {
        var id = reader.GetString(0);
        var email = reader.IsDBNull(1) ? null : reader.GetString(1);
        var username = reader.IsDBNull(2) ? null : reader.GetString(2);
        var firstName = reader.IsDBNull(3) ? null : reader.GetString(3);
        var middleName = reader.IsDBNull(4) ? null : reader.GetString(4);
        var lastName = reader.IsDBNull(5) ? null : reader.GetString(5);
        var birthDate = reader.IsDBNull(6) ? null : reader.GetString(6);
        var gender = reader.IsDBNull(7) ? null : reader.GetString(7);
        var preferredLanguage = reader.IsDBNull(8) ? "zh-CN" : NormalizeLanguage(reader.GetString(8));
        var createdAt = DateTimeOffset.Parse(
            reader.GetString(createdAtOrdinal),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
        var isAdmin = !reader.IsDBNull(isAdminOrdinal) && reader.GetInt64(isAdminOrdinal) != 0;

        return new UserRecord(id, email, username, firstName, middleName, lastName, birthDate, gender, preferredLanguage, createdAt, isAdmin);
    }

    private static (
        bool Ok,
        string? ErrorMessage,
        string? ErrorCode,
        string? FirstName,
        string? MiddleName,
        string? LastName,
        string? BirthDate,
        string? Gender) ValidateProfileFields(
        string? rawFirstName,
        string? rawMiddleName,
        string? rawLastName,
        string? rawBirthDate,
        string? rawGender,
        bool requireProfile)
    {
        var firstName = NormalizeOptionalField(rawFirstName);
        var middleName = NormalizeOptionalField(rawMiddleName);
        var lastName = NormalizeOptionalField(rawLastName);
        var birthDateText = NormalizeOptionalField(rawBirthDate);
        var gender = NormalizeOptionalField(rawGender)?.ToLowerInvariant();

        if (requireProfile && firstName is null)
        {
            return (false, "请输入您的名字。", "MISSING_FIRST_NAME", null, null, null, null, null);
        }

        if (firstName is not null && firstName.Length > MaxNameLength)
        {
            return (false, "名字不能超过 64 个字符。", "NAME_TOO_LONG", null, null, null, null, null);
        }

        if (middleName is not null && middleName.Length > MaxNameLength)
        {
            return (false, "中间名不能超过 64 个字符。", "NAME_TOO_LONG", null, null, null, null, null);
        }

        if (lastName is not null && lastName.Length > MaxNameLength)
        {
            return (false, "姓氏不能超过 64 个字符。", "NAME_TOO_LONG", null, null, null, null, null);
        }

        string? normalizedBirthDate = null;
        if (birthDateText is not null)
        {
            if (!DateOnly.TryParseExact(birthDateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                return (false, "请输入有效的出生日期（YYYY-MM-DD）。", "INVALID_BIRTH_DATE", null, null, null, null, null);
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            if (parsedDate > today || parsedDate.Year < 1900)
            {
                return (false, "出生日期超出有效范围。", "INVALID_BIRTH_DATE", null, null, null, null, null);
            }

            normalizedBirthDate = parsedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        else if (requireProfile)
        {
            return (false, "请选择您的出生日期。", "MISSING_BIRTH_DATE", null, null, null, null, null);
        }

        if (gender is not null)
        {
            if (!AllowedGenders.Contains(gender))
            {
                return (false, "请选择有效的性别选项。", "INVALID_GENDER", null, null, null, null, null);
            }
        }
        else if (requireProfile)
        {
            return (false, "请选择您的性别。", "MISSING_GENDER", null, null, null, null, null);
        }

        return (true, null, null, firstName, middleName, lastName, normalizedBirthDate, gender);
    }

    private static (bool Ok, string? ErrorMessage, string? ErrorCode, string? Username, string? Email) ValidateAndNormalizeIdentifiers(
        string? rawUsername,
        string? rawEmail,
        bool requireEmail)
    {
        string? email = null;
        if (!string.IsNullOrWhiteSpace(rawEmail))
        {
            var trimmedEmail = rawEmail.Trim();
            if (trimmedEmail.Length > MaxIdentifierLength)
            {
                return (false, "邮箱不能超过 64 个字符。", "EMAIL_TOO_LONG", null, null);
            }

            email = NormalizeEmail(trimmedEmail);
            if (email is null)
            {
                return (false, "请输入有效的邮箱地址。", "INVALID_EMAIL", null, null);
            }
        }
        else if (requireEmail)
        {
            return (false, "请输入邮箱地址。", "MISSING_EMAIL", null, null);
        }

        var username = NormalizeOptionalField(rawUsername);
        if (username is not null)
        {
            if (username.Length > MaxIdentifierLength)
            {
                return (false, "用户名不能超过 64 个字符。", "USERNAME_TOO_LONG", null, null);
            }

            if (!IsAlphanumeric(username))
            {
                return (false, "用户名只能包含字母和数字。", "INVALID_USERNAME", null, null);
            }
        }

        if (username is null && email is null)
        {
            return (false, "用户名和邮箱至少需要填写其中一项。", "MISSING_IDENTIFIER", null, null);
        }

        return (true, null, null, username, email);
    }

    private static AuthOperationResult? CheckIdentifierConflicts(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string? username,
        string? email,
        string? excludeUserId)
    {
        if (username is not null && IsFieldTaken(connection, transaction, "username", username, excludeUserId))
        {
            return new AuthOperationResult(false, "该用户名已被占用。", null, "USERNAME_CONFLICT");
        }

        if (email is not null && IsFieldTaken(connection, transaction, "email", email, excludeUserId))
        {
            return new AuthOperationResult(false, "该邮箱已被注册。", null, "EMAIL_CONFLICT");
        }

        return null;
    }

    private static long CountUsers(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT COUNT(*) FROM users;";
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void InsertUserRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string userId,
        string? email,
        string? username,
        string? firstName,
        string? middleName,
        string? lastName,
        string? birthDate,
        string? gender,
        string preferredLanguage,
        bool isAdmin,
        string passwordHash,
        string createdAt)
    {
        using var insertUserCmd = connection.CreateCommand();
        insertUserCmd.Transaction = transaction;
        insertUserCmd.CommandText = """
            INSERT INTO users (id, email, username, first_name, middle_name, last_name, birth_date, gender, preferred_language, is_admin, password_hash, created_at)
            VALUES ($id, $email, $username, $firstName, $middleName, $lastName, $birthDate, $gender, $preferredLanguage, $isAdmin, $passwordHash, $createdAt);
            """;
        insertUserCmd.Parameters.AddWithValue("$id", userId);
        insertUserCmd.Parameters.AddWithValue("$email", (object?)email ?? DBNull.Value);
        insertUserCmd.Parameters.AddWithValue("$username", (object?)username ?? DBNull.Value);
        insertUserCmd.Parameters.AddWithValue("$firstName", (object?)firstName ?? DBNull.Value);
        insertUserCmd.Parameters.AddWithValue("$middleName", (object?)middleName ?? DBNull.Value);
        insertUserCmd.Parameters.AddWithValue("$lastName", (object?)lastName ?? DBNull.Value);
        insertUserCmd.Parameters.AddWithValue("$birthDate", (object?)birthDate ?? DBNull.Value);
        insertUserCmd.Parameters.AddWithValue("$gender", (object?)gender ?? DBNull.Value);
        insertUserCmd.Parameters.AddWithValue("$preferredLanguage", preferredLanguage);
        insertUserCmd.Parameters.AddWithValue("$isAdmin", isAdmin ? 1 : 0);
        insertUserCmd.Parameters.AddWithValue("$passwordHash", passwordHash);
        insertUserCmd.Parameters.AddWithValue("$createdAt", createdAt);
        insertUserCmd.ExecuteNonQuery();
    }

    public static string NormalizeLanguage(string? rawLanguage) =>
        LocalizationService.NormalizeLanguage(rawLanguage);

    private static bool IsFieldTaken(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string columnName,
        string value,
        string? excludeUserId)
    {
        var comparison = string.Equals(columnName, "username", StringComparison.Ordinal)
            ? "LOWER(username) = LOWER($value)"
            : $"{columnName} = $value";

        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = excludeUserId is null
            ? $"SELECT 1 FROM users WHERE {comparison} LIMIT 1;"
            : $"SELECT 1 FROM users WHERE {comparison} AND id != $id LIMIT 1;";
        cmd.Parameters.AddWithValue("$value", value);
        if (excludeUserId is not null)
        {
            cmd.Parameters.AddWithValue("$id", excludeUserId);
        }

        return cmd.ExecuteScalar() is not null;
    }

    public static (bool Ok, string? ErrorMessage, string? ErrorCode) ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return (false, "密码至少8位（最长64位），且同时包含大小写英文字母和数字。", "WEAK_PASSWORD");
        }

        if (password.Length > MaxPasswordLength)
        {
            return (false, "密码不能超过 64 个字符。", "PASSWORD_TOO_LONG");
        }

        var hasLower = false;
        var hasUpper = false;
        var hasDigit = false;

        foreach (var ch in password)
        {
            if (ch < '\u0021' || ch > '\u007E')
            {
                return (false, "密码仅允许输入英文字母、数字和符号，不能包含空格。", "INVALID_PASSWORD_CHARS");
            }

            if (ch >= 'a' && ch <= 'z')
            {
                hasLower = true;
            }
            else if (ch >= 'A' && ch <= 'Z')
            {
                hasUpper = true;
            }
            else if (ch >= '0' && ch <= '9')
            {
                hasDigit = true;
            }
        }

        if (password.Length < MinPasswordLength || !hasLower || !hasUpper || !hasDigit)
        {
            return (false, "密码至少8位（最长64位），且同时包含大小写英文字母和数字。", "WEAK_PASSWORD");
        }

        return (true, null, null);
    }

    private static bool IsAlphanumeric(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        foreach (var ch in value)
        {
            var isAsciiLetter = (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z');
            var isDigit = ch >= '0' && ch <= '9';
            if (!isAsciiLetter && !isDigit)
            {
                return false;
            }
        }

        return true;
    }

    private static string? NormalizeOptionalField(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    private static string? NormalizeEmail(string rawEmail)
    {
        if (!MailAddress.TryCreate(rawEmail, out var mail) ||
            !string.Equals(mail.Address, rawEmail, StringComparison.OrdinalIgnoreCase) ||
            !mail.Host.Contains('.', StringComparison.Ordinal))
        {
            return null;
        }

        return mail.Address.ToLowerInvariant();
    }

    private static string EscapeLike(string value) =>
        value
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
}
