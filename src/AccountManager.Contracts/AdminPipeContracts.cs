using System.Globalization;
using System.Text.Json.Serialization;

namespace AccountManager.Contracts;

public sealed record UserViewDto(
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
    [JsonIgnore]
    public string PrimaryAccount => Username ?? Email ?? Id;

    [JsonIgnore]
    public string FullNameDisplay
    {
        get
        {
            var full = string.Join(" ", new[] { FirstName, MiddleName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return string.IsNullOrWhiteSpace(full) ? "-" : full;
        }
    }

    [JsonIgnore]
    public string CreatedAtText => CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    [JsonIgnore]
    public string EmailDisplay => string.IsNullOrWhiteSpace(Email) ? "-" : Email;

    [JsonIgnore]
    public string UsernameDisplay => string.IsNullOrWhiteSpace(Username) ? "-" : Username;

    [JsonIgnore]
    public string BirthDateDisplay => string.IsNullOrWhiteSpace(BirthDate) ? "-" : BirthDate;

    [JsonIgnore]
    public string GenderDisplay => LocalizationService.FormatGender(Gender);
}

public sealed record OAuthAppViewDto(
    string Id,
    string ClientId,
    string? ClientSecret,
    string DisplayName,
    string? IconUrl,
    string RedirectUris,
    DateTimeOffset CreatedAt)
{
    [JsonIgnore]
    public string SecretDisplay => string.IsNullOrWhiteSpace(ClientSecret) ? "PKCE" : ClientSecret;

    [JsonIgnore]
    public IReadOnlyList<string> RedirectUriList =>
        RedirectUris.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [JsonIgnore]
    public string RedirectUrisSummary
    {
        get
        {
            var list = RedirectUriList;
            return list.Count == 0 ? "-" : string.Join(", ", list);
        }
    }

    [JsonIgnore]
    public string CreatedAtText => CreatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public bool IsSystem => string.Equals(ClientId, KernelConstants.AdminDashboardClientId, StringComparison.OrdinalIgnoreCase);
}

public sealed record FaviconStatusDto(
    bool HasCustomFavicon,
    string? ContentType,
    byte[]? IconBytes);

public sealed record SaveFaviconCommand(
    byte[]? IconBytes,
    string? Extension);

public sealed record KernelStatusDto(
    string BaseDirectory,
    int ProcessId,
    ServerConfig Config,
    string? StartupWarning,
    long AccountsVersion,
    long OAuthAppsVersion,
    bool HasCustomFavicon = false);

public sealed record KernelVersionsDto(
    long AccountsVersion,
    long OAuthAppsVersion);

public sealed record CreateUserCommand(
    string? Username,
    string? Email,
    string? Password,
    string? FirstName,
    string? MiddleName,
    string? LastName,
    string? BirthDate,
    string? Gender);

public sealed record UpdateUserCommand(
    string Id,
    string? Email,
    string? Username,
    string? NewPassword,
    string? FirstName,
    string? MiddleName,
    string? LastName,
    string? BirthDate,
    string? Gender,
    bool IsAdmin = false);

public sealed record UpsertOAuthAppCommand(
    string? Id,
    string DisplayName,
    string? IconUrl,
    string ClientId,
    string? ClientSecret,
    string RedirectUris);

public sealed record SendTestEmailCommand(
    SmtpConfig Smtp,
    string Recipient);

public static class PipeActions
{
    public const string GetStatus = "get_status";
    public const string GetVersions = "get_versions";
    public const string SaveConfig = "save_config";
    public const string SendTestEmail = "send_test_email";
    public const string ListUsers = "list_users";
    public const string CreateUser = "create_user";
    public const string UpdateUser = "update_user";
    public const string DeleteUser = "delete_user";
    public const string ListOAuthApps = "list_oauth_apps";
    public const string CreateOAuthApp = "create_oauth_app";
    public const string UpdateOAuthApp = "update_oauth_app";
    public const string DeleteOAuthApp = "delete_oauth_app";
    public const string MoveOAuthApp = "move_oauth_app";
    public const string GetFavicon = "get_favicon";
    public const string SaveFavicon = "save_favicon";
    public const string GetPolicyDocs = "get_policy_docs";
    public const string SavePolicyDocs = "save_policy_docs";
    public const string Shutdown = "shutdown";
}

public sealed record AdminPipeRequest(
    string Action,
    string? SearchQuery = null,
    string? TargetId = null,
    ServerConfig? Config = null,
    CreateUserCommand? CreateUser = null,
    UpdateUserCommand? UpdateUser = null,
    UpsertOAuthAppCommand? UpsertOAuthApp = null,
    SendTestEmailCommand? SendTestEmail = null,
    SaveFaviconCommand? SaveFavicon = null,
    PolicyDocsDto? PolicyDocs = null,
    bool? MoveUp = null);

public sealed record AdminPipeResponse(
    bool Success,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    KernelStatusDto? Status = null,
    KernelVersionsDto? Versions = null,
    ServerConfig? Config = null,
    List<UserViewDto>? Users = null,
    UserViewDto? User = null,
    List<OAuthAppViewDto>? OAuthApps = null,
    OAuthAppViewDto? OAuthApp = null,
    FaviconStatusDto? Favicon = null,
    PolicyDocsDto? PolicyDocs = null);

[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(ServerConfig))]
[JsonSerializable(typeof(SmtpConfig))]
[JsonSerializable(typeof(ThemeConfig))]
[JsonSerializable(typeof(EmailThemeConfig))]
[JsonSerializable(typeof(EmailNotificationsConfig))]
[JsonSerializable(typeof(FaviconStatusDto))]
[JsonSerializable(typeof(SaveFaviconCommand))]
[JsonSerializable(typeof(PolicyDocsDto))]
[JsonSerializable(typeof(UserViewDto))]
[JsonSerializable(typeof(List<UserViewDto>))]
[JsonSerializable(typeof(OAuthAppViewDto))]
[JsonSerializable(typeof(List<OAuthAppViewDto>))]
[JsonSerializable(typeof(KernelStatusDto))]
[JsonSerializable(typeof(KernelVersionsDto))]
[JsonSerializable(typeof(CreateUserCommand))]
[JsonSerializable(typeof(UpdateUserCommand))]
[JsonSerializable(typeof(UpsertOAuthAppCommand))]
[JsonSerializable(typeof(SendTestEmailCommand))]
[JsonSerializable(typeof(AdminPipeRequest))]
[JsonSerializable(typeof(AdminPipeResponse))]
public sealed partial class ContractsJsonContext : JsonSerializerContext;
