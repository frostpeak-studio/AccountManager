using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization.Metadata;
using AccountManager.Contracts;
using AccountManager.Core.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace AccountManager.Core.Web;

public static class AdminRoutes
{
    public const string AdminAuthScheme = "FrostPeak.Account.AdminAuth";

    private sealed record PendingAdminOAuthState(
        string State,
        string CodeVerifier,
        string RedirectUri,
        DateTimeOffset ExpiresAt);

    private static readonly ConcurrentDictionary<string, PendingAdminOAuthState> PendingOAuthStates = new();

    public sealed record AdminMoveOAuthAppRequest(string? Direction);

    public sealed record AdminLoginRequest(string? Identifier, string? Password);

    public sealed record AdminSetupInitRequest(
        string? Username,
        string? Email,
        string? Password,
        string? FirstName,
        string? MiddleName,
        string? LastName,
        string? BirthDate,
        string? Gender);

    public sealed record AdminSetupStatusResponse(bool HasUsers);

    public sealed record AdminStatusResponse(
        string ProductName,
        string Version,
        int ProcessId,
        string Language,
        string VisitorListenUrl,
        string AdminListenUrl,
        bool EnableAdminPanel,
        bool AllowAdminPanelPublicAccess,
        string PublicBaseUrl,
        string BrandName,
        bool HasCustomFavicon,
        string? StartupWarning,
        int UsersCount,
        int OAuthAppsCount);

    public sealed record AdminLanguageRequest(string? Language);

    public sealed record AdminStyleResponse(
        string BrandName,
        ThemeConfig Theme,
        bool HasCustomFavicon);

    public sealed record AdminStyleUpdateRequest(
        string? BrandName,
        ThemeConfig? Theme);

    public sealed record AdminFaviconStatusResponse(
        bool HasCustomFavicon,
        string? ContentType);

    public sealed record AdminSmtpViewDto(
        string Host,
        int Port,
        string SecurityMode,
        string FromEmail,
        string FromName,
        string Username,
        bool HasPassword,
        bool IsConfigured,
        string SummaryText);

    public sealed record AdminEmailConfigResponse(
        AdminSmtpViewDto Smtp,
        EmailNotificationsConfig Notifications,
        EmailThemeConfig EmailTheme);

    public sealed record AdminSmtpUpdateRequest(
        string? Host,
        int Port,
        string? SecurityMode,
        string? FromEmail,
        string? FromName,
        string? Username,
        string? Password);

    public sealed record AdminSmtpTestRequest(
        string? Recipient,
        AdminSmtpUpdateRequest? Smtp = null);

    public sealed record AdminOAuthEndpointsResponse(
        string BaseUrl,
        string Discovery,
        string Jwks,
        string Authorize,
        string Token,
        string UserInfo,
        string Revocation);

    public sealed record AdminGeneratedCredentialsResponse(
        string ClientId,
        string ClientSecret);

    public sealed record AdminOAuthAppsListResponse(List<OAuthAppViewDto> Apps);

    public sealed record AdminOAuthAppItemResponse(OAuthAppViewDto App);

    public sealed record AdminOAuthAppRequest(
        string? DisplayName,
        string? IconUrl,
        string? ClientId,
        string? ClientSecret,
        string? RedirectUris);

    public sealed record AdminUsersListResponse(List<UserViewDto> Users);

    public sealed record AdminUserItemResponse(UserViewDto User);

    public sealed record AdminCreateUserRequest(
        string? Username,
        string? Email,
        string? Password,
        string? FirstName,
        string? MiddleName,
        string? LastName,
        string? BirthDate,
        string? Gender);

    public sealed record AdminUpdateUserRequest(
        string? Email,
        string? Username,
        string? NewPassword,
        string? FirstName,
        string? MiddleName,
        string? LastName,
        string? BirthDate,
        string? Gender,
        bool IsAdmin);

    public sealed record AdminNetworkConfigDto(
        string ListenIp,
        int ListenPort,
        int AdminPanelPort,
        string PublicBaseUrl);

    public sealed record AdminNetworkSaveResponse(
        AdminNetworkConfigDto Config,
        bool AdminListenerRestarting);

    public static void MapAdminRoutes(this WebApplication app, KernelHost host)
    {
        var api = app.MapGroup("/api/admin/v1");

        api.MapGet("/health", () => Results.Json(
            new ApiNullResponse(true, "OK", "Admin panel API is running.", null),
            CoreJsonContext.Default.ApiNullResponse));

        api.MapGet("/setup/status", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var hasUsers = host.Database.SearchUsers(null).Count > 0;
            return Ok(new AdminSetupStatusResponse(hasUsers), CoreJsonContext.Default.ApiResponseAdminSetupStatusResponse);
        });

