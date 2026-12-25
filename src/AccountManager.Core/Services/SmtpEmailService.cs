using System.Net;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed class SmtpEmailService
{
    private readonly Func<EmailThemeConfig> _getEmailTheme;
    private readonly Func<string> _getBrandName;

    public SmtpEmailService(
        Func<EmailThemeConfig>? getEmailTheme = null,
        Func<string>? getBrandName = null)
    {
        _getEmailTheme = getEmailTheme ?? (() => new EmailThemeConfig());
        _getBrandName = getBrandName ?? (() => KernelConstants.DefaultBrandName);
    }

    private string ResolveBrandName()
    {
        var raw = _getBrandName()?.Trim();
        return string.IsNullOrWhiteSpace(raw) ? KernelConstants.DefaultBrandName : raw;
    }

    private static string ApplyBrand(string value, string brandName)
    {
        if (string.IsNullOrEmpty(value) ||
            string.Equals(brandName, KernelConstants.DefaultBrandName, StringComparison.Ordinal))
        {
            return value;
        }

        return value.Replace(KernelConstants.DefaultBrandName, brandName, StringComparison.Ordinal);
    }

    public async Task SendVerificationCodeAsync(
        SmtpConfig smtp,
        string toEmail,
        string code,
        string? language,
        CancellationToken cancellationToken = default)
    {
        var lang = LocalizationService.NormalizeLanguage(language);
        var subject = LocalizationService.T(lang, "MailVerifySubject");
        var htmlBody = BuildVerificationHtml(code, lang, _getEmailTheme(), ResolveBrandName());
        var textBody = LocalizationService.Format(lang, "MailVerifyText", code);

        await SendEmailAsync(smtp, toEmail, subject, htmlBody, textBody, cancellationToken);
    }

    public async Task SendTestEmailAsync(
        SmtpConfig smtp,
        string toEmail,
        CancellationToken cancellationToken = default)
    {
        var lang = LocalizationService.CurrentLanguage;
        var htmlBody = BuildVerificationHtml("123456", lang, _getEmailTheme(), ResolveBrandName());
        var textBody = LocalizationService.T(lang, "MailTestText");
        await SendEmailAsync(smtp, toEmail, LocalizationService.T(lang, "MailTestSubject"), htmlBody, textBody, cancellationToken);
    }

    public async Task SendRegisterSuccessAlertAsync(
        SmtpConfig smtp,
        string toEmail,
        string accountLabel,
        string? actionUrl,
        string? language,
        CancellationToken cancellationToken = default)
    {
        var lang = LocalizationService.NormalizeLanguage(language);
        _ = accountLabel;

        var subject = LocalizationService.T(lang, "MailRegisterSubject");
        var heading = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailRegisterHeading"));
        var summaryHtml = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailRegisterBodyHtml"));
        var buttonText = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailRegisterButton"));

        var htmlBody = BuildAlertHtml(_getEmailTheme(), ResolveBrandName(), heading, badgeText: null, summaryHtml, encodedAdvice: null, buttonText, actionUrl);
        var textBody = !string.IsNullOrWhiteSpace(actionUrl)
            ? LocalizationService.Format(lang, "MailRegisterText", actionUrl)
            : LocalizationService.T(lang, "MailRegisterTextNoLink");

        await SendEmailAsync(smtp, toEmail, subject, htmlBody, textBody, cancellationToken);
    }

    public async Task SendNewDeviceLoginAlertAsync(
        SmtpConfig smtp,
        string toEmail,
        string deviceType,
        string? securityUrl,
        string? language,
        CancellationToken cancellationToken = default)
    {
        var lang = LocalizationService.NormalizeLanguage(language);
        var deviceLabel = NormalizeDeviceLabel(lang, deviceType);

        var subject = LocalizationService.T(lang, "MailNewDeviceSubject");
        var heading = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailNewDeviceHeading"));
        var summaryHtml = string.Format(LocalizationService.T(lang, "MailNewDeviceSummaryHtml"), WebUtility.HtmlEncode(deviceLabel));
        var advice = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailNewDeviceAdvice"));
        var buttonText = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailNewDeviceButton"));

        var htmlBody = BuildAlertHtml(_getEmailTheme(), ResolveBrandName(), heading, deviceLabel, summaryHtml, advice, buttonText, securityUrl);
        var textBody = !string.IsNullOrWhiteSpace(securityUrl)
            ? LocalizationService.Format(lang, "MailNewDeviceText", deviceLabel, securityUrl)
            : LocalizationService.Format(lang, "MailNewDeviceTextNoLink", deviceLabel);

        await SendEmailAsync(smtp, toEmail, subject, htmlBody, textBody, cancellationToken);
    }

    public async Task SendLogoutAlertAsync(
        SmtpConfig smtp,
        string toEmail,
        string deviceType,
        string? actionUrl,
        string? language,
        CancellationToken cancellationToken = default)
    {
        var lang = LocalizationService.NormalizeLanguage(language);
        var deviceLabel = NormalizeDeviceLabel(lang, deviceType);

        var subject = LocalizationService.T(lang, "MailLogoutSubject");
        var heading = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailLogoutHeading"));
        var summaryHtml = string.Format(LocalizationService.T(lang, "MailLogoutBodyHtml"), WebUtility.HtmlEncode(deviceLabel));
        var advice = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailLogoutAdvice"));
        var buttonText = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailLogoutButton"));

        var htmlBody = BuildAlertHtml(_getEmailTheme(), ResolveBrandName(), heading, deviceLabel, summaryHtml, advice, buttonText, actionUrl);
        var textBody = !string.IsNullOrWhiteSpace(actionUrl)
            ? LocalizationService.Format(lang, "MailLogoutText", deviceLabel, actionUrl)
            : LocalizationService.Format(lang, "MailLogoutTextNoLink", deviceLabel);

        await SendEmailAsync(smtp, toEmail, subject, htmlBody, textBody, cancellationToken);
    }

    public async Task SendOAuthAuthorizeAlertAsync(
        SmtpConfig smtp,
        string toEmail,
        string appDisplayName,
        string? actionUrl,
        string? language,
        CancellationToken cancellationToken = default)
    {
        var lang = LocalizationService.NormalizeLanguage(language);
        var appName = string.IsNullOrWhiteSpace(appDisplayName) ? "Third-party App" : appDisplayName.Trim();

        var subject = LocalizationService.T(lang, "MailOAuthSubject");
        var heading = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailOAuthHeading"));
        var summaryHtml = string.Format(LocalizationService.T(lang, "MailOAuthBodyHtml"), WebUtility.HtmlEncode(appName));
        var advice = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailOAuthAdvice"));
        var buttonText = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailOAuthButton"));

        var htmlBody = BuildAlertHtml(_getEmailTheme(), ResolveBrandName(), heading, appName, summaryHtml, advice, buttonText, actionUrl);
        var textBody = !string.IsNullOrWhiteSpace(actionUrl)
            ? LocalizationService.Format(lang, "MailOAuthText", appName, actionUrl)
            : LocalizationService.Format(lang, "MailOAuthTextNoLink", appName);

        await SendEmailAsync(smtp, toEmail, subject, htmlBody, textBody, cancellationToken);
    }

    public async Task SendSecurityChangeAlertAsync(
        SmtpConfig smtp,
        string toEmail,
        string eventType,
        string? detail,
        string? actionUrl,
        string? language,
        CancellationToken cancellationToken = default)
    {
        var lang = LocalizationService.NormalizeLanguage(language);
        var changeLabel = FormatSecurityChangeLabel(lang, eventType, detail);

        var subject = LocalizationService.T(lang, "MailSecChangeSubject");
        var heading = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailSecChangeHeading"));
        var summaryHtml = string.Format(LocalizationService.T(lang, "MailSecChangeBodyHtml"), WebUtility.HtmlEncode(changeLabel));
        var advice = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailSecChangeAdvice"));
        var buttonText = WebUtility.HtmlEncode(LocalizationService.T(lang, "MailSecChangeButton"));

        var htmlBody = BuildAlertHtml(_getEmailTheme(), ResolveBrandName(), heading, badgeText: null, summaryHtml, advice, buttonText, actionUrl);
        var textBody = !string.IsNullOrWhiteSpace(actionUrl)
            ? LocalizationService.Format(lang, "MailSecChangeText", changeLabel, actionUrl)
            : LocalizationService.Format(lang, "MailSecChangeTextNoLink", changeLabel);

        await SendEmailAsync(smtp, toEmail, subject, htmlBody, textBody, cancellationToken);
    }

    private static string NormalizeDeviceLabel(string lang, string? deviceType) =>
        string.IsNullOrWhiteSpace(deviceType) || string.Equals(deviceType, "Unknown", StringComparison.OrdinalIgnoreCase)
            ? LocalizationService.T(lang, "MailUnknownDevice")
            : deviceType.Trim();

    private static string FormatSecurityChangeLabel(string lang, string eventType, string? detail) =>
        eventType switch
        {
            "password_changed" => LocalizationService.T(lang, "MailSecEventPassword"),
            "email_changed" => LocalizationService.T(lang, "MailSecEventEmail"),
            "two_step_enabled" => LocalizationService.T(lang, "MailSecEventTwoStepOn"),
            "two_step_disabled" => LocalizationService.T(lang, "MailSecEventTwoStepOff"),
            "authenticator_added" => LocalizationService.T(lang, "MailSecEventAuthAdded"),
            "authenticator_removed" => LocalizationService.T(lang, "MailSecEventAuthRemoved"),
            "passkey_added" => LocalizationService.Format(lang, "MailSecEventPasskeyAdded", string.IsNullOrWhiteSpace(detail) ? "Passkey" : detail),
            "passkey_removed" => LocalizationService.Format(lang, "MailSecEventPasskeyRemoved", string.IsNullOrWhiteSpace(detail) ? "Passkey" : detail),
            _ => eventType
        };

    private async Task SendEmailAsync(
        SmtpConfig smtp,
        string toEmail,
        string subject,
        string htmlBody,
        string textBody,
        CancellationToken cancellationToken)
    {
        if (!smtp.IsConfigured)
        {
            throw new InvalidOperationException("发件服务器尚未配置。");
        }

        var brandName = ResolveBrandName();
        var message = new MimeMessage();
        var fromName = string.IsNullOrWhiteSpace(smtp.FromName) ? SmtpConfig.DefaultFromName : smtp.FromName.Trim();
        message.From.Add(new MailboxAddress(fromName, smtp.FromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = ApplyBrand(subject, brandName);

        var builder = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = ApplyBrand(textBody, brandName)
        };
        message.Body = builder.ToMessageBody();

        var socketOption = smtp.SecurityMode switch
        {
            "ssl" => SecureSocketOptions.SslOnConnect,
            "starttls" => SecureSocketOptions.StartTls,
            "none" => SecureSocketOptions.None,
            _ => SecureSocketOptions.Auto
        };

        using var client = new SmtpClient();
        client.Timeout = 15_000;
        await client.ConnectAsync(smtp.Host, smtp.Port, socketOption, cancellationToken);

        var authUser = string.IsNullOrWhiteSpace(smtp.Username) ? smtp.FromEmail : smtp.Username;
        if (!string.IsNullOrEmpty(smtp.Password))
        {
            await client.AuthenticateAsync(authUser, smtp.Password, cancellationToken);
        }

        await client.SendAsync(FormatOptions.Default, new MailKit.SendRequest(message), cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    private static string BuildVerificationHtml(string code, string lang, EmailThemeConfig rawTheme, string brandName)
    {
        var theme = ServerConfigValidator.NormalizeEmailThemeOrDefault(rawTheme);
        var outerBg = WebUtility.HtmlEncode(theme.OuterBgColor);
        var cardBg = WebUtility.HtmlEncode(theme.CardBgColor);
        var border = WebUtility.HtmlEncode(theme.BorderColor);
        var text = WebUtility.HtmlEncode(theme.TextColor);
        var secondaryText = WebUtility.HtmlEncode(theme.SecondaryTextColor);
        var footerText = WebUtility.HtmlEncode(theme.FooterTextColor);
        var accent = WebUtility.HtmlEncode(theme.AccentColor);
        var onAccent = WebUtility.HtmlEncode(theme.OnAccentColor);

        var encodedBrandTitle = WebUtility.HtmlEncode($"{brandName} Account");
        var encodedCode = WebUtility.HtmlEncode(code);
        var promptText = WebUtility.HtmlEncode(ApplyBrand(LocalizationService.T(lang, "MailVerifyPrompt"), brandName));
        var expiryText = WebUtility.HtmlEncode(ApplyBrand(LocalizationService.T(lang, "MailVerifyExpiry"), brandName));

        return $$"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset="UTF-8">
              <meta name="viewport" content="width=device-width, initial-scale=1.0">
            </head>
            <body style="margin:0;padding:32px 16px;background-color:{{outerBg}};font-family:system-ui,-apple-system,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:{{text}};">
              <table role="presentation" cellpadding="0" cellspacing="0" width="100%" style="max-width:540px;margin:0 auto;background-color:{{cardBg}};border:2px solid {{border}};">
                <tr>
                  <td style="padding:18px 24px;border-bottom:2px solid {{border}};text-align:right;">
                    <span style="font-size:15px;font-weight:700;letter-spacing:0.6px;color:{{text}};">{{encodedBrandTitle}}</span>
                  </td>
                </tr>
                <tr>
                  <td style="padding:40px 24px 36px;text-align:center;">
                    <p style="margin:0 0 24px;font-size:16px;font-weight:600;color:{{text}};">{{promptText}}</p>
                    <div style="display:inline-block;padding:16px 32px;border:2px solid {{accent}};background-color:{{onAccent}};font-family:Consolas,'Courier New',monospace;font-size:32px;font-weight:700;letter-spacing:8px;color:{{accent}};">
                      {{encodedCode}}
                    </div>
                    <p style="margin:24px 0 0;font-size:13px;line-height:1.6;color:{{secondaryText}};">{{expiryText}}</p>
                  </td>
                </tr>
                <tr>
                  <td style="padding:16px 24px;border-top:2px solid {{border}};text-align:center;font-size:12px;color:{{footerText}};">
                    &copy; {{encodedBrandTitle}}
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }

    private static string BuildAlertHtml(
        EmailThemeConfig rawTheme,
        string brandName,
        string encodedHeading,
        string? badgeText,
        string summaryHtml,
        string? encodedAdvice,
        string encodedButtonText,
        string? rawActionUrl)
    {
        var theme = ServerConfigValidator.NormalizeEmailThemeOrDefault(rawTheme);
        var outerBg = WebUtility.HtmlEncode(theme.OuterBgColor);
        var cardBg = WebUtility.HtmlEncode(theme.CardBgColor);
        var border = WebUtility.HtmlEncode(theme.BorderColor);
        var text = WebUtility.HtmlEncode(theme.TextColor);
        var secondaryText = WebUtility.HtmlEncode(theme.SecondaryTextColor);
        var footerText = WebUtility.HtmlEncode(theme.FooterTextColor);
        var accent = WebUtility.HtmlEncode(theme.AccentColor);
        var onAccent = WebUtility.HtmlEncode(theme.OnAccentColor);

        var encodedBrandTitle = WebUtility.HtmlEncode($"{brandName} Account");
        var encodedBrand = WebUtility.HtmlEncode(brandName);
        var brandedHeading = ApplyBrand(encodedHeading, encodedBrand);
        var brandedSummaryHtml = ApplyBrand(summaryHtml, encodedBrand);
        var brandedAdvice = encodedAdvice is null ? null : ApplyBrand(encodedAdvice, encodedBrand);
        var brandedButtonText = ApplyBrand(encodedButtonText, encodedBrand);

        var badgeBlock = string.IsNullOrWhiteSpace(badgeText)
            ? string.Empty
            : $$"""
                    <div style="display:inline-block;padding:8px 14px;border:2px solid {{accent}};background-color:{{onAccent}};font-size:14px;font-weight:600;color:{{accent}};margin:0 0 18px;">
                      {{WebUtility.HtmlEncode(badgeText)}}
                    </div>
            """;

        var adviceBottomMargin = string.IsNullOrWhiteSpace(rawActionUrl) ? "0" : "26px";
        var hasAdvice = !string.IsNullOrWhiteSpace(brandedAdvice);
        var summaryBottomMargin = hasAdvice ? "12px" : adviceBottomMargin;
        var adviceBlock = hasAdvice
            ? $"\n        <p style=\"margin:0 0 {adviceBottomMargin};font-size:13.5px;line-height:1.65;color:{secondaryText};\">{brandedAdvice}</p>"
            : string.Empty;
        var actionBlock = string.Empty;
        if (!string.IsNullOrWhiteSpace(rawActionUrl))
        {
            var encodedUrl = WebUtility.HtmlEncode(rawActionUrl.Trim());
            actionBlock = $$"""
                    <div style="text-align:center;margin:0 0 20px;">
                      <a href="{{encodedUrl}}" style="display:inline-block;padding:13px 26px;background-color:{{accent}};color:{{onAccent}};text-decoration:none;font-size:14px;font-weight:600;letter-spacing:0.5px;">
                        {{brandedButtonText}}
                      </a>
                    </div>
                    <p style="margin:0;font-size:12px;line-height:1.6;color:{{footerText}};word-break:break-all;text-align:center;">
                      {{encodedUrl}}
                    </p>
            """;
        }

        return $$"""
            <!DOCTYPE html>
            <html>
            <head>
              <meta charset="UTF-8">
              <meta name="viewport" content="width=device-width, initial-scale=1.0">
            </head>
            <body style="margin:0;padding:32px 16px;background-color:{{outerBg}};font-family:system-ui,-apple-system,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:{{text}};">
              <table role="presentation" cellpadding="0" cellspacing="0" width="100%" style="max-width:540px;margin:0 auto;background-color:{{cardBg}};border:2px solid {{border}};">
                <tr>
                  <td style="padding:18px 24px;border-bottom:2px solid {{border}};text-align:right;">
                    <span style="font-size:15px;font-weight:700;letter-spacing:0.6px;color:{{text}};">{{encodedBrandTitle}}</span>
                  </td>
                </tr>
                <tr>
                  <td style="padding:36px 28px 34px;text-align:left;">
                    <h1 style="margin:0 0 16px;font-size:22px;line-height:1.35;font-weight:600;color:{{text}};">{{brandedHeading}}</h1>
            {{badgeBlock}}
                    <p style="margin:0 0 {{summaryBottomMargin}};font-size:15px;line-height:1.65;color:{{text}};">{{brandedSummaryHtml}}</p>{{adviceBlock}}
            {{actionBlock}}
                  </td>
                </tr>
                <tr>
                  <td style="padding:16px 24px;border-top:2px solid {{border}};text-align:center;font-size:12px;color:{{footerText}};">
                    &copy; {{encodedBrandTitle}}
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }
}
