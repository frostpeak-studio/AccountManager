using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using System.Text.Json.Serialization.Metadata;
using AccountManager.Core.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

using AccountManager.Contracts;

namespace AccountManager.Core.Web;

public static class AuthRoutes
{
    public sealed record SendRegisterCodeRequest(
        string? Email,
        string? Language);

    public sealed record VerifyRegisterCodeRequest(
        string? Email,
        string? Username,
        string? Code);

    public sealed record RegisterApiRequest(
        string? FirstName,
        string? MiddleName,
        string? LastName,
        string? BirthDate,
        string? Gender,
        string? Email,
        string? EmailCode,
        string? Username,
        string? Password,
        string? PreferredLanguage);

    public sealed record LoginDiscoverRequest(
        string? Identifier,
        string? ReauthTicket = null,
        string? StepUpPurpose = null);

    public sealed record LoginApiRequest(
        string? Identifier,
        string? Password,
        string? ReauthTicket = null,
        string? LoginToken = null);

    public sealed record LoginAuthenticatorRequest(
        string? LoginToken,
        string? Code,
        string? ReauthTicket = null);

    public sealed record LoginEmailCodeSendRequest(
        string? LoginToken,
        string? Language = null);

    public sealed record LoginEmailCodeVerifyRequest(
        string? LoginToken,
        string? Code,
        string? ReauthTicket = null);

    public sealed record UpdateLanguageRequest(string? Language);

    public sealed record UpdateNameRequest(string? FirstName, string? MiddleName, string? LastName);

    public sealed record UpdateUsernameRequest(string? Username);

    public sealed record UpdateGenderRequest(string? Gender);

    public sealed record UpdateBirthDateRequest(string? BirthDate);

    public sealed record SendEmailChangeCodeRequest(string? NewEmail, string? Language);

    public sealed record UpdateEmailRequest(string? NewEmail, string? Code);

