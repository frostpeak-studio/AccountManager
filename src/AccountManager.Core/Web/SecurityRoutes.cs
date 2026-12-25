using AccountManager.Core.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

using AccountManager.Contracts;

namespace AccountManager.Core.Web;

public static class SecurityRoutes
{
    public sealed record SetTwoStepRequest(bool Enabled);

    public sealed record VerifyAuthenticatorSetupRequest(string? Code);

    public sealed record PasskeyAttestationResponseDto(
        string? ClientDataJSON,
        string? AttestationObject);

    public sealed record VerifyPasskeyRegisterRequest(
        string? Name,
        string? Id,
        string? RawId,
        PasskeyAttestationResponseDto? Response);

    public sealed record RenameItemRequest(string? Name);

    public static void MapSecurityRoutes(
        this WebApplication app,
        AccountDatabase database,
        WebAuthnService webAuthnService,
        SecurityChallengeService challengeService,
        EmailNotificationDispatcher? notificationDispatcher = null)
    {
        var sec = app.MapGroup("/api/v1/security");

        sec.MapGet("/overview", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (user, sid, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var settings = database.GetUserSecuritySettings(user.Id);
            var passkeys = database.GetPasskeys(user.Id);
            var sessions = database.GetActiveSessions(user.Id);
            var recentEvents = database.GetSecurityEvents(user.Id, limit: 3);
            var totalEventsCount = database.GetSecurityEventsCount(user.Id);

            var groupedDevices = sessions
                .GroupBy(s => s.DeviceType, StringComparer.OrdinalIgnoreCase)
                .Select(g => new GroupedDeviceDto(
                    g.First().DeviceType,
                    g.Count(),
                    g.Select(x => x.DeviceName).Take(3).ToArray(),
                    g.Any(x => x.Id == sid)))
                .ToArray();

            return Results.Json(new AuthRoutes.ApiResponse<SecurityOverviewResponse>(
                true,
                "OK",
                "获取成功。",
                new SecurityOverviewResponse(
                    settings.TwoStepEnabled,
                    settings.TwoStepEnabledAt,
                    settings.AuthenticatorEnabled,
                    settings.AuthenticatorAddedAt,
                    passkeys.Count,
                    sessions.Count,
                    groupedDevices,
                    recentEvents.Select(ToEventDto).ToArray(),
                    totalEventsCount)), CoreJsonContext.Default.ApiResponseSecurityOverviewResponse);
        });

        sec.MapGet("/activity", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var events = database.GetSecurityEvents(user.Id, limit: 100);
            return Results.Json(new AuthRoutes.ApiResponse<SecurityActivityResponse>(
                true,
                "OK",
                "获取成功。",
                new SecurityActivityResponse(events.Select(ToEventDto).ToArray())), CoreJsonContext.Default.ApiResponseSecurityActivityResponse);
        });

