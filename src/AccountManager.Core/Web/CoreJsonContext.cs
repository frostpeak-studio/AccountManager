using System.Text.Json;
using System.Text.Json.Serialization;
using AccountManager.Contracts;
using AccountManager.Core.Services;

namespace AccountManager.Core.Web;

public sealed record ApiNullResponse(bool Success, string Code, string Message, string? Data = null);

public sealed record AvailableResponse(bool Available);

public sealed record CooldownResponse(int RetryAfterSeconds);

public sealed record CooldownSentResponse(int CooldownSeconds);

public sealed record CooldownMaskedSentResponse(int CooldownSeconds, string MaskedEmail);

public sealed record CooldownMaskedErrorResponse(int RetryAfterSeconds, string MaskedEmail);

public sealed record VerifiedResponse(bool Verified);

public sealed record UserPayload(AuthRoutes.UserDto User);

public sealed record LoginDiscoverAccountDisplay(string DisplayName, string? Email);

public sealed record LoginDiscoverMethods(bool Passkey, bool Authenticator, bool Password, bool Email);

public sealed record PasskeyAllowCredential(string Type, string Id);

public sealed record PasskeyAssertionOptions(
    string Challenge,
    string RpId,
    int Timeout,
    string UserVerification,
    PasskeyAllowCredential[] AllowCredentials);

public sealed record LoginDiscoverResponse(
    string LoginToken,
    LoginDiscoverAccountDisplay AccountDisplay,
    LoginDiscoverMethods Methods,
    PasskeyAssertionOptions? PasskeyOptions);

public sealed record AuthorizedResponse(bool Authorized);

public sealed record PreferredLanguageResponse(string PreferredLanguage);

public sealed record StepUpVerifiedResponse(bool Verified, string StepUpToken, AuthRoutes.UserDto User);

public sealed record DeletedResponse(bool Deleted);

public sealed record TwoFactorTotpChallengeResponse(bool RequiresTwoFactor, string Method, string ChallengeToken);

public sealed record TwoFactorEmailChallengeResponse(
    bool RequiresTwoFactor,
    string Method,
    string ChallengeToken,
    string MaskedEmail,
    int CooldownSeconds);

public sealed record GroupedDeviceDto(
    string DeviceType,
    int Count,
    string[] DeviceNames,
    bool HasCurrent);

public sealed record SecurityEventDto(
    string Id,
    string EventType,
    string? DeviceType,
    string? Detail,
    DateTimeOffset CreatedAt);

public sealed record PasskeyDto(
    string Id,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt);

public sealed record DeviceDto(
    string Id,
    string DeviceType,
    string DeviceName,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastActiveAt,
    bool IsCurrent);

public sealed record SecurityOverviewResponse(
    bool TwoStepEnabled,
    DateTimeOffset? TwoStepEnabledAt,
    bool AuthenticatorEnabled,
    DateTimeOffset? AuthenticatorAddedAt,
    int PasskeysCount,
    int TotalSessionsCount,
    GroupedDeviceDto[] GroupedDevices,
    SecurityEventDto[] RecentEvents,
    int TotalEventsCount);

public sealed record SecurityActivityResponse(SecurityEventDto[] Events);

public sealed record TwoStepStatusResponse(bool TwoStepEnabled, DateTimeOffset? TwoStepEnabledAt);

public sealed record AuthenticatorSetupResponse(string ManualKey, string OtpauthUri, string QrSvg);

public sealed record AuthenticatorStatusResponse(bool AuthenticatorEnabled, DateTimeOffset? AuthenticatorAddedAt);

public sealed record PasskeysListResponse(PasskeyDto[] Passkeys);

public sealed record PasskeyRpDto(string Name, string Id);

public sealed record PasskeyUserDto(string Id, string Name, string DisplayName);

public sealed record PasskeyPubKeyCredParamDto(string Type, int Alg);

public sealed record PasskeyAuthenticatorSelectionDto(string ResidentKey, bool RequireResidentKey, string UserVerification);

public sealed record PasskeyRegisterOptionsResponse(
    string Challenge,
    PasskeyRpDto Rp,
    PasskeyUserDto User,
    PasskeyPubKeyCredParamDto[] PubKeyCredParams,
    int Timeout,
    string Attestation,
    PasskeyAllowCredential[] ExcludeCredentials,
    PasskeyAuthenticatorSelectionDto AuthenticatorSelection);

public sealed record PasskeyItemResponse(PasskeyDto Passkey);

public sealed record PasskeyDeletedResponse(string DeletedId);

public sealed record DevicesListResponse(DeviceDto[] Devices);

public sealed record DeviceItemResponse(DeviceDto Device);

public sealed record DeviceRevokedResponse(string RevokedId, bool SignedOutCurrent);

