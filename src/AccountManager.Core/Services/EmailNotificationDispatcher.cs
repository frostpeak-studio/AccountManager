using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed class EmailNotificationDispatcher
{
    private readonly AccountDatabase _database;
    private readonly SmtpEmailService _emailService;
    private readonly Func<ServerConfig> _getServerConfig;

    public EmailNotificationDispatcher(
        AccountDatabase database,
        SmtpEmailService emailService,
        Func<ServerConfig> getServerConfig)
    {
        _database = database;
        _emailService = emailService;
        _getServerConfig = getServerConfig;
    }

    public EmailNotificationsConfig CurrentNotifications => _getServerConfig().EmailNotifications;

    public void DispatchRegisterSuccess(UserRecord user)
    {
        var cfg = _getServerConfig();
        var notifications = cfg.EmailNotifications;
        if (!cfg.Smtp.IsConfigured ||
            !notifications.RegisterEnabled ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        var actionUrl = notifications.BuildActionUrl(notifications.RegisterPath);
        var accountLabel = user.PrimaryAccount;
        var toEmail = user.Email;
        var language = user.PreferredLanguage;

        DispatchBackground(ct => _emailService.SendRegisterSuccessAlertAsync(
            cfg.Smtp,
            toEmail,
            accountLabel,
            actionUrl,
            language,
            ct));
    }

    public void DispatchLoginAlert(UserRecord user, string deviceType)
    {
        var cfg = _getServerConfig();
        var notifications = cfg.EmailNotifications;
        if (!cfg.Smtp.IsConfigured ||
            !notifications.LoginEnabled ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        if (!_database.GetUserNotificationPreferences(user.Id).Login)
        {
            return;
        }

        var actionUrl = notifications.BuildActionUrl(notifications.LoginPath);
        var toEmail = user.Email;
        var language = user.PreferredLanguage;

        DispatchBackground(ct => _emailService.SendNewDeviceLoginAlertAsync(
            cfg.Smtp,
            toEmail,
            deviceType,
            actionUrl,
            language,
            ct));
    }

    public void DispatchLogoutAlert(UserRecord user, string deviceType)
    {
        var cfg = _getServerConfig();
        var notifications = cfg.EmailNotifications;
        if (!cfg.Smtp.IsConfigured ||
            !notifications.LogoutEnabled ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        if (!_database.GetUserNotificationPreferences(user.Id).Logout)
        {
            return;
        }

        var actionUrl = notifications.BuildActionUrl(notifications.LogoutPath);
        var toEmail = user.Email;
        var language = user.PreferredLanguage;

        DispatchBackground(ct => _emailService.SendLogoutAlertAsync(
            cfg.Smtp,
            toEmail,
            deviceType,
            actionUrl,
            language,
            ct));
    }

    public void DispatchOAuthAuthorizeAlert(UserRecord user, string appDisplayName)
    {
        var cfg = _getServerConfig();
        var notifications = cfg.EmailNotifications;
        if (!cfg.Smtp.IsConfigured ||
            !notifications.OAuthAuthorizeEnabled ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        if (!_database.GetUserNotificationPreferences(user.Id).OAuthAuthorize)
        {
            return;
        }

        var actionUrl = notifications.BuildActionUrl(notifications.OAuthAuthorizePath);
        var toEmail = user.Email;
        var language = user.PreferredLanguage;

        DispatchBackground(ct => _emailService.SendOAuthAuthorizeAlertAsync(
            cfg.Smtp,
            toEmail,
            appDisplayName,
            actionUrl,
            language,
            ct));
    }

    public void DispatchSecurityChangeAlert(UserRecord user, string eventType, string? detail = null)
    {
        var cfg = _getServerConfig();
        var notifications = cfg.EmailNotifications;
        if (!cfg.Smtp.IsConfigured ||
            !notifications.SecurityChangeEnabled ||
            string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        if (!_database.GetUserNotificationPreferences(user.Id).SecurityChange)
        {
            return;
        }

        var actionUrl = notifications.BuildActionUrl(notifications.SecurityChangePath);
        var toEmail = user.Email;
        var language = user.PreferredLanguage;

        DispatchBackground(ct => _emailService.SendSecurityChangeAlertAsync(
            cfg.Smtp,
            toEmail,
            eventType,
            detail,
            actionUrl,
            language,
            ct));
    }

    private static void DispatchBackground(Func<CancellationToken, Task> sendAsync)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                await sendAsync(cts.Token).ConfigureAwait(false);
            }
            catch
            {

            }
        });
    }
}