        api.MapPost("/setup/init-admin", async (HttpContext context, AdminSetupInitRequest request) =>
        {
            if (host.Database.SearchUsers(null).Count > 0)
            {
                return Fail(StatusCodes.Status409Conflict, "ALREADY_INITIALIZED", "系统已存在账户，无法使用初始化接口。");
            }

            if (string.IsNullOrWhiteSpace(request.Password))
            {
                return Fail(StatusCodes.Status400BadRequest, "PASSWORD_REQUIRED", "请设置管理员密码。");
            }

            var created = host.Database.CreateAccount(
                request.Username,
                request.Email,
                request.Password,
                request.FirstName,
                request.MiddleName,
                request.LastName,
                request.BirthDate,
                request.Gender,
                host.CurrentConfig.Language);

            if (!created.Success || created.User is null)
            {
                return Fail(StatusCodes.Status400BadRequest, created.ErrorCode ?? "VALIDATION_ERROR", created.ErrorMessage ?? "创建管理员失败。");
            }

            await SignInAdminSessionAsync(context, created.User);
            return Ok(new UserPayload(AuthRoutes.UserDto.FromRecord(created.User)), CoreJsonContext.Default.ApiResponseUserPayload);
        });

        api.MapGet("/auth/oauth/login", (HttpContext context) =>
        {
            var appRecord = host.Database.GetOAuthAppByClientId(KernelConstants.AdminDashboardClientId);
            if (appRecord is null)
            {
                return Results.Redirect("/?oauth_error=missing_app");
            }

            var callbackUrl = $"{context.Request.Scheme}://{context.Request.Host}/api/admin/v1/auth/oauth/callback";
            if (!OAuthService.IsRedirectUriAllowed(appRecord, callbackUrl))
            {
                return Results.Redirect("/?oauth_error=redirect_uri_not_allowed");
            }

            CleanupExpiredOAuthStates();
            var state = WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(24));
            var codeVerifier = WebAuthnService.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            var codeChallenge = WebAuthnService.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));

            PendingOAuthStates[state] = new PendingAdminOAuthState(
                state,
                codeVerifier,
                callbackUrl,
                DateTimeOffset.UtcNow.AddMinutes(10));

            var cfg = host.CurrentConfig;
            string visitorBaseUrl;
            if (!string.IsNullOrWhiteSpace(cfg.PublicBaseUrl))
            {
                visitorBaseUrl = cfg.PublicBaseUrl.TrimEnd('/');
            }
            else
            {
                var reqHost = context.Request.Host.Host;
                if (reqHost.Contains(':') && !reqHost.StartsWith('['))
                {
                    reqHost = $"[{reqHost}]";
                }
                visitorBaseUrl = $"{context.Request.Scheme}://{reqHost}:{cfg.ListenPort}";
            }

            var authorizeUrl = OAuthService.AppendQueryParams(
                $"{visitorBaseUrl}/oauth/authorize",
                new Dictionary<string, string?>
                {
                    ["client_id"] = appRecord.ClientId,
                    ["redirect_uri"] = callbackUrl,
                    ["response_type"] = "code",
                    ["scope"] = "openid profile email",
                    ["state"] = state,
                    ["code_challenge"] = codeChallenge,
                    ["code_challenge_method"] = "S256"
                });

            return Results.Redirect(authorizeUrl);
        });

        api.MapGet("/auth/oauth/callback", async (HttpContext context, string? code, string? state, string? error) =>
        {
            if (!string.IsNullOrWhiteSpace(error))
            {
                return Results.Redirect($"/?oauth_error={Uri.EscapeDataString(error)}");
            }

            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state) ||
                !PendingOAuthStates.TryRemove(state.Trim(), out var pendingState) ||
                pendingState.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                return Results.Redirect("/?oauth_error=invalid_state");
            }

            var pendingCode = host.OAuthService.ConsumeAuthorizationCode(code);
            if (pendingCode is null ||
                !string.Equals(pendingCode.ClientId, KernelConstants.AdminDashboardClientId, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(pendingCode.RedirectUri, pendingState.RedirectUri, StringComparison.Ordinal) ||
                !OAuthService.VerifyPkce(pendingCode.CodeChallenge, pendingCode.CodeChallengeMethod, pendingState.CodeVerifier))
            {
                return Results.Redirect("/?oauth_error=invalid_grant");
            }

            var user = host.Database.GetUserById(pendingCode.UserId);
            if (user is null)
            {
                return Results.Redirect("/?oauth_error=user_not_found");
            }

            await SignInAdminSessionAsync(context, user);
            return Results.Redirect("/");
        });

        api.MapPost("/auth/login", async (HttpContext context, AdminLoginRequest request) =>
        {
            var result = host.Database.Authenticate(request.Identifier, request.Password);
            if (!result.Success || result.User is null)
            {
                return Fail(StatusCodes.Status401Unauthorized, result.ErrorCode ?? "INVALID_CREDENTIALS", result.ErrorMessage ?? "账号或密码错误。");
            }

            await SignInAdminSessionAsync(context, result.User);
            return Ok(new UserPayload(AuthRoutes.UserDto.FromRecord(result.User)), CoreJsonContext.Default.ApiResponseUserPayload);
        });

        api.MapPost("/auth/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(AdminAuthScheme);
            return Results.Json(new ApiNullResponse(true, "OK", "已退出登录。", null), CoreJsonContext.Default.ApiNullResponse);
        });

        api.MapGet("/auth/me", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            if (context.User.Identity?.IsAuthenticated != true)
            {
                return Fail(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "请先登录。");
            }

            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Fail(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "登录会话无效。");
            }

            var user = host.Database.GetUserById(userId);
            if (user is null)
            {
                return Fail(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "账户不存在或已被删除。");
            }

            return Ok(new UserPayload(AuthRoutes.UserDto.FromRecord(user)), CoreJsonContext.Default.ApiResponseUserPayload);
        });

        api.MapGet("/status", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var status = host.GetStatus();
            var cfg = status.Config;
            var payload = new AdminStatusResponse(
                KernelConstants.ProductName,
                KernelConstants.CurrentAppVersion,
                status.ProcessId,
                cfg.Language,
                cfg.ListenUrl,
                cfg.AdminListenUrl,
                cfg.EnableAdminPanel,
                cfg.AllowAdminPanelPublicAccess,
                cfg.PublicBaseUrl,
                cfg.BrandName,
                status.HasCustomFavicon,
                status.StartupWarning,
                host.Database.SearchUsers(null).Count,
                host.Database.SearchOAuthApps(null).Count);
            return Ok(payload, CoreJsonContext.Default.ApiResponseAdminStatusResponse);
        });

        api.MapPut("/config/language", async (HttpContext context, AdminLanguageRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            if (!LocalizationService.TryMapLanguage(request.Language, out var mapped))
            {
                return Fail(StatusCodes.Status400BadRequest, "INVALID_LANGUAGE", "不支持的语言代码。");
            }

            var nextConfig = host.CurrentConfig with { Language = mapped };
            var (ok, err) = await host.ApplyConfigAsync(nextConfig);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "CONFIG_ERROR", err ?? "保存语言设置失败。");
            }

            return Ok(new PreferredLanguageResponse(host.CurrentConfig.Language), CoreJsonContext.Default.ApiResponsePreferredLanguageResponse);
        });

        api.MapGet("/style", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var cfg = host.CurrentConfig;
            return Ok(
                new AdminStyleResponse(cfg.BrandName, cfg.Theme, host.FaviconService.HasCustomFavicon),
                CoreJsonContext.Default.ApiResponseAdminStyleResponse);
        });

        api.MapPut("/style", async (HttpContext context, AdminStyleUpdateRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var brandName = host.CurrentConfig.BrandName;
            if (request.BrandName is not null)
            {
                if (!ServerConfigValidator.TryValidateBrandName(request.BrandName, out var validBrand, out var brandErr))
                {
                    return Fail(StatusCodes.Status400BadRequest, "INVALID_BRAND", brandErr ?? "品牌名称无效。");
                }

                brandName = validBrand;
            }

            var theme = host.CurrentConfig.Theme;
            if (request.Theme is not null)
            {
                var t = request.Theme;
                if (!ServerConfigValidator.TryValidateTheme(
                        t.RadiusPx.ToString(CultureInfo.InvariantCulture),
                        t.Accent,
                        t.AccentHover,
                        t.OnAccent,
                        t.LightBgColor,
                        t.LightTextColor,
                        t.LightCardBg,
                        t.LightBorderColor,
                        t.LightDropdownBg,
                        t.LightInputBg,
                        t.DarkBgColor,
                        t.DarkTextColor,
                        t.DarkCardBg,
                        t.DarkBorderColor,
                        t.DarkDropdownBg,
                        t.DarkInputBg,
                        out var validTheme,
                        out var themeErr) || validTheme is null)
                {
                    return Fail(StatusCodes.Status400BadRequest, "INVALID_THEME", themeErr ?? "样式配置无效。");
                }

                theme = validTheme;
            }

            var nextConfig = host.CurrentConfig with { BrandName = brandName, Theme = theme };
            var (ok, err) = await host.ApplyConfigAsync(nextConfig);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "CONFIG_ERROR", err ?? "保存样式失败。");
            }

            return Ok(
                new AdminStyleResponse(host.CurrentConfig.BrandName, host.CurrentConfig.Theme, host.FaviconService.HasCustomFavicon),
                CoreJsonContext.Default.ApiResponseAdminStyleResponse);
        });

        api.MapPost("/style/reset", async (HttpContext context) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var nextConfig = host.CurrentConfig with { Theme = new ThemeConfig() };
            var (ok, err) = await host.ApplyConfigAsync(nextConfig);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "CONFIG_ERROR", err ?? "恢复默认样式失败。");
            }

            return Ok(
                new AdminStyleResponse(host.CurrentConfig.BrandName, host.CurrentConfig.Theme, host.FaviconService.HasCustomFavicon),
                CoreJsonContext.Default.ApiResponseAdminStyleResponse);
        });

        api.MapGet("/favicon", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            if (host.FaviconService.TryGetActiveFavicon(out var customBytes, out var customMime))
            {
                return Results.File(customBytes, customMime);
            }

            var defaultPath = Path.Combine(AppContext.BaseDirectory, "wwwroot", "favicon.ico");
            if (File.Exists(defaultPath))
            {
                return Results.File(defaultPath, "image/x-icon");
            }

            return Results.NotFound();
        });

        api.MapPost("/favicon", async (HttpContext context) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            if (!context.Request.HasFormContentType)
            {
                return Fail(StatusCodes.Status400BadRequest, "INVALID_REQUEST", "请使用 multipart/form-data 上传图标文件。");
            }

            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
            {
                return Fail(StatusCodes.Status400BadRequest, "EMPTY_FILE", "请选择要上传的图标文件。");
            }

            if (file.Length > CustomFaviconService.MaxFaviconBytes)
            {
                return Fail(StatusCodes.Status400BadRequest, "FILE_TOO_LARGE", LocalizationService.T("StyleFaviconTooLarge"));
            }

            await using var ms = new MemoryStream();
            await file.CopyToAsync(ms, context.RequestAborted);
            var ext = Path.GetExtension(file.FileName);
            var (ok, status, err) = host.FaviconService.SaveOrClear(ms.ToArray(), ext);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "FAVICON_ERROR", err ?? "图标保存失败。");
            }

            return Ok(
                new AdminFaviconStatusResponse(status.HasCustomFavicon, status.ContentType),
                CoreJsonContext.Default.ApiResponseAdminFaviconStatusResponse);
        });

        api.MapDelete("/favicon", (HttpContext context) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var (ok, status, err) = host.FaviconService.SaveOrClear(null, null);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "FAVICON_ERROR", err ?? "恢复默认图标失败。");
            }

            return Ok(
                new AdminFaviconStatusResponse(status.HasCustomFavicon, status.ContentType),
                CoreJsonContext.Default.ApiResponseAdminFaviconStatusResponse);
        });

        api.MapGet("/email/config", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var cfg = host.CurrentConfig;
            return Ok(
                new AdminEmailConfigResponse(ToMaskedSmtpDto(cfg.Smtp), cfg.EmailNotifications, cfg.EmailTheme),
                CoreJsonContext.Default.ApiResponseAdminEmailConfigResponse);
        });

        api.MapPut("/email/smtp", async (HttpContext context, AdminSmtpUpdateRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            if (!ServerConfigValidator.TryValidateSmtp(
                    request.Host,
                    request.Port.ToString(CultureInfo.InvariantCulture),
                    request.SecurityMode,
                    request.FromEmail,
                    request.FromName,
                    request.Username,
                    request.Password,
                    host.CurrentConfig.Smtp.Password,
                    out var validatedSmtp,
                    out var smtpErr) ||
                validatedSmtp is null)
            {
                return Fail(StatusCodes.Status400BadRequest, "INVALID_SMTP", smtpErr ?? "发件配置无效。");
            }

            var nextConfig = host.CurrentConfig with { Smtp = validatedSmtp };
            var (ok, err) = await host.ApplyConfigAsync(nextConfig);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "CONFIG_ERROR", err ?? "保存发件配置失败。");
            }

            return Ok(
                new AdminEmailConfigResponse(
                    ToMaskedSmtpDto(host.CurrentConfig.Smtp),
                    host.CurrentConfig.EmailNotifications,
                    host.CurrentConfig.EmailTheme),
                CoreJsonContext.Default.ApiResponseAdminEmailConfigResponse);
        });

        api.MapPost("/email/smtp/test", async (HttpContext context, AdminSmtpTestRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var recipient = request.Recipient?.Trim();
            if (string.IsNullOrWhiteSpace(recipient) || !recipient.Contains('@'))
            {
                return Fail(StatusCodes.Status400BadRequest, "INVALID_RECIPIENT", "请输入有效的测试收件邮箱。");
            }

            SmtpConfig smtpToTest;
            if (request.Smtp is not null)
            {
                if (!ServerConfigValidator.TryValidateSmtp(
                        request.Smtp.Host,
                        request.Smtp.Port.ToString(CultureInfo.InvariantCulture),
                        request.Smtp.SecurityMode,
                        request.Smtp.FromEmail,
                        request.Smtp.FromName,
                        request.Smtp.Username,
                        request.Smtp.Password,
                        host.CurrentConfig.Smtp.Password,
                        out var validatedSmtp,
                        out var smtpErr) ||
                    validatedSmtp is null)
                {
                    return Fail(StatusCodes.Status400BadRequest, "INVALID_SMTP", smtpErr ?? "发件配置无效。");
                }

                smtpToTest = validatedSmtp;
            }
            else
            {
                smtpToTest = host.CurrentConfig.Smtp;
            }

            if (!smtpToTest.IsConfigured)
            {
                return Fail(StatusCodes.Status400BadRequest, "SMTP_NOT_CONFIGURED", "尚未配置 SMTP 发件服务器。");
            }

            try
            {
                await host.EmailService.SendTestEmailAsync(smtpToTest, recipient, context.RequestAborted);
                return Results.Json(new ApiNullResponse(true, "OK", "测试邮件已发送。", null), CoreJsonContext.Default.ApiNullResponse);
            }
            catch (Exception ex)
            {
                return Fail(StatusCodes.Status502BadGateway, "SMTP_SEND_FAILED", ex.Message);
            }
        });

        api.MapPut("/email/notifications", async (HttpContext context, EmailNotificationsConfig request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var nextConfig = host.CurrentConfig with { EmailNotifications = request };
            var (ok, err) = await host.ApplyConfigAsync(nextConfig);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "INVALID_NOTIFICATIONS", err ?? "保存发件类型配置失败。");
            }

            return Ok(
                new AdminEmailConfigResponse(
                    ToMaskedSmtpDto(host.CurrentConfig.Smtp),
                    host.CurrentConfig.EmailNotifications,
                    host.CurrentConfig.EmailTheme),
                CoreJsonContext.Default.ApiResponseAdminEmailConfigResponse);
        });

        api.MapPut("/email/theme", async (HttpContext context, EmailThemeConfig request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            if (!ServerConfigValidator.TryValidateEmailTheme(
                    request.OuterBgColor,
                    request.CardBgColor,
                    request.BorderColor,
                    request.TextColor,
                    request.SecondaryTextColor,
                    request.FooterTextColor,
                    request.AccentColor,
                    request.OnAccentColor,
                    out var validEmailTheme,
                    out var themeErr) || validEmailTheme is null)
            {
                return Fail(StatusCodes.Status400BadRequest, "INVALID_EMAIL_THEME", themeErr ?? "邮件颜色配置无效。");
            }

            var nextConfig = host.CurrentConfig with { EmailTheme = validEmailTheme };
            var (ok, err) = await host.ApplyConfigAsync(nextConfig);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "CONFIG_ERROR", err ?? "保存邮件颜色失败。");
            }

            return Ok(
                new AdminEmailConfigResponse(
                    ToMaskedSmtpDto(host.CurrentConfig.Smtp),
                    host.CurrentConfig.EmailNotifications,
                    host.CurrentConfig.EmailTheme),
                CoreJsonContext.Default.ApiResponseAdminEmailConfigResponse);
        });

        api.MapPost("/email/theme/reset", async (HttpContext context) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var nextConfig = host.CurrentConfig with { EmailTheme = new EmailThemeConfig() };
            var (ok, err) = await host.ApplyConfigAsync(nextConfig);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "CONFIG_ERROR", err ?? "恢复默认邮件颜色失败。");
            }

            return Ok(
                new AdminEmailConfigResponse(
                    ToMaskedSmtpDto(host.CurrentConfig.Smtp),
                    host.CurrentConfig.EmailNotifications,
                    host.CurrentConfig.EmailTheme),
                CoreJsonContext.Default.ApiResponseAdminEmailConfigResponse);
        });

        api.MapGet("/policy", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            return Ok(host.PolicyStore.GetCurrent(), CoreJsonContext.Default.ApiResponsePolicyDocsDto);
        });

        api.MapPut("/policy", (HttpContext context, PolicyDocsDto request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var (ok, saved, err) = host.PolicyStore.Save(request);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "POLICY_ERROR", err ?? "保存隐私政策失败。");
            }

            return Ok(saved, CoreJsonContext.Default.ApiResponsePolicyDocsDto);
        });

        api.MapPost("/policy/reset", (HttpContext context) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var (ok, saved, err) = host.PolicyStore.Save(PolicyDefaults.CreateDefault());
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "POLICY_ERROR", err ?? "恢复默认隐私政策失败。");
            }

            return Ok(saved, CoreJsonContext.Default.ApiResponsePolicyDocsDto);
        });

        api.MapGet("/oauth/endpoints", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var cfg = host.CurrentConfig;
            var baseUrl = !string.IsNullOrWhiteSpace(cfg.PublicBaseUrl)
                ? cfg.PublicBaseUrl.TrimEnd('/')
                : cfg.ListenUrl.TrimEnd('/');

            var payload = new AdminOAuthEndpointsResponse(
                baseUrl,
                $"{baseUrl}/.well-known/openid-configuration",
                $"{baseUrl}/.well-known/jwks.json",
                $"{baseUrl}/oauth/authorize",
                $"{baseUrl}/api/v1/oauth/token",
                $"{baseUrl}/api/v1/oauth/userinfo",
                $"{baseUrl}/api/v1/oauth/revoke");
            return Ok(payload, CoreJsonContext.Default.ApiResponseAdminOAuthEndpointsResponse);
        });

        api.MapGet("/oauth/apps", (HttpContext context, string? q) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var apps = host.Database.SearchOAuthApps(q)
                .Select(ToOAuthAppDto)
                .ToList();
            return Ok(new AdminOAuthAppsListResponse(apps), CoreJsonContext.Default.ApiResponseAdminOAuthAppsListResponse);
        });

        api.MapPost("/oauth/apps", (HttpContext context, AdminOAuthAppRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var res = host.Database.CreateOAuthApp(
                request.DisplayName,
                request.IconUrl,
                request.ClientId,
                request.ClientSecret,
                request.RedirectUris);

            if (!res.Success || res.App is null)
            {
                return Fail(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", res.ErrorMessage ?? "创建授权应用失败。");
            }

            return Ok(new AdminOAuthAppItemResponse(ToOAuthAppDto(res.App)), CoreJsonContext.Default.ApiResponseAdminOAuthAppItemResponse);
        });

        api.MapPut("/oauth/apps/{id}", (HttpContext context, string id, AdminOAuthAppRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var res = host.Database.UpdateOAuthApp(
                id,
                request.DisplayName,
                request.IconUrl,
                request.ClientId,
                request.ClientSecret,
                request.RedirectUris);

            if (!res.Success || res.App is null)
            {
                return Fail(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", res.ErrorMessage ?? "更新授权应用失败。");
            }

            return Ok(new AdminOAuthAppItemResponse(ToOAuthAppDto(res.App)), CoreJsonContext.Default.ApiResponseAdminOAuthAppItemResponse);
        });

        api.MapDelete("/oauth/apps/{id}", (HttpContext context, string id) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var res = host.Database.DeleteOAuthApp(id);
            if (!res.Success)
            {
                return Fail(StatusCodes.Status400BadRequest, "DELETE_ERROR", res.ErrorMessage ?? "删除授权应用失败。");
            }

            return Results.Json(new ApiNullResponse(true, "OK", "已删除。", null), CoreJsonContext.Default.ApiNullResponse);
        });

        api.MapPost("/oauth/apps/{id}/move", (HttpContext context, string id, AdminMoveOAuthAppRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var moveUp = string.Equals(request.Direction?.Trim(), "up", StringComparison.OrdinalIgnoreCase);
            var moveDown = string.Equals(request.Direction?.Trim(), "down", StringComparison.OrdinalIgnoreCase);
            if (!moveUp && !moveDown)
            {
                return Fail(StatusCodes.Status400BadRequest, "INVALID_DIRECTION", "移动方向仅支持 up 或 down。");
            }

            var res = host.Database.MoveOAuthApp(id, moveUp);
            if (!res.Success)
            {
                return Fail(StatusCodes.Status400BadRequest, "MOVE_ERROR", res.ErrorMessage ?? "移动授权应用失败。");
            }

            return Results.Json(new ApiNullResponse(true, "OK", "已调整顺序。", null), CoreJsonContext.Default.ApiNullResponse);
        });

        api.MapPost("/oauth/generate-credentials", (HttpContext context) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            return Ok(
                new AdminGeneratedCredentialsResponse(
                    OAuthCredentialHelper.GenerateOAuthClientId(),
                    OAuthCredentialHelper.GenerateOAuthClientSecret()),
                CoreJsonContext.Default.ApiResponseAdminGeneratedCredentialsResponse);
        });

        api.MapGet("/users", (HttpContext context, string? q) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var users = host.Database.SearchUsers(q)
                .Select(ToUserViewDto)
                .ToList();
            return Ok(new AdminUsersListResponse(users), CoreJsonContext.Default.ApiResponseAdminUsersListResponse);
        });

        api.MapPost("/users", (HttpContext context, AdminCreateUserRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var res = host.Database.CreateAccount(
                request.Username,
                request.Email,
                request.Password,
                request.FirstName,
                request.MiddleName,
                request.LastName,
                request.BirthDate,
                request.Gender);

            if (!res.Success || res.User is null)
            {
                return Fail(StatusCodes.Status400BadRequest, res.ErrorCode ?? "VALIDATION_ERROR", res.ErrorMessage ?? "创建账户失败。");
            }

            return Ok(new AdminUserItemResponse(ToUserViewDto(res.User)), CoreJsonContext.Default.ApiResponseAdminUserItemResponse);
        });

        api.MapPut("/users/{id}", (HttpContext context, string id, AdminUpdateUserRequest request) =>
        {
            var guard = RequireAdmin(context, host.Database, out var currentAdmin);
            if (guard is not null)
            {
                return guard;
            }

            if (string.Equals(id, currentAdmin!.Id, StringComparison.Ordinal) && !request.IsAdmin)
            {
                return Fail(StatusCodes.Status400BadRequest, "CANNOT_SELF_DEMOTE", "管理员不能自行降级，必须由其他管理员进行操作。");
            }

            var res = host.Database.UpdateAccount(
                id,
                request.Email,
                request.Username,
                request.NewPassword,
                request.FirstName,
                request.MiddleName,
                request.LastName,
                request.BirthDate,
                request.Gender,
                request.IsAdmin);

            if (!res.Success || res.User is null)
            {
                return Fail(StatusCodes.Status400BadRequest, res.ErrorCode ?? "VALIDATION_ERROR", res.ErrorMessage ?? "更新账户失败。");
            }

            return Ok(new AdminUserItemResponse(ToUserViewDto(res.User)), CoreJsonContext.Default.ApiResponseAdminUserItemResponse);
        });

        api.MapDelete("/users/{id}", (HttpContext context, string id) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var res = host.Database.DeleteAccount(id);
            if (!res.Success)
            {
                var statusCode = string.Equals(res.ErrorCode, "NOT_FOUND", StringComparison.Ordinal)
                    ? StatusCodes.Status404NotFound
                    : StatusCodes.Status400BadRequest;
                return Fail(statusCode, res.ErrorCode ?? "DELETE_ERROR", res.ErrorMessage ?? "删除账户失败。");
            }

            return Results.Json(new ApiNullResponse(true, "OK", "已删除。", null), CoreJsonContext.Default.ApiNullResponse);
        });

        api.MapGet("/config/network", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            return Ok(ToNetworkDto(host.CurrentConfig), CoreJsonContext.Default.ApiResponseAdminNetworkConfigDto);
        });

        api.MapPut("/config/network", async (HttpContext context, AdminNetworkConfigDto request) =>
        {
            var guard = RequireAdmin(context, host.Database, out _);
            if (guard is not null)
            {
                return guard;
            }

            var current = host.CurrentConfig;
            if (!ServerConfigValidator.TryValidate(
                    request.ListenIp,
                    request.ListenPort.ToString(CultureInfo.InvariantCulture),
                    current.Smtp,
                    out var validated,
                    out var validationError,
                    request.PublicBaseUrl,
                    current.Theme,
                    current.Language,
                    current.AutoStartDesktop,
                    current.EmailTheme,
                    current.EmailNotifications,
                    current.BrandName,
                    current.EnableAdminPanel,
                    current.AllowAdminPanelPublicAccess,
                    request.AdminPanelPort.ToString(CultureInfo.InvariantCulture)) ||
                validated is null)
            {
                return Fail(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", validationError ?? "网络配置无效。");
            }

            var adminEndpointChanged = current.AdminPanelPort != validated.AdminPanelPort;

            if (adminEndpointChanged)
            {

                _ = Task.Run(async () =>
                {
                    await Task.Delay(200).ConfigureAwait(false);
                    await host.ApplyConfigAsync(validated).ConfigureAwait(false);
                });

                return Ok(
                    new AdminNetworkSaveResponse(ToNetworkDto(validated), AdminListenerRestarting: true),
                    CoreJsonContext.Default.ApiResponseAdminNetworkSaveResponse);
            }

            var (ok, err) = await host.ApplyConfigAsync(validated);
            if (!ok)
            {
                return Fail(StatusCodes.Status400BadRequest, "CONFIG_ERROR", err ?? "应用网络配置失败。");
            }

            return Ok(
                new AdminNetworkSaveResponse(ToNetworkDto(host.CurrentConfig), AdminListenerRestarting: false),
                CoreJsonContext.Default.ApiResponseAdminNetworkSaveResponse);
        });
    }

    private static void CleanupExpiredOAuthStates()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var kvp in PendingOAuthStates)
        {
            if (kvp.Value.ExpiresAt <= now)
            {
                PendingOAuthStates.TryRemove(kvp.Key, out _);
            }
        }
    }

    private static async Task SignInAdminSessionAsync(HttpContext context, UserRecord user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.PrimaryAccount),
            new(ClaimTypes.Role, user.IsAdmin ? "Admin" : "User")
        };

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, user.Email));
        }

        var identity = new ClaimsIdentity(claims, AdminAuthScheme);
        var principal = new ClaimsPrincipal(identity);
        await context.SignInAsync(
            AdminAuthScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                IssuedUtc = DateTimeOffset.UtcNow,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(12)
            });
    }

    private static IResult? RequireAdmin(HttpContext context, AccountDatabase database, out UserRecord? adminUser)
    {
        adminUser = null;
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return Fail(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "请先登录管理员账户。");
        }

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Fail(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "登录会话无效。");
        }

        var user = database.GetUserById(userId);
        if (user is null)
        {
            return Fail(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "账户不存在或已被删除。");
        }

        if (!user.IsAdmin)
        {
            return Fail(StatusCodes.Status403Forbidden, "FORBIDDEN_NOT_ADMIN", "当前账户已不再具备管理员权限。");
        }

        adminUser = user;
        return null;
    }

    private static IResult Ok<T>(T data, JsonTypeInfo<AuthRoutes.ApiResponse<T>> typeInfo, string message = "") =>
        Results.Json(new AuthRoutes.ApiResponse<T>(true, "OK", message, data), typeInfo);

    private static IResult Fail(int statusCode, string code, string message) =>
        Results.Json(new ApiNullResponse(false, code, message, null), CoreJsonContext.Default.ApiNullResponse, statusCode: statusCode);

    private static AdminSmtpViewDto ToMaskedSmtpDto(SmtpConfig smtp) => new(
        smtp.Host,
        smtp.Port,
        smtp.SecurityMode,
        smtp.FromEmail,
        smtp.FromName,
        smtp.Username,
        !string.IsNullOrEmpty(smtp.Password),
        smtp.IsConfigured,
        smtp.SummaryText);

    private static AdminNetworkConfigDto ToNetworkDto(ServerConfig cfg) => new(
        cfg.ListenIp,
        cfg.ListenPort,
        cfg.AdminPanelPort,
        cfg.PublicBaseUrl);

    private static UserViewDto ToUserViewDto(UserRecord u) => new(
        u.Id,
        u.Email,
        u.Username,
        u.FirstName,
        u.MiddleName,
        u.LastName,
        u.BirthDate,
        u.Gender,
        u.PreferredLanguage,
        u.CreatedAt,
        u.IsAdmin);

    private static OAuthAppViewDto ToOAuthAppDto(OAuthAppRecord a) => new(
        a.Id,
        a.ClientId,
        a.ClientSecret,
        a.DisplayName,
        a.IconUrl,
        a.RedirectUrisText,
        a.CreatedAt);
}