public sealed record OidcDiscoveryResponse(
    [property: JsonPropertyName("issuer")] string Issuer,
    [property: JsonPropertyName("authorization_endpoint")] string AuthorizationEndpoint,
    [property: JsonPropertyName("token_endpoint")] string TokenEndpoint,
    [property: JsonPropertyName("userinfo_endpoint")] string UserinfoEndpoint,
    [property: JsonPropertyName("revocation_endpoint")] string RevocationEndpoint,
    [property: JsonPropertyName("jwks_uri")] string JwksUri,
    [property: JsonPropertyName("response_types_supported")] string[] ResponseTypesSupported,
    [property: JsonPropertyName("grant_types_supported")] string[] GrantTypesSupported,
    [property: JsonPropertyName("subject_types_supported")] string[] SubjectTypesSupported,
    [property: JsonPropertyName("id_token_signing_alg_values_supported")] string[] IdTokenSigningAlgValuesSupported,
    [property: JsonPropertyName("scopes_supported")] string[] ScopesSupported,
    [property: JsonPropertyName("prompt_values_supported")] string[] PromptValuesSupported,
    [property: JsonPropertyName("acr_values_supported")] string[] AcrValuesSupported,
    [property: JsonPropertyName("token_endpoint_auth_methods_supported")] string[] TokenEndpointAuthMethodsSupported,
    [property: JsonPropertyName("code_challenge_methods_supported")] string[] CodeChallengeMethodsSupported,
    [property: JsonPropertyName("claims_supported")] string[] ClaimsSupported);

public sealed record OAuthClientInfoRedirectData(
    string ClientId,
    string DisplayName,
    string? IconUrl,
    string RedirectUri,
    string Action,
    string RedirectUrl);

public sealed record OAuthHintDto(
    string? Identifier,
    string DisplayName,
    string? Email,
    bool Locked);

public sealed record OAuthClientInfoData(
    string ClientId,
    string DisplayName,
    string? IconUrl,
    string RedirectUri,
    string Action,
    bool RequiresLogin,
    string? ReauthReason,
    bool ReauthMode,
    string? RequestedAcr,
    string? ReauthTicket,
    bool StrictUserLock,
    OAuthHintDto? Hint,
    long? AuthTime);

public sealed record OAuthRedirectUrlData(string RedirectUrl);

public sealed record OAuthRedirectErrorData(string RedirectUrl, string OidcError);

public sealed record OAuthTokenPayload(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string RefreshToken,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("user"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AuthRoutes.UserDto? User = null,
    [property: JsonPropertyName("id_token"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? IdToken = null);

public sealed record OidcUserInfoResponse(
    [property: JsonPropertyName("sub")] string Sub,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("preferred_username")] string? PreferredUsername,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("email_verified")] bool EmailVerified,
    [property: JsonPropertyName("given_name")] string? GivenName,
    [property: JsonPropertyName("middle_name")] string? MiddleName,
    [property: JsonPropertyName("family_name")] string? FamilyName,
    [property: JsonPropertyName("first_name")] string? FirstName,
    [property: JsonPropertyName("last_name")] string? LastName,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("birthdate")] string? Birthdate,
    [property: JsonPropertyName("birth_date")] string? BirthDateAlias,
    [property: JsonPropertyName("gender")] string? Gender,
    [property: JsonPropertyName("locale")] string Locale,
    [property: JsonPropertyName("preferred_language")] string PreferredLanguage,
    [property: JsonPropertyName("created_at")] DateTimeOffset CreatedAt);

public sealed record OAuthTokenErrorResponse(
    [property: JsonPropertyName("error")] string Error,
    [property: JsonPropertyName("error_description")] string ErrorDescription);

public sealed record ServerNotificationTogglesDto(
    bool Login,
    bool Logout,
    [property: JsonPropertyName("oauthAuthorize")] bool OAuthAuthorize,
    bool SecurityChange);

public sealed record AccountNotificationsResponse(
    ServerNotificationTogglesDto ServerEnabled,
    UserNotificationPreferences Preferences);

public sealed record UpdateNotificationsRequest(
    bool? Login,
    bool? Logout,
    [property: JsonPropertyName("oauthAuthorize")] bool? OAuthAuthorize,
    bool? SecurityChange);

public sealed record PublicPolicyResponse(
    string Language,
    string Markdown);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]