    public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? StepUpToken = null);

    public sealed record DeleteAccountRequest(string? StepUpToken);

    public sealed record VerifyLogin2FaRequest(string? ChallengeToken, string? Code, string? ReauthTicket = null);

    public sealed record ResendLogin2FaRequest(string? ChallengeToken, string? Language);

    public sealed record PasskeyLoginOptionsRequest(string? Identifier, string? ReauthTicket = null, string? LoginToken = null);

    public sealed record PasskeyAssertionResponseDto(
        string? ClientDataJSON,
        string? AuthenticatorData,
        string? Signature,
        string? UserHandle);

    public sealed record VerifyPasskeyLoginRequest(
        string? Id,
        string? RawId,
        PasskeyAssertionResponseDto? Response,
        string? ReauthTicket = null,
        string? LoginToken = null);

    public sealed record AuthorizeLoginRequest(string? ClientName);

    public sealed record UserDto(
        string Id,
        string? Username,
        string? Email,
        string? FirstName,
        string? MiddleName,
        string? LastName,
        string? BirthDate,
        string? Gender,
        string PreferredLanguage,
        DateTimeOffset CreatedAt,
        bool IsAdmin)
    {
        public static UserDto FromRecord(UserRecord user) =>
            new(
                user.Id,
                user.Username,
                user.Email,
                user.FirstName,
                user.MiddleName,
                user.LastName,
                user.BirthDate,
                user.Gender,
                user.PreferredLanguage,
                user.CreatedAt,
                user.IsAdmin);
    }

    public sealed record ApiResponse<T>(bool Success, string Code, string Message, T? Data);

    private const string KnownDeviceCookieName = "fp_device";

    public static void MapAuthRoutes(
        this WebApplication app,
        AccountDatabase database,
        EmailVerificationService verificationService,
        SmtpEmailService emailService,
        WebAuthnService webAuthnService,
        SecurityChallengeService challengeService,
        OAuthService oauthService,
        Func<SmtpConfig> getSmtpConfig,
        Func<string>? getPublicBaseUrl = null,
        EmailNotificationDispatcher? notificationDispatcher = null)
    {
        var api = app.MapGroup("/api/v1/auth");
        var deviceAlertNotifier = notificationDispatcher ?? new EmailNotificationDispatcher(
            database,
            emailService,
            () => new ServerConfig { Smtp = getSmtpConfig(), PublicBaseUrl = getPublicBaseUrl?.Invoke() ?? string.Empty });

        api.MapGet("/check-availability", (HttpContext context, string? email, string? username) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (emailOk, usernameOk, errorCode, errorMessage) = database.CheckAvailability(email, username);
            if (!emailOk || !usernameOk)
            {
                var statusCode = errorCode is "EMAIL_CONFLICT" or "USERNAME_CONFLICT"
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status400BadRequest;

                return ApiError(statusCode, errorCode ?? "VALIDATION_ERROR", errorMessage ?? "账号标识不可用。");
            }

            return ApiSuccess(StatusCodes.Status200OK, "可用。", new AvailableResponse(true), CoreJsonContext.Default.ApiResponseAvailableResponse);
        });

        api.MapPost("/send-register-code", async (HttpContext context, SendRegisterCodeRequest? request) =>
        {
            var normalizedEmail = NormalizeEmailForVerification(request?.Email);
            if (normalizedEmail is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_EMAIL", "请输入有效的邮箱地址。");
            }

            var (emailOk, _, errorCode, errorMessage) = database.CheckAvailability(normalizedEmail, null);
            if (!emailOk)
            {
                var statusCode = errorCode == "EMAIL_CONFLICT"
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status400BadRequest;
                return ApiError(statusCode, errorCode ?? "VALIDATION_ERROR", errorMessage ?? "该邮箱不可用。");
            }

            var smtp = getSmtpConfig();
            if (!smtp.IsConfigured)
            {
                return ApiError(StatusCodes.Status503ServiceUnavailable, "SMTP_NOT_CONFIGURED", "服务端尚未配置发件信息，请联系管理员。");
            }

            var (allowed, retryAfterSeconds, code) = verificationService.IssueCode(normalizedEmail);
            if (!allowed || string.IsNullOrEmpty(code))
            {
                return Results.Json(
                    new ApiResponse<CooldownResponse>(
                        false,
                        "EMAIL_CODE_COOLDOWN",
                        $"发送过于频繁，请 {retryAfterSeconds} 秒后再试。",
                        new CooldownResponse(retryAfterSeconds)),
                    CoreJsonContext.Default.ApiResponseCooldownResponse,
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            var language = AccountDatabase.NormalizeLanguage(request?.Language);
            try
            {
                await emailService.SendVerificationCodeAsync(smtp, normalizedEmail, code, language, context.RequestAborted);
            }
            catch
            {
                verificationService.Invalidate(normalizedEmail);
                return ApiError(StatusCodes.Status502BadGateway, "EMAIL_SEND_FAILED", "验证码邮件发送失败，请检查发件配置或稍后重试。");
            }

            return ApiSuccess(
                StatusCodes.Status200OK,
                "验证码已发送。",
                new CooldownSentResponse(EmailVerificationService.CooldownSeconds),
                CoreJsonContext.Default.ApiResponseCooldownSentResponse);
        });

        api.MapPost("/verify-register-code", (HttpContext context, VerifyRegisterCodeRequest? request) =>
        {
            var normalizedEmail = NormalizeEmailForVerification(request?.Email);
            if (normalizedEmail is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_EMAIL", "请输入有效的邮箱地址。");
            }

            var (emailOk, usernameOk, availErrCode, availErrMsg) = database.CheckAvailability(normalizedEmail, request?.Username);
            if (!emailOk || !usernameOk)
            {
                var statusCode = availErrCode is "EMAIL_CONFLICT" or "USERNAME_CONFLICT"
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status400BadRequest;
                return ApiError(statusCode, availErrCode ?? "VALIDATION_ERROR", availErrMsg ?? "账号标识不可用。");
            }

            var (valid, codeErr, codeMsg) = verificationService.VerifyCode(normalizedEmail, request?.Code, consume: false);
            if (!valid)
            {
                return ApiError(StatusCodes.Status400BadRequest, codeErr ?? "INVALID_EMAIL_CODE", codeMsg ?? "验证码校验失败。");
            }

            return ApiSuccess(StatusCodes.Status200OK, "验证通过。", new VerifiedResponse(true), CoreJsonContext.Default.ApiResponseVerifiedResponse);
        });

        api.MapPost("/register", async (HttpContext context, RegisterApiRequest? request) =>
        {
            if (request is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", "请求内容不能为空。");
            }

            var normalizedEmail = NormalizeEmailForVerification(request.Email);
            if (normalizedEmail is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_EMAIL", "请输入有效的邮箱地址。");
            }

            var (codeValid, codeErr, codeMsg) = verificationService.VerifyCode(normalizedEmail, request.EmailCode, consume: false);
            if (!codeValid)
            {
                return ApiError(StatusCodes.Status400BadRequest, codeErr ?? "INVALID_EMAIL_CODE", codeMsg ?? "邮箱验证码无效或已过期。");
            }

            var result = database.Register(
                request.FirstName,
                request.MiddleName,
                request.LastName,
                request.BirthDate,
                request.Gender,
                normalizedEmail,
                request.Username,
                request.Password,
                request.PreferredLanguage);

            if (!result.Success || result.User is null)
            {
                var errorCode = result.ErrorCode ?? "VALIDATION_ERROR";
                var statusCode = errorCode is "EMAIL_CONFLICT" or "USERNAME_CONFLICT"
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status400BadRequest;

                return ApiError(statusCode, errorCode, result.ErrorMessage ?? "注册失败，请检查输入信息。");
            }

            verificationService.VerifyCode(normalizedEmail, request.EmailCode, consume: true);
            await SignInWithNewSessionAsync(
                context,
                database,
                result.User,
                "register",
                amr: ["pwd"],
                deviceAlertNotifier: deviceAlertNotifier,
                sendDeviceAlert: false);
            deviceAlertNotifier.DispatchRegisterSuccess(result.User);
            return ApiSuccess(StatusCodes.Status201Created, "注册成功。", new UserPayload(UserDto.FromRecord(result.User)), CoreJsonContext.Default.ApiResponseUserPayload);
        });

        api.MapPost("/login/discover", async (HttpContext context, LoginDiscoverRequest? request) =>
        {
            OAuthService.OAuthReauthTicket? ticket = null;
            UserRecord? user;
            string? stepUpPurpose = null;

            if (!string.IsNullOrWhiteSpace(request?.StepUpPurpose))
            {
                stepUpPurpose = NormalizeStepUpPurpose(request.StepUpPurpose);
                if (stepUpPurpose is null)
                {
                    return ApiError(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", "无效的身份核验用途。");
                }

                var (authUser, _, authErr) = await ResolveAuthenticatedSessionAsync(context, database);
                if (authUser is null)
                {
                    return authErr!;
                }
                user = authUser;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(request?.ReauthTicket))
                {
                    ticket = oauthService.GetReauthTicket(request.ReauthTicket);
                    if (ticket is null)
                    {
                        return ApiError(StatusCodes.Status400BadRequest, "REAUTH_EXPIRED", "身份核验会话已过期，请返回应用重新发起。");
                    }
                }

                if (ticket is { StrictUserLock: true } && !string.IsNullOrWhiteSpace(ticket.HintedUserId))
                {
                    if (!string.IsNullOrWhiteSpace(request?.Identifier))
                    {
                        var typedUser = database.FindUserByLoginHint(request.Identifier);
                        if (typedUser is null || !string.Equals(typedUser.Id, ticket.HintedUserId, StringComparison.Ordinal))
                        {
                            return ApiError(StatusCodes.Status403Forbidden, "REAUTH_ACCOUNT_MISMATCH", "必须验证指定账户的身份，不能切换为其他账号。");
                        }
                    }
                    user = database.GetUserById(ticket.HintedUserId);
                }
                else
                {
                    var identifier = request?.Identifier?.Trim();
                    if (string.IsNullOrWhiteSpace(identifier))
                    {
                        return ApiError(StatusCodes.Status400BadRequest, "MISSING_IDENTIFIER", "请输入用户名或邮箱。");
                    }
                    user = database.FindUserByIdentifier(identifier);
                }
            }

            if (user is null)
            {
                return ApiError(StatusCodes.Status404NotFound, "ACCOUNT_NOT_FOUND", "未找到该 FrostPeak 账户，请检查用户名或邮箱。");
            }

            if (stepUpPurpose is null && !ValidateReauthTicketUser(oauthService, request?.ReauthTicket, user.Id, out var reauthError))
            {
                return reauthError!;
            }

            var passkeys = database.GetPasskeys(user.Id);
            var secSettings = database.GetUserSecuritySettings(user.Id);
            var totpSecret = database.GetTotpSecret(user.Id);
            var hasPasskey = passkeys.Count > 0;
            var hasAuthenticator = secSettings.AuthenticatorEnabled && !string.IsNullOrWhiteSpace(totpSecret);
            var smtp = getSmtpConfig();
            var hasEmailCode = !string.IsNullOrWhiteSpace(user.Email) && smtp.IsConfigured;
            var maskedEmail = !string.IsNullOrWhiteSpace(user.Email) ? MaskEmail(user.Email) : null;

            var loginSession = challengeService.CreateLoginSession(
                user.Id,
                stepUpPurpose is null ? request?.ReauthTicket : null,
                hasPasskey,
                hasAuthenticator,
                hasEmailCode,
                maskedEmail,
                stepUpPurpose);

            PasskeyAssertionOptions? passkeyOptions = hasPasskey
                ? BuildPasskeyAssertionOptions(context, database, webAuthnService, user)
                : null;

            var displayPrimary = user.Username
                                 ?? (user.FullNameDisplay != "-" ? user.FullNameDisplay : null)
                                 ?? maskedEmail
                                 ?? "-";

            return ApiSuccess(StatusCodes.Status200OK, "已识别账户。", new LoginDiscoverResponse(
                loginSession.Token,
                new LoginDiscoverAccountDisplay(displayPrimary, maskedEmail),
                new LoginDiscoverMethods(hasPasskey, hasAuthenticator, true, hasEmailCode),
                passkeyOptions), CoreJsonContext.Default.ApiResponseLoginDiscoverResponse);
        });

        api.MapPost("/login/authenticator", async (HttpContext context, LoginAuthenticatorRequest? request) =>
        {
            var loginSession = challengeService.GetLoginSession(request?.LoginToken);
            if (loginSession is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "LOGIN_FLOW_EXPIRED", "登录会话已过期，请返回重新输入账号。");
            }

            var user = database.GetUserById(loginSession.UserId);
            if (user is null)
            {
                challengeService.ConsumeLoginSession(loginSession.Token);
                return ApiError(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "账户不存在或已被删除。");
            }

            var effectiveReauth = !string.IsNullOrWhiteSpace(request?.ReauthTicket)
                ? request.ReauthTicket
                : loginSession.ReauthTicket;
            if (!ValidateReauthTicketUser(oauthService, effectiveReauth, user.Id, out var reauthError))
            {
                return reauthError!;
            }

            var secSettings = database.GetUserSecuritySettings(user.Id);
            var secret = database.GetTotpSecret(user.Id);
            if (!secSettings.AuthenticatorEnabled || !TotpService.VerifyCode(secret, request?.Code))
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_TOTP_CODE", "身份验证器验证码不正确。");
            }

            challengeService.ConsumeLoginSession(loginSession.Token);
            return await CompleteLoginFlowAsync(
                context,
                database,
                oauthService,
                challengeService,
                user,
                effectiveReauth,
                loginSession.StepUpPurpose,
                "login_authenticator",
                ["otp"],
                deviceAlertNotifier: deviceAlertNotifier);
        });

        api.MapPost("/login/email-code/send", async (HttpContext context, LoginEmailCodeSendRequest? request) =>
        {
            var loginSession = challengeService.GetLoginSession(request?.LoginToken);
            if (loginSession is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "LOGIN_FLOW_EXPIRED", "登录会话已过期，请返回重新输入账号。");
            }

            var user = database.GetUserById(loginSession.UserId);
            if (user is null || string.IsNullOrWhiteSpace(user.Email))
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_EMAIL", "当前账户未绑定可用邮箱。");
            }

            var smtp = getSmtpConfig();
            if (!smtp.IsConfigured)
            {
                return ApiError(StatusCodes.Status503ServiceUnavailable, "SMTP_NOT_CONFIGURED", "服务端尚未配置发件信息，请联系管理员。");
            }

            var normalizedEmail = user.Email.Trim().ToLowerInvariant();
            var (allowed, retryAfterSeconds, code) = verificationService.IssueCode(normalizedEmail);
            if (!allowed || string.IsNullOrEmpty(code))
            {
                return Results.Json(
                    new ApiResponse<CooldownMaskedErrorResponse>(
                        false,
                        "EMAIL_CODE_COOLDOWN",
                        $"发送过于频繁，请 {retryAfterSeconds} 秒后再试。",
                        new CooldownMaskedErrorResponse(retryAfterSeconds, MaskEmail(normalizedEmail))),
                    CoreJsonContext.Default.ApiResponseCooldownMaskedErrorResponse,
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            var language = AccountDatabase.NormalizeLanguage(request?.Language ?? user.PreferredLanguage);
            try
            {
                await emailService.SendVerificationCodeAsync(smtp, normalizedEmail, code, language, context.RequestAborted);
            }
            catch
            {
                verificationService.Invalidate(normalizedEmail);
                return ApiError(StatusCodes.Status502BadGateway, "EMAIL_SEND_FAILED", "验证码邮件发送失败，请检查发件配置或稍后重试。");
            }

            return ApiSuccess(StatusCodes.Status200OK, "验证码已发送。", new CooldownMaskedSentResponse(
                EmailVerificationService.CooldownSeconds,
                MaskEmail(normalizedEmail)), CoreJsonContext.Default.ApiResponseCooldownMaskedSentResponse);
        });

        api.MapPost("/login/email-code/verify", async (HttpContext context, LoginEmailCodeVerifyRequest? request) =>
        {
            var loginSession = challengeService.GetLoginSession(request?.LoginToken);
            if (loginSession is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "LOGIN_FLOW_EXPIRED", "登录会话已过期，请返回重新输入账号。");
            }

            var user = database.GetUserById(loginSession.UserId);
            if (user is null || string.IsNullOrWhiteSpace(user.Email))
            {
                challengeService.ConsumeLoginSession(loginSession.Token);
                return ApiError(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "账户不存在或已被删除。");
            }

            var effectiveReauth = !string.IsNullOrWhiteSpace(request?.ReauthTicket)
                ? request.ReauthTicket
                : loginSession.ReauthTicket;
            if (!ValidateReauthTicketUser(oauthService, effectiveReauth, user.Id, out var reauthError))
            {
                return reauthError!;
            }

            var normalizedEmail = user.Email.Trim().ToLowerInvariant();
            var (valid, codeErr, codeMsg) = verificationService.VerifyCode(normalizedEmail, request?.Code, consume: true);
            if (!valid)
            {
                return ApiError(StatusCodes.Status400BadRequest, codeErr ?? "INVALID_EMAIL_CODE", codeMsg ?? "验证码校验失败。");
            }

            challengeService.ConsumeLoginSession(loginSession.Token);
            return await CompleteLoginFlowAsync(
                context,
                database,
                oauthService,
                challengeService,
                user,
                effectiveReauth,
                loginSession.StepUpPurpose,
                "login_email",
                ["otp"],
                deviceAlertNotifier: deviceAlertNotifier);
        });

        api.MapPost("/login", async (HttpContext context, LoginApiRequest? request) =>
        {
            if (request is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", "请求内容不能为空。");
            }

            SecurityChallengeService.PendingLoginSession? loginSession = null;
            if (!string.IsNullOrWhiteSpace(request.LoginToken))
            {
                loginSession = challengeService.GetLoginSession(request.LoginToken);
                if (loginSession is null)
                {
                    return ApiError(StatusCodes.Status400BadRequest, "LOGIN_FLOW_EXPIRED", "登录会话已过期，请返回重新输入账号。");
                }
            }

            var effectiveReauth = !string.IsNullOrWhiteSpace(request.ReauthTicket)
                ? request.ReauthTicket
                : loginSession?.ReauthTicket;

            OAuthService.OAuthReauthTicket? ticket = null;
            if (!string.IsNullOrWhiteSpace(effectiveReauth))
            {
                ticket = oauthService.GetReauthTicket(effectiveReauth);
                if (ticket is null)
                {
                    return ApiError(StatusCodes.Status400BadRequest, "REAUTH_EXPIRED", "身份核验会话已过期，请返回应用重新发起。");
                }
            }

            AuthOperationResult result;
            if (ticket is { StrictUserLock: true } && !string.IsNullOrWhiteSpace(ticket.HintedUserId))
            {
                if (!string.IsNullOrWhiteSpace(request.Identifier))
                {
                    var typedUser = database.FindUserByLoginHint(request.Identifier);
                    if (typedUser is null || !string.Equals(typedUser.Id, ticket.HintedUserId, StringComparison.Ordinal))
                    {
                        return ApiError(StatusCodes.Status403Forbidden, "REAUTH_ACCOUNT_MISMATCH", "必须验证指定账户的身份，不能切换为其他账号。");
                    }
                }
                result = database.AuthenticateByUserId(ticket.HintedUserId, request.Password);
            }
            else if (loginSession is not null)
            {
                result = database.AuthenticateByUserId(loginSession.UserId, request.Password);
            }
            else
            {
                result = database.Authenticate(request.Identifier, request.Password);
            }

            if (!result.Success || result.User is null)
            {
                return ApiError(
                    StatusCodes.Status401Unauthorized,
                    result.ErrorCode ?? "INVALID_CREDENTIALS",
                    result.ErrorMessage ?? "账号或密码错误。");
            }

            if (!ValidateReauthTicketUser(oauthService, effectiveReauth, result.User.Id, out var reauthError))
            {
                return reauthError!;
            }

            var secSettings = database.GetUserSecuritySettings(result.User.Id);
            if (secSettings.TwoStepEnabled)
            {
                var twoFactorPurpose = !string.IsNullOrWhiteSpace(loginSession?.StepUpPurpose)
                    ? $"stepup:{loginSession.StepUpPurpose}"
                    : null;
                var (started, twoFactorResponse) = await TryStartTwoFactorChallengeAsync(
                    context,
                    database,
                    verificationService,
                    emailService,
                    challengeService,
                    getSmtpConfig,
                    result.User,
                    secSettings,
                    twoFactorPurpose);
                if (started)
                {
                    challengeService.ConsumeLoginSession(loginSession?.Token);
                    return twoFactorResponse!;
                }
            }

            challengeService.ConsumeLoginSession(loginSession?.Token);
            return await CompleteLoginFlowAsync(
                context,
                database,
                oauthService,
                challengeService,
                result.User,
                effectiveReauth,
                loginSession?.StepUpPurpose,
                "login_password",
                ["pwd"],
                deviceAlertNotifier: deviceAlertNotifier);
        });

        api.MapPost("/login/verify-2fa", async (HttpContext context, VerifyLogin2FaRequest? request) =>
        {
            var challenge = challengeService.PeekTwoFactorChallenge(request?.ChallengeToken);
            if (challenge is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "TWO_STEP_EXPIRED", "两步验证已过期，请重新登录。");
            }

            string? stepUpPurpose = null;
            if (!string.IsNullOrEmpty(challenge.Purpose))
            {
                const string stepUpPrefix = "stepup:";
                if (!challenge.Purpose.StartsWith(stepUpPrefix, StringComparison.Ordinal))
                {
                    return ApiError(StatusCodes.Status400BadRequest, "TWO_STEP_EXPIRED", "两步验证已过期，请重新登录。");
                }
                stepUpPurpose = NormalizeStepUpPurpose(challenge.Purpose[stepUpPrefix.Length..]);
                if (stepUpPurpose is null)
                {
                    return ApiError(StatusCodes.Status400BadRequest, "TWO_STEP_EXPIRED", "两步验证已过期，请重新登录。");
                }
            }

            var user = database.GetUserById(challenge.UserId);
            if (user is null)
            {
                challengeService.ConsumeTwoFactorChallenge(challenge.Token);
                return ApiError(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "账户不存在或已被删除。");
            }

            if (stepUpPurpose is null && !ValidateReauthTicketUser(oauthService, request?.ReauthTicket, user.Id, out var reauthError))
            {
                return reauthError!;
            }

            var twoFactorErr = VerifyTwoFactorChallengeCode(database, verificationService, challenge, user, request?.Code);
            if (twoFactorErr is not null)
            {
                return twoFactorErr;
            }

            challengeService.ConsumeTwoFactorChallenge(challenge.Token);
            return await CompleteLoginFlowAsync(
                context,
                database,
                oauthService,
                challengeService,
                user,
                stepUpPurpose is null ? request?.ReauthTicket : null,
                stepUpPurpose,
                "login_password",
                ["pwd", "otp", "mfa"],
                deviceAlertNotifier: deviceAlertNotifier);
        });

        api.MapPost("/login/2fa/resend", async (HttpContext context, ResendLogin2FaRequest? request) =>
        {
            var challenge = challengeService.PeekTwoFactorChallenge(request?.ChallengeToken);
            if (challenge is null || !string.Equals(challenge.Method, "email", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(challenge.Email))
            {
                return ApiError(StatusCodes.Status400BadRequest, "TWO_STEP_EXPIRED", "两步验证已过期，请重新登录。");
            }

            var smtp = getSmtpConfig();
            if (!smtp.IsConfigured)
            {
                return ApiError(StatusCodes.Status503ServiceUnavailable, "SMTP_NOT_CONFIGURED", "服务端尚未配置发件信息，请联系管理员。");
            }

            var (allowed, retryAfterSeconds, code) = verificationService.IssueCode(challenge.Email);
            if (!allowed || string.IsNullOrEmpty(code))
            {
                return Results.Json(
                    new ApiResponse<CooldownResponse>(
                        false,
                        "EMAIL_CODE_COOLDOWN",
                        $"发送过于频繁，请 {retryAfterSeconds} 秒后再试。",
                        new CooldownResponse(retryAfterSeconds)),
                    CoreJsonContext.Default.ApiResponseCooldownResponse,
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            var user = database.GetUserById(challenge.UserId);
            var language = AccountDatabase.NormalizeLanguage(request?.Language ?? user?.PreferredLanguage);
            try
            {
                await emailService.SendVerificationCodeAsync(smtp, challenge.Email, code, language, context.RequestAborted);
            }
            catch
            {
                verificationService.Invalidate(challenge.Email);
                return ApiError(StatusCodes.Status502BadGateway, "EMAIL_SEND_FAILED", "验证码邮件发送失败，请稍后重试。");
            }

            return ApiSuccess(StatusCodes.Status200OK, "验证码已重新发送。", new CooldownSentResponse(EmailVerificationService.CooldownSeconds), CoreJsonContext.Default.ApiResponseCooldownSentResponse);
        });

        api.MapPost("/passkey/options", (HttpContext context, PasskeyLoginOptionsRequest? request) =>
        {
            UserRecord? targetUser = null;
            var loginSession = challengeService.GetLoginSession(request?.LoginToken);
            var ticket = oauthService.GetReauthTicket(request?.ReauthTicket ?? loginSession?.ReauthTicket);
            if (ticket is { StrictUserLock: true } && !string.IsNullOrWhiteSpace(ticket.HintedUserId))
            {
                targetUser = database.GetUserById(ticket.HintedUserId);
            }
            else if (loginSession is not null)
            {
                targetUser = database.GetUserById(loginSession.UserId);
            }
            else if (!string.IsNullOrWhiteSpace(request?.Identifier))
            {
                targetUser = database.FindUserByLoginHint(request.Identifier);
            }

            var options = BuildPasskeyAssertionOptions(context, database, webAuthnService, targetUser);
            return ApiSuccess(StatusCodes.Status200OK, "已生成通行密钥登录选项。", options, CoreJsonContext.Default.ApiResponsePasskeyAssertionOptions);
        });

        api.MapPost("/passkey/verify", async (HttpContext context, VerifyPasskeyLoginRequest? request) =>
        {
            SecurityChallengeService.PendingLoginSession? loginSession = null;
            if (!string.IsNullOrWhiteSpace(request?.LoginToken))
            {
                loginSession = challengeService.GetLoginSession(request.LoginToken);
                if (loginSession is null)
                {
                    return ApiError(StatusCodes.Status400BadRequest, "LOGIN_FLOW_EXPIRED", "登录会话已过期，请返回重新输入账号。");
                }
            }

            var credentialId = request?.RawId ?? request?.Id;
            if (string.IsNullOrWhiteSpace(credentialId))
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_PASSKEY", "缺少通行密钥凭证。");
            }

            var passkey = database.GetPasskeyByCredentialId(credentialId);
            if (passkey is null)
            {
                return ApiError(StatusCodes.Status401Unauthorized, "PASSKEY_NOT_FOUND", "未找到匹配的通行密钥，请确认已在账户中注册。");
            }

            if (loginSession is not null && !string.Equals(passkey.UserId, loginSession.UserId, StringComparison.Ordinal))
            {
                return ApiError(StatusCodes.Status403Forbidden, "PASSKEY_NOT_FOUND", "该通行密钥不属于当前所选账户。");
            }

            var user = database.GetUserById(passkey.UserId);
            if (user is null)
            {
                return ApiError(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "关联账户不存在或已被删除。");
            }

            var effectiveReauth = !string.IsNullOrWhiteSpace(request?.ReauthTicket)
                ? request.ReauthTicket
                : loginSession?.ReauthTicket;
            if (!ValidateReauthTicketUser(oauthService, effectiveReauth, user.Id, out var reauthError))
            {
                return reauthError!;
            }

            var expectedOrigin = $"{context.Request.Scheme}://{context.Request.Host}";
            var rpId = context.Request.Host.Host;
            var verified = webAuthnService.VerifyAssertion(
                request?.Response?.ClientDataJSON,
                request?.Response?.AuthenticatorData,
                request?.Response?.Signature,
                passkey.PublicKey,
                passkey.Algorithm,
                passkey.SignCount,
                expectedOrigin,
                rpId,
                out var errCode,
                out var errMsg);

            if (verified is null)
            {
                return ApiError(StatusCodes.Status401Unauthorized, errCode, errMsg);
            }

            database.UpdatePasskeyUsage(passkey.Id, verified.NewSignCount);
            challengeService.ConsumeLoginSession(loginSession?.Token);
            return await CompleteLoginFlowAsync(
                context,
                database,
                oauthService,
                challengeService,
                user,
                effectiveReauth,
                loginSession?.StepUpPurpose,
                "login_passkey",
                ["hwk"],
                passkey.Name,
                "通行密钥登录成功。",
                deviceAlertNotifier: deviceAlertNotifier);
        });

        api.MapPost("/authorize", async (HttpContext context, AuthorizeLoginRequest? request) =>
        {
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var clientName = string.IsNullOrWhiteSpace(request?.ClientName) ? "Third-party App" : request.ClientName.Trim();
            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, "oauth_authorize", deviceType, clientName);
            deviceAlertNotifier.DispatchOAuthAuthorizeAlert(user, clientName);

            return ApiSuccess(StatusCodes.Status200OK, "授权登录已记录。", new AuthorizedResponse(true), CoreJsonContext.Default.ApiResponseAuthorizedResponse);
        });

        api.MapPost("/logout", async (HttpContext context) =>
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var sid = context.User.FindFirstValue("sid");
            UserRecord? loggingOutUser = null;
            var deviceType = "Unknown";
            if (!string.IsNullOrWhiteSpace(userId))
            {
                loggingOutUser = database.GetUserById(userId);
                deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
                database.RecordSecurityEvent(userId, "logout", deviceType);
                if (!string.IsNullOrWhiteSpace(sid))
                {
                    database.RevokeSession(userId, sid);
                }
            }

            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (loggingOutUser is not null)
            {
                deviceAlertNotifier.DispatchLogoutAlert(loggingOutUser, deviceType);
            }
            return Results.Json(new ApiNullResponse(true, "OK", "已退出登录。", null), CoreJsonContext.Default.ApiNullResponse, statusCode: StatusCodes.Status200OK);
        });

        api.MapPatch("/language", async (HttpContext context, UpdateLanguageRequest? request) =>
        {
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var normalized = AccountDatabase.NormalizeLanguage(request?.Language);
            if (!database.UpdatePreferredLanguage(user.Id, normalized))
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return ApiError(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "账户不存在或已被删除。");
            }

            return ApiSuccess(StatusCodes.Status200OK, "语言偏好已更新。", new PreferredLanguageResponse(normalized), CoreJsonContext.Default.ApiResponsePreferredLanguageResponse);
        });

        api.MapGet("/me", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            return ApiSuccess(StatusCodes.Status200OK, "获取成功。", new UserPayload(UserDto.FromRecord(user)), CoreJsonContext.Default.ApiResponseUserPayload);
        });

        var account = app.MapGroup("/api/v1/account");

        account.MapPatch("/name", async (HttpContext context, UpdateNameRequest? request) =>
        {
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var result = database.UpdateProfileName(user.Id, request?.FirstName, request?.MiddleName, request?.LastName);
            return ToMutationResult(result);
        });

        account.MapPatch("/username", async (HttpContext context, UpdateUsernameRequest? request) =>
        {
            var (user, sid, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var result = database.UpdateUsername(user.Id, request?.Username);
            if (!result.Success || result.User is null)
            {
                return ToMutationResult(result);
            }

            var authTime = ResolveSessionAuthTime(context, database, user.Id, sid);
            var amr = ResolveSessionAmr(context);
            await SignInUserAsync(context, result.User, sid, authTime, amr);
            return ApiSuccess(StatusCodes.Status200OK, "用户名已更新。", new UserPayload(UserDto.FromRecord(result.User)), CoreJsonContext.Default.ApiResponseUserPayload);
        });

        account.MapPatch("/gender", async (HttpContext context, UpdateGenderRequest? request) =>
        {
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var result = database.UpdateGender(user.Id, request?.Gender);
            return ToMutationResult(result);
        });

        account.MapPatch("/birthday", async (HttpContext context, UpdateBirthDateRequest? request) =>
        {
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var result = database.UpdateBirthDate(user.Id, request?.BirthDate);
            return ToMutationResult(result);
        });

        account.MapPost("/send-email-change-code", async (HttpContext context, SendEmailChangeCodeRequest? request) =>
        {
            var (user, error) = await ResolveAuthenticatedUserAsync(context, database);
            if (user is null) return error!;

            var normalizedEmail = NormalizeEmailForVerification(request?.NewEmail);
            if (normalizedEmail is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_EMAIL", "请输入有效的邮箱地址。");
            }

            if (string.Equals(normalizedEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                return ApiError(StatusCodes.Status400BadRequest, "SAME_EMAIL", "新邮箱不能与当前邮箱相同。");
            }

            var (emailOk, _, errorCode, errorMessage) = database.CheckAvailability(normalizedEmail, null);
            if (!emailOk)
            {
                var statusCode = errorCode == "EMAIL_CONFLICT"
                    ? StatusCodes.Status409Conflict
                    : StatusCodes.Status400BadRequest;
                return ApiError(statusCode, errorCode ?? "VALIDATION_ERROR", errorMessage ?? "该邮箱不可用。");
            }

            var smtp = getSmtpConfig();
            if (!smtp.IsConfigured)
            {
                return ApiError(StatusCodes.Status503ServiceUnavailable, "SMTP_NOT_CONFIGURED", "服务端尚未配置发件信息，请联系管理员。");
            }

            var (allowed, retryAfterSeconds, code) = verificationService.IssueCode(normalizedEmail);
            if (!allowed || string.IsNullOrEmpty(code))
            {
                return Results.Json(
                    new ApiResponse<CooldownResponse>(
                        false,
                        "EMAIL_CODE_COOLDOWN",
                        $"发送过于频繁，请 {retryAfterSeconds} 秒后再试。",
                        new CooldownResponse(retryAfterSeconds)),
                    CoreJsonContext.Default.ApiResponseCooldownResponse,
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            var language = AccountDatabase.NormalizeLanguage(request?.Language ?? user.PreferredLanguage);
            try
            {
                await emailService.SendVerificationCodeAsync(smtp, normalizedEmail, code, language, context.RequestAborted);
            }
            catch
            {
                verificationService.Invalidate(normalizedEmail);
                return ApiError(StatusCodes.Status502BadGateway, "EMAIL_SEND_FAILED", "验证码邮件发送失败，请检查发件配置或稍后重试。");
            }

            return ApiSuccess(StatusCodes.Status200OK, "验证码已发送。", new CooldownSentResponse(EmailVerificationService.CooldownSeconds), CoreJsonContext.Default.ApiResponseCooldownSentResponse);
        });

        account.MapPatch("/email", async (HttpContext context, UpdateEmailRequest? request) =>
        {
            var (user, sid, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var normalizedEmail = NormalizeEmailForVerification(request?.NewEmail);
            if (normalizedEmail is null)
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_EMAIL", "请输入有效的邮箱地址。");
            }

            if (string.Equals(normalizedEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                return ApiError(StatusCodes.Status400BadRequest, "SAME_EMAIL", "新邮箱不能与当前邮箱相同。");
            }

            var (codeValid, codeErr, codeMsg) = verificationService.VerifyCode(normalizedEmail, request?.Code, consume: false);
            if (!codeValid)
            {
                return ApiError(StatusCodes.Status400BadRequest, codeErr ?? "INVALID_EMAIL_CODE", codeMsg ?? "邮箱验证码无效或已过期。");
            }

            var result = database.UpdateEmail(user.Id, normalizedEmail);
            if (!result.Success || result.User is null)
            {
                return ToMutationResult(result);
            }

            verificationService.VerifyCode(normalizedEmail, request?.Code, consume: true);
            var authTime = ResolveSessionAuthTime(context, database, user.Id, sid);
            var amr = ResolveSessionAmr(context);
            await SignInUserAsync(context, result.User, sid, authTime, amr);
            deviceAlertNotifier.DispatchSecurityChangeAlert(result.User, "email_changed");
            return ApiSuccess(StatusCodes.Status200OK, "邮箱已更新。", new UserPayload(UserDto.FromRecord(result.User)), CoreJsonContext.Default.ApiResponseUserPayload);
        });

        account.MapPatch("/password", async (HttpContext context, ChangePasswordRequest? request) =>
        {
            var (user, sid, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            if (!challengeService.ConsumeStepUpToken(request?.StepUpToken, user.Id, sid!, "change_password"))
            {
                return ApiError(StatusCodes.Status403Forbidden, "STEP_UP_REQUIRED", "请先完成身份核验后再修改密码。");
            }

            var result = database.SetPassword(user.Id, request?.NewPassword);
            if (result.Success && result.User is not null)
            {
                var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
                database.RecordSecurityEvent(user.Id, "password_changed", deviceType);
                deviceAlertNotifier.DispatchSecurityChangeAlert(result.User, "password_changed");
            }
            return ToMutationResult(result);
        });

        account.MapGet("/notifications", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var n = deviceAlertNotifier.CurrentNotifications;
            var srv = new ServerNotificationTogglesDto(n.LoginEnabled, n.LogoutEnabled, n.OAuthAuthorizeEnabled, n.SecurityChangeEnabled);
            var prefs = database.GetUserNotificationPreferences(user.Id);
            return ApiSuccess(
                StatusCodes.Status200OK,
                "获取成功。",
                new AccountNotificationsResponse(srv, prefs),
                CoreJsonContext.Default.ApiResponseAccountNotificationsResponse);
        });

        account.MapPatch("/notifications", async (HttpContext context, UpdateNotificationsRequest? request) =>
        {
            var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var current = database.GetUserNotificationPreferences(user.Id);
            var updated = database.UpdateUserNotificationPreferences(
                user.Id,
                new UserNotificationPreferences(
                    request?.Login ?? current.Login,
                    request?.Logout ?? current.Logout,
                    request?.OAuthAuthorize ?? current.OAuthAuthorize,
                    request?.SecurityChange ?? current.SecurityChange));

            var n = deviceAlertNotifier.CurrentNotifications;
            var srv = new ServerNotificationTogglesDto(n.LoginEnabled, n.LogoutEnabled, n.OAuthAuthorizeEnabled, n.SecurityChangeEnabled);
            return ApiSuccess(
                StatusCodes.Status200OK,
                "已保存。",
                new AccountNotificationsResponse(srv, updated),
                CoreJsonContext.Default.ApiResponseAccountNotificationsResponse);
        });

        account.MapPost("/delete", async (HttpContext context, DeleteAccountRequest? request) =>
        {
            var (user, sid, error) = await ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            if (!challengeService.ConsumeStepUpToken(request?.StepUpToken, user.Id, sid!, "delete_account"))
            {
                return ApiError(StatusCodes.Status403Forbidden, "STEP_UP_REQUIRED", "请先完成身份核验后再删除账户。");
            }

            var result = database.DeleteAccount(user.Id);
            if (!result.Success)
            {
                return ToMutationResult(result);
            }

            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return ApiSuccess(StatusCodes.Status200OK, "账户已永久删除。", new DeletedResponse(true), CoreJsonContext.Default.ApiResponseDeletedResponse);
        });
    }

    internal static async Task<(UserRecord? User, string? SessionId, IResult? Error)> ResolveAuthenticatedSessionAsync(
        HttpContext context,
        AccountDatabase database)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return (null, null, ApiError(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "未登录或登录已过期。"));
        }

        var user = database.GetUserById(userId);
        if (user is null)
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return (null, null, ApiError(StatusCodes.Status401Unauthorized, "UNAUTHORIZED", "账户不存在或已被删除。"));
        }

        var sid = context.User.FindFirstValue("sid");
        if (!string.IsNullOrWhiteSpace(sid))
        {
            if (!database.IsSessionActive(user.Id, sid))
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return (null, null, ApiError(StatusCodes.Status401Unauthorized, "SESSION_REVOKED", "此设备登录状态已失效，请重新登录。"));
            }
        }
        else
        {
            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            var session = database.CreateSession(
                user.Id,
                deviceType,
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString());
            sid = session.Id;
            await SignInUserAsync(context, user, sid, session.CreatedAt, ResolveSessionAmr(context));
        }

        return (user, sid, null);
    }

    internal static DateTimeOffset ResolveSessionAuthTime(HttpContext context, AccountDatabase database, string userId, string? sid)
    {
        var rawAuthTime = context.User.FindFirstValue("auth_time");
        if (long.TryParse(rawAuthTime, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) && seconds > 0)
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }

        if (!string.IsNullOrWhiteSpace(sid))
        {
            var session = database.GetActiveSession(userId, sid);
            if (session is not null)
            {
                return session.CreatedAt;
            }
        }

        return DateTimeOffset.MinValue;
    }

    internal static IReadOnlyList<string> ResolveSessionAmr(HttpContext context)
    {
        var rawAmr = context.User.FindFirstValue("amr");
        if (string.IsNullOrWhiteSpace(rawAmr))
        {
            return ["pwd"];
        }

        var parts = rawAmr.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length > 0 ? parts : ["pwd"];
    }

    private static bool ValidateReauthTicketUser(
        OAuthService oauthService,
        string? reauthTicketId,
        string authenticatedUserId,
        out IResult? errorResult)
    {
        errorResult = null;
        if (string.IsNullOrWhiteSpace(reauthTicketId))
        {
            return true;
        }

        var ticket = oauthService.GetReauthTicket(reauthTicketId);
        if (ticket is null)
        {
            errorResult = ApiError(StatusCodes.Status400BadRequest, "REAUTH_EXPIRED", "身份核验会话已过期，请返回应用重新发起。");
            return false;
        }

        if (ticket.StrictUserLock &&
            !string.IsNullOrWhiteSpace(ticket.HintedUserId) &&
            !string.Equals(ticket.HintedUserId, authenticatedUserId, StringComparison.Ordinal))
        {
            errorResult = ApiError(StatusCodes.Status403Forbidden, "REAUTH_ACCOUNT_MISMATCH", "必须验证指定账户的身份，不能切换为其他账号。");
            return false;
        }

        return true;
    }

    private static async Task CompleteLoginAndReauthAsync(
        HttpContext context,
        AccountDatabase database,
        OAuthService oauthService,
        UserRecord user,
        string? reauthTicketId,
        string eventType,
        IReadOnlyList<string> amr,
        string? detail = null,
        EmailNotificationDispatcher? deviceAlertNotifier = null)
    {
        var authTime = DateTimeOffset.UtcNow;
        var ticket = oauthService.GetReauthTicket(reauthTicketId);
        var existingUserId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var existingSid = context.User.FindFirstValue("sid");

        string sessionId;
        if (ticket is not null &&
            ticket.ReauthMode &&
            string.Equals(existingUserId, user.Id, StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(existingSid) &&
            database.IsSessionActive(user.Id, existingSid))
        {

            sessionId = existingSid;
            await SignInUserAsync(context, user, sessionId, authTime, amr);
            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, eventType, deviceType, detail ?? ticket.ClientId);
        }
        else
        {
            sessionId = await SignInWithNewSessionAsync(
                context,
                database,
                user,
                eventType,
                detail,
                authTime,
                amr,
                deviceAlertNotifier,
                sendDeviceAlert: true);
        }

        if (ticket is not null)
        {
            oauthService.TryCompleteReauthTicket(ticket.TicketId, user.Id, sessionId, authTime, amr, out _);
        }
    }

    private static async Task<IResult> CompleteLoginFlowAsync(
        HttpContext context,
        AccountDatabase database,
        OAuthService oauthService,
        SecurityChallengeService challengeService,
        UserRecord user,
        string? effectiveReauth,
        string? stepUpPurpose,
        string eventType,
        IReadOnlyList<string> amr,
        string? detail = null,
        string successMessage = "登录成功。",
        EmailNotificationDispatcher? deviceAlertNotifier = null)
    {
        if (!string.IsNullOrWhiteSpace(stepUpPurpose))
        {
            var (authUser, sid, authErr) = await ResolveAuthenticatedSessionAsync(context, database);
            if (authUser is null || string.IsNullOrWhiteSpace(sid))
            {
                return authErr!;
            }

            if (!string.Equals(authUser.Id, user.Id, StringComparison.Ordinal))
            {
                return ApiError(StatusCodes.Status403Forbidden, "REAUTH_ACCOUNT_MISMATCH", "必须验证当前已登录账户的身份，不能切换为其他账号。");
            }

            var stepUpToken = challengeService.CreateStepUpToken(authUser.Id, sid, stepUpPurpose);
            return ApiSuccess(StatusCodes.Status200OK, "身份核验通过。", new StepUpVerifiedResponse(
                true,
                stepUpToken,
                UserDto.FromRecord(authUser)), CoreJsonContext.Default.ApiResponseStepUpVerifiedResponse);
        }

        await CompleteLoginAndReauthAsync(
            context,
            database,
            oauthService,
            user,
            effectiveReauth,
            eventType,
            amr,
            detail,
            deviceAlertNotifier);
        return ApiSuccess(StatusCodes.Status200OK, successMessage, new UserPayload(UserDto.FromRecord(user)), CoreJsonContext.Default.ApiResponseUserPayload);
    }

    private static async Task<(UserRecord? User, IResult? Error)> ResolveAuthenticatedUserAsync(
        HttpContext context,
        AccountDatabase database)
    {
        var (user, _, error) = await ResolveAuthenticatedSessionAsync(context, database);
        return (user, error);
    }

    private static IResult ToMutationResult(AuthOperationResult result)
    {
        if (!result.Success || result.User is null)
        {
            var errorCode = result.ErrorCode ?? "VALIDATION_ERROR";
            var statusCode = errorCode switch
            {
                "EMAIL_CONFLICT" or "USERNAME_CONFLICT" => StatusCodes.Status409Conflict,
                "ADMIN_CANNOT_DELETE" => StatusCodes.Status403Forbidden,
                "NOT_FOUND" => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status400BadRequest
            };
            return ApiError(statusCode, errorCode, result.ErrorMessage ?? "保存失败。");
        }

        return ApiSuccess(StatusCodes.Status200OK, "已保存。", new UserPayload(UserDto.FromRecord(result.User)), CoreJsonContext.Default.ApiResponseUserPayload);
    }

    private static string? NormalizeEmailForVerification(string? rawEmail)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            return null;
        }

        var trimmed = rawEmail.Trim();
        if (trimmed.Length > AccountDatabase.MaxIdentifierLength)
        {
            return null;
        }

        if (!MailAddress.TryCreate(trimmed, out var mail) ||
            !string.Equals(mail.Address, trimmed, StringComparison.OrdinalIgnoreCase) ||
            !mail.Host.Contains('.', StringComparison.Ordinal))
        {
            return null;
        }

        return mail.Address.ToLowerInvariant();
    }

    internal static string MaskEmail(string email)
    {
        var atIndex = email.IndexOf('@');
        if (atIndex <= 1)
        {
            return email;
        }
        return $"{email[0]}***{email[atIndex..]}";
    }

    private static async Task<string> SignInWithNewSessionAsync(
        HttpContext context,
        AccountDatabase database,
        UserRecord user,
        string eventType,
        string? detail = null,
        DateTimeOffset? authTime = null,
        IReadOnlyList<string>? amr = null,
        EmailNotificationDispatcher? deviceAlertNotifier = null,
        bool sendDeviceAlert = true)
    {
        var effectiveAuthTime = authTime ?? DateTimeOffset.UtcNow;
        var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
        var (isNewDevice, knownDeviceToken) = database.EnsureKnownDevice(
            user.Id,
            context.Request.Cookies[KnownDeviceCookieName],
            deviceType);

        context.Response.Cookies.Append(KnownDeviceCookieName, knownDeviceToken, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddDays(365),
            Path = "/"
        });

        var session = database.CreateSession(
            user.Id,
            deviceType,
            context.Connection.RemoteIpAddress?.ToString(),
            context.Request.Headers.UserAgent.ToString());
        await SignInUserAsync(context, user, session.Id, effectiveAuthTime, amr);
        database.RecordSecurityEvent(user.Id, eventType, deviceType, detail);

        if (sendDeviceAlert && isNewDevice && deviceAlertNotifier is not null)
        {
            deviceAlertNotifier.DispatchLoginAlert(user, deviceType);
        }

        return session.Id;
    }

    private static async Task SignInUserAsync(
        HttpContext context,
        UserRecord user,
        string? sessionId = null,
        DateTimeOffset? authTime = null,
        IReadOnlyList<string>? amr = null)
    {
        var effectiveAuthTime = authTime ?? DateTimeOffset.UtcNow;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.PrimaryAccount),
            new("auth_time", effectiveAuthTime.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
        };

        if (amr is { Count: > 0 })
        {
            claims.Add(new Claim("amr", string.Join(',', amr)));
        }

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, user.Email));
        }

        if (!string.IsNullOrWhiteSpace(sessionId))
        {
            claims.Add(new Claim("sid", sessionId));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                AllowRefresh = true
            });
    }

    private static PasskeyAssertionOptions BuildPasskeyAssertionOptions(
        HttpContext context,
        AccountDatabase database,
        WebAuthnService webAuthnService,
        UserRecord? targetUser)
    {
        var rpId = context.Request.Host.Host;
        var challenge = webAuthnService.IssueChallenge(userId: null, "webauthn.get", rpId);
        PasskeyAllowCredential[] allowCredentials = targetUser is not null
            ? database.GetPasskeys(targetUser.Id)
                .Select(p => new PasskeyAllowCredential("public-key", p.CredentialId))
                .ToArray()
            : [];

        return new PasskeyAssertionOptions(
            challenge,
            rpId,
            60000,
            "preferred",
            allowCredentials);
    }

    private static string? NormalizeStepUpPurpose(string? rawPurpose)
    {
        return rawPurpose?.Trim() switch
        {
            "change_password" => "change_password",
            "delete_account" => "delete_account",
            _ => null
        };
    }

    private static async Task<(bool Started, IResult? Response)> TryStartTwoFactorChallengeAsync(
        HttpContext context,
        AccountDatabase database,
        EmailVerificationService verificationService,
        SmtpEmailService emailService,
        SecurityChallengeService challengeService,
        Func<SmtpConfig> getSmtpConfig,
        UserRecord user,
        UserSecuritySettings secSettings,
        string? purpose)
    {
        if (secSettings.AuthenticatorEnabled)
        {
            var challenge = challengeService.CreateTwoFactorChallenge(user.Id, "totp", user.Email, purpose);
            return (true, ApiSuccess(StatusCodes.Status200OK, "需要进行两步验证。", new TwoFactorTotpChallengeResponse(
                true,
                "totp",
                challenge.Token), CoreJsonContext.Default.ApiResponseTwoFactorTotpChallengeResponse));
        }

        var smtp = getSmtpConfig();
        if (!string.IsNullOrWhiteSpace(user.Email) && smtp.IsConfigured)
        {
            var normalizedEmail = user.Email.Trim().ToLowerInvariant();
            var (allowed, retryAfterSeconds, code) = verificationService.IssueCode(normalizedEmail);
            if (!allowed || string.IsNullOrEmpty(code))
            {
                return (true, Results.Json(
                    new ApiResponse<CooldownResponse>(
                        false,
                        "EMAIL_CODE_COOLDOWN",
                        $"发送过于频繁，请 {retryAfterSeconds} 秒后再试。",
                        new CooldownResponse(retryAfterSeconds)),
                    CoreJsonContext.Default.ApiResponseCooldownResponse,
                    statusCode: StatusCodes.Status429TooManyRequests));
            }

            try
            {
                await emailService.SendVerificationCodeAsync(
                    smtp,
                    normalizedEmail,
                    code,
                    user.PreferredLanguage,
                    context.RequestAborted);
            }
            catch
            {
                verificationService.Invalidate(normalizedEmail);
                return (true, ApiError(StatusCodes.Status502BadGateway, "EMAIL_SEND_FAILED", "两步验证邮件发送失败，请稍后重试。"));
            }

            var challenge = challengeService.CreateTwoFactorChallenge(user.Id, "email", normalizedEmail, purpose);
            return (true, ApiSuccess(StatusCodes.Status200OK, "已发送两步验证邮件验证码。", new TwoFactorEmailChallengeResponse(
                true,
                "email",
                challenge.Token,
                MaskEmail(normalizedEmail),
                EmailVerificationService.CooldownSeconds), CoreJsonContext.Default.ApiResponseTwoFactorEmailChallengeResponse));
        }

        return (false, null);
    }

    private static IResult? VerifyTwoFactorChallengeCode(
        AccountDatabase database,
        EmailVerificationService verificationService,
        SecurityChallengeService.PendingTwoFactorChallenge challenge,
        UserRecord user,
        string? code)
    {
        if (string.Equals(challenge.Method, "totp", StringComparison.Ordinal))
        {
            var secret = database.GetTotpSecret(user.Id);
            if (!TotpService.VerifyCode(secret, code))
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_TOTP_CODE", "身份验证器验证码不正确。");
            }
            return null;
        }

        if (string.Equals(challenge.Method, "email", StringComparison.Ordinal))
        {
            var targetEmail = challenge.Email ?? user.Email;
            if (string.IsNullOrWhiteSpace(targetEmail))
            {
                return ApiError(StatusCodes.Status400BadRequest, "INVALID_EMAIL_CODE", "缺少验证邮箱信息。");
            }

            var (valid, codeErr, codeMsg) = verificationService.VerifyCode(targetEmail, code, consume: true);
            if (!valid)
            {
                return ApiError(StatusCodes.Status400BadRequest, codeErr ?? "INVALID_EMAIL_CODE", codeMsg ?? "验证码校验失败。");
            }
            return null;
        }

        return ApiError(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", "不支持的验证方式。");
    }

    private static IResult ApiSuccess<T>(int statusCode, string message, T? data, JsonTypeInfo<ApiResponse<T>> jsonTypeInfo) =>
        Results.Json(new ApiResponse<T>(true, "OK", message, data), jsonTypeInfo, statusCode: statusCode);

    private static IResult ApiError(int statusCode, string code, string message) =>
        Results.Json(new ApiNullResponse(false, code, message, null), CoreJsonContext.Default.ApiNullResponse, statusCode: statusCode);
}
