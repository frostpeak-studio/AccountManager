using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AccountManager.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

using AccountManager.Contracts;

namespace AccountManager.Core.Web;

public static class OAuthRoutes
{
    public sealed record OAuthApproveRequest(
        string? ClientId,
        string? RedirectUri,
        string? State,
        string? Scope,
        string? CodeChallenge,
        string? CodeChallengeMethod,
        string? Nonce,
        string? Prompt = null,
        string? MaxAge = null,
        string? LoginHint = null,
        string? IdTokenHint = null,
        string? AcrValues = null,
        string? ReauthTicket = null);

    public sealed record OAuthDenyRequest(
        string? ClientId,
        string? RedirectUri,
        string? State,
        string? ReauthTicket = null);

    private sealed record ValidatedOAuthRequest(
        OAuthAppRecord ClientApp,
        string EffectiveRedirectUri,
        HashSet<string> PromptTokens,
        long? MaxAgeSeconds,
        UserRecord? HintedUser,
        bool HintFromIdToken,
        string? RequestedReauthAcr)
    {
        public bool ReauthMode => RequestedReauthAcr is not null;
    }

    public static void MapOAuthRoutes(
        this WebApplication app,
        AccountDatabase database,
        OAuthService oauthService,
        OidcKeyService oidcKeys,
        Func<string> getConfiguredBaseUrl,
        EmailNotificationDispatcher? notificationDispatcher = null)
    {
        app.MapGet("/.well-known/openid-configuration", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "public, max-age=300";
            var issuer = ResolveIssuer(context, getConfiguredBaseUrl);
            return Results.Json(new OidcDiscoveryResponse(
                issuer,
                $"{issuer}/oauth/authorize",
                $"{issuer}/api/v1/oauth/token",
                $"{issuer}/api/v1/oauth/userinfo",
                $"{issuer}/api/v1/oauth/revoke",
                $"{issuer}/.well-known/jwks.json",
                ["code"],
                ["authorization_code", "refresh_token"],
                ["public"],
                ["RS256"],
                ["openid", "profile", "email"],
                ["none", "login", "consent", "select_account"],
                [OAuthService.AcrReauthUrn, OAuthService.AcrReauthShort],
                ["client_secret_basic", "client_secret_post", "none"],
                ["S256", "plain"],
                [
                    "sub", "iss", "aud", "exp", "iat", "auth_time", "nonce", "acr", "amr",
                    "name", "given_name", "middle_name", "family_name",
                    "preferred_username", "email", "email_verified", "gender", "birthdate", "locale"
                ]), CoreJsonContext.Default.OidcDiscoveryResponse);
        });