        sec.MapPatch("/two-step", async (HttpContext context, SetTwoStepRequest? request) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var enabled = request?.Enabled ?? false;
            var current = database.GetUserSecuritySettings(user.Id);
            var updated = database.SetTwoStepEnabled(user.Id, enabled);

            if (current.TwoStepEnabled != updated.TwoStepEnabled)
            {
                var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
                var secEvent = updated.TwoStepEnabled ? "two_step_enabled" : "two_step_disabled";
                database.RecordSecurityEvent(
                    user.Id,
                    secEvent,
                    deviceType);
                notificationDispatcher?.DispatchSecurityChangeAlert(user, secEvent);
            }

            return Results.Json(new AuthRoutes.ApiResponse<TwoStepStatusResponse>(
                true,
                "OK",
                updated.TwoStepEnabled ? "已启用两步验证。" : "已停用两步验证。",
                new TwoStepStatusResponse(updated.TwoStepEnabled, updated.TwoStepEnabledAt)), CoreJsonContext.Default.ApiResponseTwoStepStatusResponse);
        });

        sec.MapPost("/authenticator/setup", async (HttpContext context) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var secret = challengeService.CreateTotpSetupSecret(user.Id);
            var accountLabel = user.Email ?? user.Username ?? user.Id;
            var otpauthUri = TotpService.BuildOtpAuthUri(accountLabel, secret);
            var qrSvg = QrCodeGenerator.RenderSvg(otpauthUri);
            var manualKey = TotpService.FormatManualKey(secret);

            return Results.Json(new AuthRoutes.ApiResponse<AuthenticatorSetupResponse>(
                true,
                "OK",
                "已生成身份验证器密钥。",
                new AuthenticatorSetupResponse(manualKey, otpauthUri, qrSvg)), CoreJsonContext.Default.ApiResponseAuthenticatorSetupResponse);
        });

        sec.MapPost("/authenticator/verify", async (HttpContext context, VerifyAuthenticatorSetupRequest? request) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var pendingSecret = challengeService.GetPendingTotpSecret(user.Id);
            if (string.IsNullOrWhiteSpace(pendingSecret))
            {
                return Error(StatusCodes.Status400BadRequest, "TOTP_SETUP_EXPIRED", "身份验证器设置已过期，请重新生成二维码。");
            }

            if (!TotpService.VerifyCode(pendingSecret, request?.Code))
            {
                return Error(StatusCodes.Status400BadRequest, "INVALID_TOTP_CODE", "验证码无效，请确认手机时间准确并重试。");
            }

            challengeService.ClearPendingTotpSetup(user.Id);
            var settings = database.EnableTotp(user.Id, pendingSecret);
            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, "authenticator_added", deviceType);
            notificationDispatcher?.DispatchSecurityChangeAlert(user, "authenticator_added");

            return Results.Json(new AuthRoutes.ApiResponse<AuthenticatorStatusResponse>(
                true,
                "OK",
                "身份验证器已绑定。",
                new AuthenticatorStatusResponse(settings.AuthenticatorEnabled, settings.AuthenticatorAddedAt)), CoreJsonContext.Default.ApiResponseAuthenticatorStatusResponse);
        });

        sec.MapDelete("/authenticator", async (HttpContext context) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            challengeService.ClearPendingTotpSetup(user.Id);
            var settings = database.DisableTotp(user.Id);
            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, "authenticator_removed", deviceType);
            notificationDispatcher?.DispatchSecurityChangeAlert(user, "authenticator_removed");

            return Results.Json(new AuthRoutes.ApiResponse<AuthenticatorStatusResponse>(
                true,
                "OK",
                "已移除身份验证器。",
                new AuthenticatorStatusResponse(settings.AuthenticatorEnabled, settings.AuthenticatorAddedAt)), CoreJsonContext.Default.ApiResponseAuthenticatorStatusResponse);
        });

        sec.MapGet("/passkeys", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var passkeys = database.GetPasskeys(user.Id);
            return Results.Json(new AuthRoutes.ApiResponse<PasskeysListResponse>(
                true,
                "OK",
                "获取成功。",
                new PasskeysListResponse(passkeys.Select(ToPasskeyDto).ToArray())), CoreJsonContext.Default.ApiResponsePasskeysListResponse);
        });

        sec.MapPost("/passkeys/register/options", async (HttpContext context) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var rpId = context.Request.Host.Host;
            var challenge = webAuthnService.IssueChallenge(user.Id, "webauthn.create", rpId);
            var existingPasskeys = database.GetPasskeys(user.Id);

            return Results.Json(new AuthRoutes.ApiResponse<PasskeyRegisterOptionsResponse>(
                true,
                "OK",
                "已生成通行密钥注册选项。",
                new PasskeyRegisterOptionsResponse(
                    challenge,
                    new PasskeyRpDto("FrostPeak Account", rpId),
                    new PasskeyUserDto(
                        WebAuthnService.Base64UrlEncode(System.Text.Encoding.UTF8.GetBytes(user.Id)),
                        user.PrimaryAccount,
                        user.FullNameDisplay != "-" ? user.FullNameDisplay : user.PrimaryAccount),
                    [
                        new PasskeyPubKeyCredParamDto("public-key", -7),
                        new PasskeyPubKeyCredParamDto("public-key", -257)
                    ],
                    60000,
                    "none",
                    existingPasskeys.Select(p => new PasskeyAllowCredential("public-key", p.CredentialId)).ToArray(),
                    new PasskeyAuthenticatorSelectionDto("preferred", false, "preferred"))), CoreJsonContext.Default.ApiResponsePasskeyRegisterOptionsResponse);
        });

        sec.MapPost("/passkeys/register/verify", async (HttpContext context, VerifyPasskeyRegisterRequest? request) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var expectedOrigin = $"{context.Request.Scheme}://{context.Request.Host}";
            var rpId = context.Request.Host.Host;
            var verified = webAuthnService.VerifyAttestation(
                user.Id,
                request?.Response?.ClientDataJSON,
                request?.Response?.AttestationObject,
                expectedOrigin,
                rpId,
                out var errCode,
                out var errMsg);

            if (verified is null)
            {
                return Error(StatusCodes.Status400BadRequest, errCode, errMsg);
            }

            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            var defaultName = deviceType is not "Unknown" ? $"{deviceType} Passkey" : "Passkey";
            var effectiveName = string.IsNullOrWhiteSpace(request?.Name) ? defaultName : request.Name;

            var (ok, addErrCode, addErrMsg, passkey) = database.AddPasskey(
                user.Id,
                verified.CredentialIdBase64Url,
                verified.PublicKeyBase64,
                verified.Algorithm,
                verified.SignCount,
                effectiveName);

            if (!ok || passkey is null)
            {
                return Error(StatusCodes.Status400BadRequest, addErrCode ?? "VALIDATION_ERROR", addErrMsg ?? "保存通行密钥失败。");
            }

            database.RecordSecurityEvent(user.Id, "passkey_added", deviceType, passkey.Name);
            notificationDispatcher?.DispatchSecurityChangeAlert(user, "passkey_added", passkey.Name);
            return Results.Json(new AuthRoutes.ApiResponse<PasskeyItemResponse>(
                true,
                "OK",
                "通行密钥已添加。",
                new PasskeyItemResponse(ToPasskeyDto(passkey))), CoreJsonContext.Default.ApiResponsePasskeyItemResponse);
        });

        sec.MapPatch("/passkeys/{id}", async (HttpContext context, string id, RenameItemRequest? request) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var (ok, errCode, errMsg, passkey) = database.RenamePasskey(user.Id, id, request?.Name);
            if (!ok || passkey is null)
            {
                var status = errCode == "NOT_FOUND" ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
                return Error(status, errCode ?? "VALIDATION_ERROR", errMsg ?? "重命名失败。");
            }

            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, "passkey_renamed", deviceType, passkey.Name);

            return Results.Json(new AuthRoutes.ApiResponse<PasskeyItemResponse>(
                true,
                "OK",
                "通行密钥名称已更新。",
                new PasskeyItemResponse(ToPasskeyDto(passkey))), CoreJsonContext.Default.ApiResponsePasskeyItemResponse);
        });

        sec.MapDelete("/passkeys/{id}", async (HttpContext context, string id) =>
        {
            var (user, _, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var deleted = database.DeletePasskey(user.Id, id);
            if (deleted is null)
            {
                return Error(StatusCodes.Status404NotFound, "NOT_FOUND", "通行密钥不存在。");
            }

            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, "passkey_removed", deviceType, deleted.Name);
            notificationDispatcher?.DispatchSecurityChangeAlert(user, "passkey_removed", deleted.Name);

            return Results.Json(new AuthRoutes.ApiResponse<PasskeyDeletedResponse>(
                true,
                "OK",
                "通行密钥已删除。",
                new PasskeyDeletedResponse(deleted.Id)), CoreJsonContext.Default.ApiResponsePasskeyDeletedResponse);
        });

        sec.MapGet("/devices", async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var (user, sid, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var sessions = database.GetActiveSessions(user.Id);
            return Results.Json(new AuthRoutes.ApiResponse<DevicesListResponse>(
                true,
                "OK",
                "获取成功。",
                new DevicesListResponse(sessions.Select(s => ToDeviceDto(s, s.Id == sid)).ToArray())), CoreJsonContext.Default.ApiResponseDevicesListResponse);
        });

        sec.MapPatch("/devices/{id}", async (HttpContext context, string id, RenameItemRequest? request) =>
        {
            var (user, sid, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var (ok, errCode, errMsg, session) = database.RenameSession(user.Id, id, request?.Name);
            if (!ok || session is null)
            {
                var status = errCode == "NOT_FOUND" ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
                return Error(status, errCode ?? "VALIDATION_ERROR", errMsg ?? "重命名设备失败。");
            }

            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, "device_renamed", deviceType, session.DeviceName);

            return Results.Json(new AuthRoutes.ApiResponse<DeviceItemResponse>(
                true,
                "OK",
                "设备名称已更新。",
                new DeviceItemResponse(ToDeviceDto(session, session.Id == sid))), CoreJsonContext.Default.ApiResponseDeviceItemResponse);
        });

        sec.MapDelete("/devices/{id}", async (HttpContext context, string id) =>
        {
            var (user, sid, error) = await AuthRoutes.ResolveAuthenticatedSessionAsync(context, database);
            if (user is null) return error!;

            var revoked = database.RevokeSession(user.Id, id);
            if (revoked is null)
            {
                return Error(StatusCodes.Status404NotFound, "NOT_FOUND", "设备会话不存在或已注销。");
            }

            var deviceType = DeviceDetectionHelper.DetectDeviceType(context.Request.Headers.UserAgent);
            database.RecordSecurityEvent(user.Id, "device_revoked", deviceType, revoked.DeviceName);

            var signedOutCurrent = string.Equals(revoked.Id, sid, StringComparison.Ordinal);
            if (signedOutCurrent)
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }

            return Results.Json(new AuthRoutes.ApiResponse<DeviceRevokedResponse>(
                true,
                "OK",
                "已移除该设备会话。",
                new DeviceRevokedResponse(revoked.Id, signedOutCurrent)), CoreJsonContext.Default.ApiResponseDeviceRevokedResponse);
        });
    }

    private static SecurityEventDto ToEventDto(SecurityEventRecord ev) => new(
        ev.Id,
        ev.EventType,
        ev.DeviceType,
        ev.Detail,
        ev.CreatedAt);

    private static PasskeyDto ToPasskeyDto(PasskeyRecord passkey) => new(
        passkey.Id,
        passkey.Name,
        passkey.CreatedAt,
        passkey.LastUsedAt);

    private static DeviceDto ToDeviceDto(SessionRecord session, bool isCurrent) => new(
        session.Id,
        session.DeviceType,
        session.DeviceName,
        session.CreatedAt,
        session.LastActiveAt,
        isCurrent);

    private static IResult Error(int statusCode, string code, string message) =>
        Results.Json(new ApiNullResponse(false, code, message, null), CoreJsonContext.Default.ApiNullResponse, statusCode: statusCode);
}