[JsonSerializable(typeof(AuthRoutes.SendRegisterCodeRequest))]
[JsonSerializable(typeof(AuthRoutes.VerifyRegisterCodeRequest))]
[JsonSerializable(typeof(AuthRoutes.RegisterApiRequest))]
[JsonSerializable(typeof(AuthRoutes.LoginDiscoverRequest))]
[JsonSerializable(typeof(AuthRoutes.LoginApiRequest))]
[JsonSerializable(typeof(AuthRoutes.LoginAuthenticatorRequest))]
[JsonSerializable(typeof(AuthRoutes.LoginEmailCodeSendRequest))]
[JsonSerializable(typeof(AuthRoutes.LoginEmailCodeVerifyRequest))]
[JsonSerializable(typeof(AuthRoutes.UpdateLanguageRequest))]
[JsonSerializable(typeof(AuthRoutes.UpdateNameRequest))]
[JsonSerializable(typeof(AuthRoutes.UpdateUsernameRequest))]
[JsonSerializable(typeof(AuthRoutes.UpdateGenderRequest))]
[JsonSerializable(typeof(AuthRoutes.UpdateBirthDateRequest))]
[JsonSerializable(typeof(AuthRoutes.SendEmailChangeCodeRequest))]
[JsonSerializable(typeof(AuthRoutes.UpdateEmailRequest))]
[JsonSerializable(typeof(AuthRoutes.ChangePasswordRequest))]
[JsonSerializable(typeof(AuthRoutes.DeleteAccountRequest))]
[JsonSerializable(typeof(AuthRoutes.VerifyLogin2FaRequest))]
[JsonSerializable(typeof(AuthRoutes.ResendLogin2FaRequest))]
[JsonSerializable(typeof(AuthRoutes.PasskeyLoginOptionsRequest))]
[JsonSerializable(typeof(AuthRoutes.VerifyPasskeyLoginRequest))]
[JsonSerializable(typeof(AuthRoutes.AuthorizeLoginRequest))]
[JsonSerializable(typeof(SecurityRoutes.SetTwoStepRequest))]
[JsonSerializable(typeof(SecurityRoutes.VerifyAuthenticatorSetupRequest))]
[JsonSerializable(typeof(SecurityRoutes.VerifyPasskeyRegisterRequest))]
[JsonSerializable(typeof(SecurityRoutes.RenameItemRequest))]
[JsonSerializable(typeof(OAuthRoutes.OAuthApproveRequest))]
[JsonSerializable(typeof(OAuthRoutes.OAuthDenyRequest))]

[JsonSerializable(typeof(ApiNullResponse))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AvailableResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<CooldownResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<CooldownSentResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<CooldownMaskedSentResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<CooldownMaskedErrorResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<VerifiedResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<UserPayload>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<LoginDiscoverResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PasskeyAssertionOptions>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AuthorizedResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PreferredLanguageResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<StepUpVerifiedResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<DeletedResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<TwoFactorTotpChallengeResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<TwoFactorEmailChallengeResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<SecurityOverviewResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<SecurityActivityResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<TwoStepStatusResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AuthenticatorSetupResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AuthenticatorStatusResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PasskeysListResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PasskeyRegisterOptionsResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PasskeyItemResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PasskeyDeletedResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<DevicesListResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<DeviceItemResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<DeviceRevokedResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<OAuthClientInfoRedirectData>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<OAuthClientInfoData>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<OAuthRedirectUrlData>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<OAuthRedirectErrorData>))]
[JsonSerializable(typeof(OidcDiscoveryResponse))]
[JsonSerializable(typeof(OidcKeyService.JwksResponse))]
[JsonSerializable(typeof(OAuthTokenPayload))]
[JsonSerializable(typeof(OidcUserInfoResponse))]
[JsonSerializable(typeof(OAuthTokenErrorResponse))]
[JsonSerializable(typeof(UpdateNotificationsRequest))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AccountNotificationsResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PublicPolicyResponse>))]

[JsonSerializable(typeof(AdminRoutes.AdminLoginRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminSetupInitRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminLanguageRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminStyleUpdateRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminSmtpUpdateRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminSmtpTestRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminOAuthAppRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminMoveOAuthAppRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminCreateUserRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminUpdateUserRequest))]
[JsonSerializable(typeof(AdminRoutes.AdminNetworkConfigDto))]
[JsonSerializable(typeof(EmailNotificationsConfig))]
[JsonSerializable(typeof(EmailThemeConfig))]
[JsonSerializable(typeof(ThemeConfig))]
[JsonSerializable(typeof(PolicyDocsDto))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminSetupStatusResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminStatusResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminStyleResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminFaviconStatusResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminEmailConfigResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<PolicyDocsDto>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminOAuthEndpointsResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminOAuthAppsListResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminOAuthAppItemResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminGeneratedCredentialsResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminUsersListResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminUserItemResponse>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminNetworkConfigDto>))]
[JsonSerializable(typeof(AuthRoutes.ApiResponse<AdminRoutes.AdminNetworkSaveResponse>))]
public sealed partial class CoreJsonContext : JsonSerializerContext;