        app.MapGet("/.well-known/jwks.json", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "public, max-age=3600";
            return Results.Json(oidcKeys.GetJwks(), CoreJsonContext.Default.JwksResponse);
        });

        var oauth = app.MapGroup("/api/v1/oauth");

        oauth.MapGet("/client-info", async (
            HttpContext context,
            string? client_id,
            string? redirect_uri,
            string? response_type,
            string? state,
            string? nonce,
            string? prompt,
            string? max_age,
            string? login_hint,
            string? id_token_hint,
            string? acr_values,
            string? reauth_ticket) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (validated, errResult) = ValidateAuthorizeParameters(
                database,
                oidcKeys,
                client_id,
                redirect_uri,
                response_type,
                prompt,
                max_age,
                login_hint,
                id_token_hint,
                acr_values,
                state);
            if (validated is null)
            {
                return errResult!;
            }

            var (currentUser, currentSid, _) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            var existingTicket = oauthService.GetReauthTicket(reauth_ticket);
            var hasCompletedTicket = IsTicketSatisfiedForRequest(
                existingTicket,
                validated,
                state,
                nonce,
                currentUser?.Id,
                currentSid);

            var reason = DetermineReauthReason(
                context,
                database,
                validated,
                currentUser,
                currentSid,
                hasCompletedTicket);

            if (validated.PromptTokens.Contains("none"))
            {
                var promptNoneError = reason is not null ? "login_required" : "consent_required";
                var promptNoneDesc = reason is not null
                    ? "End-user authentication is required."
                    : "End-user consent confirmation is required.";
                var redirectUrl = OAuthService.AppendQueryParams(
                    validated.EffectiveRedirectUri,
                    new Dictionary<string, string?>
                    {
                        ["error"] = promptNoneError,
                        ["error_description"] = promptNoneDesc,
                        ["state"] = state
                    });
                return Results.Json(new AuthRoutes.ApiResponse<OAuthClientInfoRedirectData>(
                    true,
                    "OK",
                    "需要跳转回应用。",
                    new OAuthClientInfoRedirectData(
                        validated.ClientApp.ClientId,
                        validated.ClientApp.DisplayName,
                        validated.ClientApp.IconUrl,
                        validated.EffectiveRedirectUri,
                        "redirect",
                        redirectUrl)), CoreJsonContext.Default.ApiResponseOAuthClientInfoRedirectData);
            }

            string? activeTicketId = null;
            bool strictUserLock = false;
            OAuthHintDto? hintPayload = null;
            if (reason is not null)
            {
                var targetHintUser = validated.HintedUser ?? (validated.ReauthMode ? currentUser : null);
                strictUserLock = (validated.ReauthMode || validated.HintFromIdToken) && targetHintUser is not null;

                if (CanReusePendingTicket(existingTicket, validated, state, nonce, targetHintUser?.Id, strictUserLock))
                {
                    activeTicketId = existingTicket!.TicketId;
                }
                else
                {
                    var created = oauthService.CreateReauthTicket(
                        validated.ClientApp.ClientId,
                        validated.EffectiveRedirectUri,
                        state,
                        nonce,
                        targetHintUser?.Id,
                        strictUserLock,
                        validated.ReauthMode,
                        validated.RequestedReauthAcr);
                    activeTicketId = created.TicketId;
                }

                hintPayload = BuildHintPayload(
                    targetHintUser,
                    login_hint,
                    currentUser,
                    strictUserLock);
            }
            else if (hasCompletedTicket && existingTicket is not null)
            {
                activeTicketId = existingTicket.TicketId;
            }

            var authTime = hasCompletedTicket && existingTicket?.AuthTime is not null
                ? existingTicket.AuthTime.Value
                : (currentUser is not null
                    ? AuthRoutes.ResolveSessionAuthTime(context, database, currentUser.Id, currentSid)
                    : (DateTimeOffset?)null);

            return Results.Json(new AuthRoutes.ApiResponse<OAuthClientInfoData>(
                true,
                "OK",
                "验证通过。",
                new OAuthClientInfoData(
                    validated.ClientApp.ClientId,
                    validated.ClientApp.DisplayName,
                    validated.ClientApp.IconUrl,
                    validated.EffectiveRedirectUri,
                    reason is not null ? "login" : "consent",
                    reason is not null,
                    reason,
                    validated.ReauthMode,
                    validated.RequestedReauthAcr,
                    activeTicketId,
                    strictUserLock,
                    hintPayload,
                    authTime?.ToUnixTimeSeconds())), CoreJsonContext.Default.ApiResponseOAuthClientInfoData);
        });

        oauth.MapPost("/approve", async (HttpContext context, OAuthApproveRequest? request) =>
        {
            var (user, sid, authError) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null)
            {
                return authError!;
            }

            var (validated, errResult) = ValidateAuthorizeParameters(
                database,
                oidcKeys,
                request?.ClientId,
                request?.RedirectUri,
                "code",
                request?.Prompt,
                request?.MaxAge,
                request?.LoginHint,
                request?.IdTokenHint,
                request?.AcrValues,
                request?.State);
            if (validated is null)
            {
                return errResult!;
            }

            if (validated.PromptTokens.Contains("none"))
            {
                return Error(StatusCodes.Status400BadRequest, "INVALID_REQUEST", "prompt=none 不支持交互式同意授权。");
            }

            if (string.IsNullOrWhiteSpace(validated.ClientApp.ClientSecret) && string.IsNullOrWhiteSpace(request?.CodeChallenge))
            {
                return Error(
                    StatusCodes.Status400BadRequest,
                    "PKCE_REQUIRED",
                    "此公开应用未设置密钥，必须提供 code_challenge（PKCE）。");
            }

            if (!string.IsNullOrWhiteSpace(request?.CodeChallenge))
            {
                var method = request.CodeChallengeMethod ?? "plain";
                if (!string.Equals(method, "S256", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(method, "plain", StringComparison.OrdinalIgnoreCase))
                {
                    return Error(StatusCodes.Status400BadRequest, "INVALID_PKCE_METHOD", "不支持的 code_challenge_method，仅支持 S256 或 plain。");
                }
            }

            var ticket = oauthService.GetReauthTicket(request?.ReauthTicket);
            var hasCompletedTicket = IsTicketSatisfiedForRequest(
                ticket,
                validated,
                request?.State,
                request?.Nonce,
                user.Id,
                sid);

            var pendingReason = DetermineReauthReason(
                context,
                database,
                validated,
                user,
                sid,
                hasCompletedTicket);
            if (pendingReason is not null)
            {
                var codeName = pendingReason == "account_mismatch" ? "REAUTH_ACCOUNT_MISMATCH" : "REAUTH_REQUIRED";
                var status = pendingReason == "account_mismatch" ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized;
                var msg = pendingReason == "account_mismatch"
                    ? "当前登录账号与指定核验账号不一致，请重新验证目标账号。"
                    : "此请求要求重新验证身份或登录过期时间已超出限制，请重新认证后再授权。";
                return Error(status, codeName, msg);
            }

            DateTimeOffset effectiveAuthTime;
            IReadOnlyList<string>? effectiveAmr;
            string? effectiveAcr;
            if (hasCompletedTicket && ticket is not null)
            {
                oauthService.ConsumeReauthTicket(ticket.TicketId);
                effectiveAuthTime = ticket.AuthTime ?? DateTimeOffset.UtcNow;
                effectiveAmr = ticket.Amr ?? AuthRoutes.ResolveSessionAmr(context);
                effectiveAcr = ticket.SatisfiedAcr ?? validated.RequestedReauthAcr;
            }
            else
            {
                var resolvedAuthTime = AuthRoutes.ResolveSessionAuthTime(context, database, user.Id, sid);
                effectiveAuthTime = resolvedAuthTime > DateTimeOffset.MinValue ? resolvedAuthTime : DateTimeOffset.UtcNow;
                effectiveAmr = AuthRoutes.ResolveSessionAmr(context);
                effectiveAcr = null;
            }

            var scope = string.IsNullOrWhiteSpace(request?.Scope) ? "openid profile email" : request.Scope.Trim();
            var code = oauthService.IssueAuthorizationCode(
                user.Id,
                validated.ClientApp.ClientId,
                validated.EffectiveRedirectUri,
                scope,
                request?.CodeChallenge,
                request?.CodeChallengeMethod,
                request?.Nonce,
                effectiveAuthTime,
                effectiveAcr,
                effectiveAmr);

            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            var eventDetail = validated.ReauthMode
                ? $"{validated.ClientApp.DisplayName} ({effectiveAcr})"
                : validated.ClientApp.DisplayName;
            database.RecordSecurityEvent(user.Id, "oauth_authorize", deviceType, eventDetail);
            notificationDispatcher?.DispatchOAuthAuthorizeAlert(user, validated.ClientApp.DisplayName);

            var redirectUrl = OAuthService.AppendQueryParams(
                validated.EffectiveRedirectUri,
                new Dictionary<string, string?>
                {
                    ["code"] = code,
                    ["state"] = request?.State
                });

            return Results.Json(new AuthRoutes.ApiResponse<OAuthRedirectUrlData>(
                true,
                "OK",
                "已授权登录。",
                new OAuthRedirectUrlData(redirectUrl)), CoreJsonContext.Default.ApiResponseOAuthRedirectUrlData);
        });

        oauth.MapPost("/deny", (OAuthDenyRequest? request) =>
        {
            var (clientApp, errResult) = ValidateClientAndRedirect(database, request?.ClientId, request?.RedirectUri);
            if (clientApp is null)
            {
                return errResult!;
            }

            oauthService.ConsumeReauthTicket(request?.ReauthTicket);

            var redirectUrl = OAuthService.AppendQueryParams(
                request!.RedirectUri!.Trim(),
                new Dictionary<string, string?>
                {
                    ["error"] = "access_denied",
                    ["state"] = request.State
                });

            return Results.Json(new AuthRoutes.ApiResponse<OAuthRedirectUrlData>(
                true,
                "OK",
                "已拒绝授权。",
                new OAuthRedirectUrlData(redirectUrl)), CoreJsonContext.Default.ApiResponseOAuthRedirectUrlData);
        });

        oauth.MapPost("/token", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var parameters = await ReadFlexibleParametersAsync(context);
            ApplyBasicClientCredentials(context.Request.Headers.Authorization.ToString(), parameters);

            var grantType = GetParam(parameters, "grant_type");
            var clientId = GetParam(parameters, "client_id");
            var clientSecret = GetParam(parameters, "client_secret");

            var clientApp = database.GetOAuthAppByClientId(clientId);
            if (clientApp is null)
            {
                return OAuthTokenError(StatusCodes.Status401Unauthorized, "invalid_client", "无效的 client_id。");
            }

            if (string.Equals(grantType, "authorization_code", StringComparison.Ordinal))
            {
                var code = GetParam(parameters, "code");
                var redirectUri = GetParam(parameters, "redirect_uri");
                var codeVerifier = GetParam(parameters, "code_verifier");

                var authCode = oauthService.ConsumeAuthorizationCode(code);
                if (authCode is null ||
                    !string.Equals(authCode.ClientId, clientApp.ClientId, StringComparison.Ordinal) ||
                    !string.Equals(authCode.RedirectUri, redirectUri?.Trim(), StringComparison.Ordinal))
                {
                    return OAuthTokenError(StatusCodes.Status400BadRequest, "invalid_grant", "授权码无效、已过期或 redirect_uri 不匹配。");
                }

                var hasPkce = !string.IsNullOrWhiteSpace(authCode.CodeChallenge);
                if (hasPkce)
                {
                    if (!OAuthService.VerifyPkce(authCode.CodeChallenge, authCode.CodeChallengeMethod, codeVerifier))
                    {
                        return OAuthTokenError(StatusCodes.Status400BadRequest, "invalid_grant", "PKCE code_verifier 校验失败。");
                    }

                    if (!string.IsNullOrWhiteSpace(clientApp.ClientSecret) &&
                        !string.IsNullOrWhiteSpace(clientSecret) &&
                        !FixedTimeEqualsStrings(clientApp.ClientSecret, clientSecret))
                    {
                        return OAuthTokenError(StatusCodes.Status401Unauthorized, "invalid_client", "client_secret 不正确。");
                    }
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(clientApp.ClientSecret) ||
                        !FixedTimeEqualsStrings(clientApp.ClientSecret, clientSecret))
                    {
                        return OAuthTokenError(StatusCodes.Status401Unauthorized, "invalid_client", "client_secret 验证失败。");
                    }
                }

                var user = database.GetUserById(authCode.UserId);
                if (user is null)
                {
                    return OAuthTokenError(StatusCodes.Status400BadRequest, "invalid_grant", "关联用户不存在或已被删除。");
                }

                var (accessToken, refreshToken, expiresIn) = database.IssueOAuthTokens(user.Id, clientApp.ClientId, authCode.Scope);
                string? idToken = null;
                if (OidcKeyService.HasScope(authCode.Scope, "openid"))
                {
                    var issuer = ResolveIssuer(context, getConfiguredBaseUrl);
                    idToken = oidcKeys.CreateIdToken(
                        issuer,
                        user,
                        clientApp.ClientId,
                        authCode.Scope,
                        authCode.Nonce,
                        authCode.AuthTime,
                        expiresIn,
                        authCode.Acr,
                        authCode.Amr);
                }

                return Results.Json(new OAuthTokenPayload(
                    accessToken,
                    "Bearer",
                    expiresIn,
                    refreshToken,
                    authCode.Scope,
                    AuthRoutes.UserDto.FromRecord(user),
                    idToken), CoreJsonContext.Default.OAuthTokenPayload);
            }

            if (string.Equals(grantType, "refresh_token", StringComparison.Ordinal))
            {
                if (!string.IsNullOrWhiteSpace(clientApp.ClientSecret) &&
                    !string.IsNullOrWhiteSpace(clientSecret) &&
                    !FixedTimeEqualsStrings(clientApp.ClientSecret, clientSecret))
                {
                    return OAuthTokenError(StatusCodes.Status401Unauthorized, "invalid_client", "client_secret 验证失败。");
                }

                var refreshTokenInput = GetParam(parameters, "refresh_token");
                var existing = database.ConsumeRefreshToken(refreshTokenInput, clientApp.ClientId);
                if (existing is null)
                {
                    return OAuthTokenError(StatusCodes.Status400BadRequest, "invalid_grant", "refresh_token 无效或已过期。");
                }

                var user = database.GetUserById(existing.UserId);
                if (user is null)
                {
                    return OAuthTokenError(StatusCodes.Status400BadRequest, "invalid_grant", "关联用户不存在或已被删除。");
                }

                var (accessToken, refreshToken, expiresIn) = database.IssueOAuthTokens(user.Id, clientApp.ClientId, existing.Scope);
                string? idToken = null;
                if (OidcKeyService.HasScope(existing.Scope, "openid"))
                {
                    var issuer = ResolveIssuer(context, getConfiguredBaseUrl);
                    idToken = oidcKeys.CreateIdToken(
                        issuer,
                        user,
                        clientApp.ClientId,
                        existing.Scope,
                        nonce: null,
                        DateTimeOffset.UtcNow,
                        expiresIn);
                }

                return Results.Json(new OAuthTokenPayload(
                    accessToken,
                    "Bearer",
                    expiresIn,
                    refreshToken,
                    existing.Scope,
                    User: null,
                    IdToken: idToken), CoreJsonContext.Default.OAuthTokenPayload);
            }

            return OAuthTokenError(StatusCodes.Status400BadRequest, "unsupported_grant_type", "仅支持 authorization_code 与 refresh_token。");
        });

        oauth.MapMethods("/userinfo", [HttpMethods.Get, HttpMethods.Post], async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var rawToken = await ResolveBearerOrFormAccessTokenAsync(context);
            if (string.IsNullOrWhiteSpace(rawToken))
            {
                return OAuthTokenError(StatusCodes.Status401Unauthorized, "invalid_token", "缺少 Bearer Token。");
            }

            var tokenRecord = database.GetValidAccessToken(rawToken);
            if (tokenRecord is null)
            {
                return OAuthTokenError(StatusCodes.Status401Unauthorized, "invalid_token", "access_token 无效或已过期。");
            }

            var user = database.GetUserById(tokenRecord.UserId);
            if (user is null)
            {
                return OAuthTokenError(StatusCodes.Status401Unauthorized, "invalid_token", "关联账户不存在。");
            }

            return Results.Json(new OidcUserInfoResponse(
                user.Id,
                user.Id,
                user.Username,
                user.Username,
                user.Email,
                !string.IsNullOrWhiteSpace(user.Email),
                user.FirstName,
                user.MiddleName,
                user.LastName,
                user.FirstName,
                user.LastName,
                user.FullNameDisplay == "-" ? null : user.FullNameDisplay,
                user.BirthDate,
                user.BirthDate,
                user.Gender,
                user.PreferredLanguage,
                user.PreferredLanguage,
                user.CreatedAt), CoreJsonContext.Default.OidcUserInfoResponse);
        });

        oauth.MapPost("/revoke", async (HttpContext context) =>
        {
            var parameters = await ReadFlexibleParametersAsync(context);
            var token = GetParam(parameters, "token");
            database.RevokeOAuthToken(token);
            return Results.Json(new ApiNullResponse(true, "OK", "已吊销令牌。", null), CoreJsonContext.Default.ApiNullResponse);
        });
    }

    internal static string ResolveIssuer(HttpContext context, Func<string> getConfiguredBaseUrl)
    {
        var configured = getConfiguredBaseUrl();
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured.Trim().TrimEnd('/');
        }

        return $"{context.Request.Scheme}://{context.Request.Host}".TrimEnd('/');
    }

    private static async Task<string?> ResolveBearerOrFormAccessTokenAsync(HttpContext context)
    {
        var authHeader = context.Request.Headers.Authorization.ToString();
        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return authHeader["Bearer ".Length..].Trim();
        }

        if (HttpMethods.IsPost(context.Request.Method) && context.Request.HasFormContentType)
        {
            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var token = form["access_token"].ToString();
            return string.IsNullOrWhiteSpace(token) ? null : token.Trim();
        }

        return null;
    }

    private static (OAuthAppRecord? App, IResult? Error) ValidateClientAndRedirect(
        AccountDatabase database,
        string? clientId,
        string? redirectUri)
    {
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return (null, Error(StatusCodes.Status400BadRequest, "INVALID_CLIENT", "缺少 client_id 参数。"));
        }

        var app = database.GetOAuthAppByClientId(clientId);
        if (app is null)
        {
            return (null, Error(StatusCodes.Status404NotFound, "INVALID_CLIENT", "未找到对应的接入应用（client_id 无效）。"));
        }

        if (!OAuthService.IsRedirectUriAllowed(app, redirectUri))
        {
            return (null, Error(StatusCodes.Status400BadRequest, "INVALID_REDIRECT_URI", "回调地址（redirect_uri）未在允许列表中或格式无效。"));
        }

        return (app, null);
    }

    private static async Task<Dictionary<string, string?>> ReadFlexibleParametersAsync(HttpContext context)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        if (context.Request.HasFormContentType)
        {
            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            foreach (var kvp in form)
            {
                result[kvp.Key] = kvp.Value.ToString();
            }
            return result;
        }

        try
        {
            using var doc = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    result[prop.Name] = prop.Value.ValueKind switch
                    {
                        JsonValueKind.String => prop.Value.GetString(),
                        JsonValueKind.Null or JsonValueKind.Undefined => null,
                        _ => prop.Value.ToString()
                    };
                }
            }
        }
        catch
        {

        }

        return result;
    }

    private static void ApplyBasicClientCredentials(string authHeader, Dictionary<string, string?> parameters)
    {
        if (!authHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(authHeader["Basic ".Length..].Trim()));
            var idx = decoded.IndexOf(':', StringComparison.Ordinal);
            if (idx <= 0)
            {
                return;
            }

            parameters["client_id"] = Uri.UnescapeDataString(decoded[..idx]);
            parameters["client_secret"] = Uri.UnescapeDataString(decoded[(idx + 1)..]);
        }
        catch
        {

        }
    }

    private static string? GetParam(Dictionary<string, string?> parameters, string key) =>
        parameters.TryGetValue(key, out var val) ? val : null;

    private static bool FixedTimeEqualsStrings(string? a, string? b)
    {
        if (a is null || b is null)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(a),
            Encoding.UTF8.GetBytes(b));
    }

    private static (ValidatedOAuthRequest? Validated, IResult? Error) ValidateAuthorizeParameters(
        AccountDatabase database,
        OidcKeyService oidcKeys,
        string? clientId,
        string? redirectUri,
        string? responseType,
        string? prompt,
        string? maxAgeRaw,
        string? loginHint,
        string? idTokenHint,
        string? acrValues,
        string? state)
    {
        var (clientApp, errResult) = ValidateClientAndRedirect(database, clientId, redirectUri);
        if (clientApp is null)
        {
            return (null, errResult);
        }

        var effectiveRedirectUri = redirectUri!.Trim();
        var effectiveResponseType = string.IsNullOrWhiteSpace(responseType) ? "code" : responseType.Trim();
        if (!string.Equals(effectiveResponseType, "code", StringComparison.Ordinal))
        {
            return (null, RedirectableOidcError(
                StatusCodes.Status400BadRequest,
                "UNSUPPORTED_RESPONSE_TYPE",
                "仅支持 response_type=code。",
                effectiveRedirectUri,
                "unsupported_response_type",
                state));
        }

        var promptTokens = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(prompt))
        {
            foreach (var token in prompt.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (token is not ("none" or "login" or "consent" or "select_account"))
                {
                    return (null, RedirectableOidcError(
                        StatusCodes.Status400BadRequest,
                        "INVALID_REQUEST",
                        $"不支持的 prompt 参数值：{token}。",
                        effectiveRedirectUri,
                        "invalid_request",
                        state));
                }
                promptTokens.Add(token);
            }

            if (promptTokens.Contains("none") && promptTokens.Count > 1)
            {
                return (null, RedirectableOidcError(
                    StatusCodes.Status400BadRequest,
                    "INVALID_REQUEST",
                    "prompt=none 不能与其他 prompt 值同时使用。",
                    effectiveRedirectUri,
                    "invalid_request",
                    state));
            }
        }

        long? maxAgeSeconds = null;
        if (!string.IsNullOrWhiteSpace(maxAgeRaw))
        {
            if (!long.TryParse(maxAgeRaw.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsedMaxAge))
            {
                return (null, RedirectableOidcError(
                    StatusCodes.Status400BadRequest,
                    "INVALID_REQUEST",
                    "max_age 必须为非负整数。",
                    effectiveRedirectUri,
                    "invalid_request",
                    state));
            }
            maxAgeSeconds = parsedMaxAge;
        }

        var requestedReauthAcr = OAuthService.ResolveRequestedReauthAcr(acrValues);
        var reauthMode = requestedReauthAcr is not null;

        UserRecord? idTokenHintUser = null;
        if (!string.IsNullOrWhiteSpace(idTokenHint))
        {
            var (valid, sub, hintErr) = oidcKeys.ValidateIdTokenHint(idTokenHint);
            if (!valid || string.IsNullOrWhiteSpace(sub))
            {
                return (null, RedirectableOidcError(
                    StatusCodes.Status400BadRequest,
                    "INVALID_REQUEST",
                    hintErr ?? "id_token_hint 无效。",
                    effectiveRedirectUri,
                    "invalid_request",
                    state));
            }

            idTokenHintUser = database.GetUserById(sub);
            if (idTokenHintUser is null)
            {
                return (null, RedirectableOidcError(
                    StatusCodes.Status400BadRequest,
                    "INVALID_REQUEST",
                    "id_token_hint 指向的账户不存在。",
                    effectiveRedirectUri,
                    "login_required",
                    state));
            }
        }

        UserRecord? loginHintUser = null;
        if (!string.IsNullOrWhiteSpace(loginHint))
        {
            loginHintUser = database.FindUserByLoginHint(loginHint);
            if (reauthMode && loginHintUser is null)
            {
                return (null, RedirectableOidcError(
                    StatusCodes.Status404NotFound,
                    "INVALID_LOGIN_HINT",
                    "未找到 login_hint 指定的账户，无法执行身份核验。",
                    effectiveRedirectUri,
                    "login_required",
                    state));
            }

            if (idTokenHintUser is not null &&
                (loginHintUser is null || !string.Equals(idTokenHintUser.Id, loginHintUser.Id, StringComparison.Ordinal)))
            {
                return (null, RedirectableOidcError(
                    StatusCodes.Status400BadRequest,
                    "INVALID_REQUEST",
                    "login_hint 与 id_token_hint 指向了不同的账户。",
                    effectiveRedirectUri,
                    "invalid_request",
                    state));
            }
        }

        var hintedUser = idTokenHintUser ?? loginHintUser;
        return (new ValidatedOAuthRequest(
            clientApp,
            effectiveRedirectUri,
            promptTokens,
            maxAgeSeconds,
            hintedUser,
            idTokenHintUser is not null,
            requestedReauthAcr), null);
    }

    private static bool IsTicketSatisfiedForRequest(
        OAuthService.OAuthReauthTicket? ticket,
        ValidatedOAuthRequest validated,
        string? state,
        string? nonce,
        string? userId,
        string? sessionId)
    {
        if (ticket is null || !ticket.Completed || string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        if (!string.Equals(ticket.ClientId, validated.ClientApp.ClientId, StringComparison.Ordinal) ||
            !string.Equals(ticket.RedirectUri, validated.EffectiveRedirectUri, StringComparison.Ordinal) ||
            !string.Equals(ticket.State, NormalizeOptional(state), StringComparison.Ordinal) ||
            !string.Equals(ticket.Nonce, NormalizeOptional(nonce), StringComparison.Ordinal) ||
            !string.Equals(ticket.CompletedUserId, userId, StringComparison.Ordinal) ||
            !string.Equals(ticket.CompletedSessionId, sessionId, StringComparison.Ordinal))
        {
            return false;
        }

        if (ticket.StrictUserLock &&
            !string.IsNullOrWhiteSpace(ticket.HintedUserId) &&
            !string.Equals(ticket.HintedUserId, userId, StringComparison.Ordinal))
        {
            return false;
        }

        if (validated.ReauthMode &&
            (!ticket.ReauthMode || !string.Equals(ticket.SatisfiedAcr, validated.RequestedReauthAcr, StringComparison.Ordinal)))
        {
            return false;
        }

        return true;
    }

    private static string? DetermineReauthReason(
        HttpContext context,
        AccountDatabase database,
        ValidatedOAuthRequest validated,
        UserRecord? currentUser,
        string? currentSid,
        bool hasCompletedTicket)
    {
        if (currentUser is null)
        {
            return "unauthenticated";
        }

        if (validated.HintedUser is not null &&
            !string.Equals(currentUser.Id, validated.HintedUser.Id, StringComparison.Ordinal))
        {
            return "account_mismatch";
        }

        if (validated.ReauthMode && !hasCompletedTicket)
        {
            return "acr_reauth";
        }

        if ((validated.PromptTokens.Contains("login") || validated.PromptTokens.Contains("select_account")) && !hasCompletedTicket)
        {
            return validated.PromptTokens.Contains("login") ? "prompt_login" : "prompt_select_account";
        }

        if (validated.MaxAgeSeconds.HasValue && !hasCompletedTicket)
        {
            if (validated.MaxAgeSeconds.Value == 0)
            {
                return "max_age";
            }

            var authTime = AuthRoutes.ResolveSessionAuthTime(context, database, currentUser.Id, currentSid);
            if (authTime == DateTimeOffset.MinValue ||
                (DateTimeOffset.UtcNow - authTime).TotalSeconds > validated.MaxAgeSeconds.Value)
            {
                return "max_age";
            }
        }

        return null;
    }

    private static bool CanReusePendingTicket(
        OAuthService.OAuthReauthTicket? ticket,
        ValidatedOAuthRequest validated,
        string? state,
        string? nonce,
        string? hintedUserId,
        bool strictUserLock)
    {
        return ticket is not null &&
               !ticket.Completed &&
               string.Equals(ticket.ClientId, validated.ClientApp.ClientId, StringComparison.Ordinal) &&
               string.Equals(ticket.RedirectUri, validated.EffectiveRedirectUri, StringComparison.Ordinal) &&
               string.Equals(ticket.State, NormalizeOptional(state), StringComparison.Ordinal) &&
               string.Equals(ticket.Nonce, NormalizeOptional(nonce), StringComparison.Ordinal) &&
               string.Equals(ticket.HintedUserId, hintedUserId, StringComparison.Ordinal) &&
               ticket.StrictUserLock == strictUserLock &&
               ticket.ReauthMode == validated.ReauthMode &&
               string.Equals(ticket.SatisfiedAcr, validated.RequestedReauthAcr, StringComparison.Ordinal);
    }

    private static OAuthHintDto? BuildHintPayload(
        UserRecord? targetHintUser,
        string? rawLoginHint,
        UserRecord? currentUser,
        bool strictUserLock)
    {
        if (targetHintUser is null)
        {
            if (string.IsNullOrWhiteSpace(rawLoginHint))
            {
                return null;
            }

            return new OAuthHintDto(
                rawLoginHint.Trim(),
                rawLoginHint.Trim(),
                null,
                false);
        }

        var trimmedRaw = rawLoginHint?.Trim();
        var isSameAsCurrent = currentUser is not null && string.Equals(currentUser.Id, targetHintUser.Id, StringComparison.Ordinal);
        var callerAlreadyKnowsEmail = !string.IsNullOrWhiteSpace(trimmedRaw) &&
                                      !string.IsNullOrWhiteSpace(targetHintUser.Email) &&
                                      string.Equals(trimmedRaw, targetHintUser.Email, StringComparison.OrdinalIgnoreCase);

        var safeEmail = string.IsNullOrWhiteSpace(targetHintUser.Email)
            ? null
            : (isSameAsCurrent || callerAlreadyKnowsEmail
                ? targetHintUser.Email
                : AuthRoutes.MaskEmail(targetHintUser.Email));

        string? editableIdentifier = strictUserLock
            ? null
            : (!string.IsNullOrWhiteSpace(trimmedRaw) && !string.Equals(trimmedRaw, targetHintUser.Id, StringComparison.OrdinalIgnoreCase)
                ? trimmedRaw
                : targetHintUser.Username);

        var displayPrimary = targetHintUser.Username
                             ?? (targetHintUser.FullNameDisplay != "-" ? targetHintUser.FullNameDisplay : null)
                             ?? safeEmail
                             ?? "-";

        return new OAuthHintDto(
            editableIdentifier,
            displayPrimary,
            safeEmail,
            strictUserLock);
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrEmpty(value) ? null : value;

    private static IResult RedirectableOidcError(
        int statusCode,
        string code,
        string message,
        string redirectUri,
        string oidcError,
        string? state)
    {
        var redirectUrl = OAuthService.AppendQueryParams(
            redirectUri,
            new Dictionary<string, string?>
            {
                ["error"] = oidcError,
                ["error_description"] = message,
                ["state"] = state
            });

        return Results.Json(
            new AuthRoutes.ApiResponse<OAuthRedirectErrorData>(false, code, message, new OAuthRedirectErrorData(redirectUrl, oidcError)),
            CoreJsonContext.Default.ApiResponseOAuthRedirectErrorData,
            statusCode: statusCode);
    }

    private static IResult Error(int statusCode, string code, string message) =>
        Results.Json(new ApiNullResponse(false, code, message, null), CoreJsonContext.Default.ApiNullResponse, statusCode: statusCode);

    private static IResult OAuthTokenError(int statusCode, string error, string errorDescription) =>
        Results.Json(new OAuthTokenErrorResponse(error, errorDescription), CoreJsonContext.Default.OAuthTokenErrorResponse, statusCode: statusCode);
}
