using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using AccountManager.Contracts;
using AccountManager.Core.Web;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AccountManager.Core.Services;

public sealed class KernelHost : IAsyncDisposable
{
    private const string AuthCookieName = "FrostPeak.Account.Auth";

    private readonly string[] _webArgs;
    private readonly ServerConfigStore _configStore;
    private readonly AccountDatabase _database;
    private readonly EmailVerificationService _verificationService = new();
    private readonly SmtpEmailService _emailService;
    private readonly EmailNotificationDispatcher _notificationDispatcher;
    private readonly CustomFaviconService _faviconService;
    private readonly PolicyDocumentStore _policyStore;
    private readonly WebAuthnService _webAuthnService = new();
    private readonly SecurityChallengeService _securityChallengeService = new();
    private readonly OAuthService _oauthService = new();
    private readonly OidcKeyService _oidcKeys;
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private readonly TaskCompletionSource _shutdownRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private WebApplication? _webApp;
    private WebApplication? _adminWebApp;
    private ServerConfig _currentConfig;
    private string? _startupWarning;
    private long _accountsVersion = 1;
    private long _oauthAppsVersion = 1;
    private volatile bool _acceptingRequests = true;
    private int _activeRequests;
    private TaskCompletionSource _drainComplete = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public KernelHost(string[] webArgs, ServerConfigStore configStore)
    {
        _webArgs = webArgs;
        _configStore = configStore;

        var dataDir = ServerConfigStore.ResolveDataDirectory();
        Directory.CreateDirectory(dataDir);

        _database = new AccountDatabase(Path.Combine(dataDir, "account.db"));
        _database.AccountsChanged += () => Interlocked.Increment(ref _accountsVersion);
        _database.OAuthAppsChanged += () => Interlocked.Increment(ref _oauthAppsVersion);

        _oidcKeys = new OidcKeyService(Path.Combine(dataDir, "oidc-signing-key.json"));
        _faviconService = new CustomFaviconService(dataDir);
        _policyStore = new PolicyDocumentStore(dataDir);
        _currentConfig = _configStore.LoadOrCreateDefault();
        _emailService = new SmtpEmailService(() => _currentConfig.EmailTheme, () => _currentConfig.BrandName);
        _notificationDispatcher = new EmailNotificationDispatcher(_database, _emailService, () => _currentConfig);
        LocalizationService.CurrentLanguage = _currentConfig.Language;
    }

    public ServerConfig CurrentConfig => _currentConfig;

    public AccountDatabase Database => _database;

    public SmtpEmailService EmailService => _emailService;

    public CustomFaviconService FaviconService => _faviconService;

    public PolicyDocumentStore PolicyStore => _policyStore;

    public OAuthService OAuthService => _oauthService;

    public Task WaitForShutdownAsync() => _shutdownRequested.Task;

    public void RequestShutdown()
    {
        _acceptingRequests = false;
        _shutdownRequested.TrySetResult();
    }

    public KernelStatusDto GetStatus() => new(
        KernelConstants.NormalizeDirectory(AppContext.BaseDirectory),
        Environment.ProcessId,
        _currentConfig,
        _startupWarning,
        Volatile.Read(ref _accountsVersion),
        Volatile.Read(ref _oauthAppsVersion),
        _faviconService.HasCustomFavicon);

    public KernelVersionsDto GetVersions() => new(
        Volatile.Read(ref _accountsVersion),
        Volatile.Read(ref _oauthAppsVersion));

    public async Task InitializeAsync()
    {
        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            _startupWarning = null;
            try
            {
                _webApp = await StartWebServerAsync(_currentConfig).ConfigureAwait(false);
            }
            catch (Exception webEx) when (IsWildcardListenIp(_currentConfig.ListenIp) && IsSocketAccessOrPortError(webEx))
            {
                var fallbackConfig = _currentConfig with { ListenIp = "127.0.0.1" };
                try
                {
                    _webApp = await StartWebServerAsync(fallbackConfig).ConfigureAwait(false);
                    _currentConfig = fallbackConfig;
                    _startupWarning = LocalizationService.Format("AppFallbackWarning", _currentConfig.ListenUrl);
                }
                catch (Exception fallbackEx)
                {
                    _startupWarning = LocalizationService.Format("AppListenFailWarning", fallbackEx.Message);
                }
            }
            catch (Exception webEx)
            {
                _startupWarning = LocalizationService.Format("AppListenFailWarning", webEx.Message);
            }

            if (_currentConfig.EnableAdminPanel)
            {
                try
                {
                    _adminWebApp = await StartAdminWebServerAsync(_currentConfig).ConfigureAwait(false);
                }
                catch (Exception adminEx) when (_currentConfig.AllowAdminPanelPublicAccess && IsSocketAccessOrPortError(adminEx))
                {
                    var fallbackAdminConfig = _currentConfig with { AllowAdminPanelPublicAccess = false };
                    try
                    {
                        _adminWebApp = await StartAdminWebServerAsync(fallbackAdminConfig).ConfigureAwait(false);
                        _currentConfig = fallbackAdminConfig;
                        var warn = LocalizationService.Format("AppFallbackWarning", _currentConfig.AdminListenUrl);
                        _startupWarning = string.IsNullOrEmpty(_startupWarning) ? warn : $"{_startupWarning}\n{warn}";
                    }
                    catch (Exception fallbackAdminEx)
                    {
                        var warn = LocalizationService.Format("AppListenFailWarning", fallbackAdminEx.Message);
                        _startupWarning = string.IsNullOrEmpty(_startupWarning) ? warn : $"{_startupWarning}\n{warn}";
                    }
                }
                catch (Exception adminEx)
                {
                    var warn = LocalizationService.Format("AppListenFailWarning", adminEx.Message);
                    _startupWarning = string.IsNullOrEmpty(_startupWarning) ? warn : $"{_startupWarning}\n{warn}";
                }
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task<(bool Success, string? ErrorMessage)> ApplyConfigAsync(ServerConfig requestedConfig)
    {
        if (!ServerConfigValidator.TryValidate(
                requestedConfig.ListenIp,
                requestedConfig.ListenPort.ToString(CultureInfo.InvariantCulture),
                requestedConfig.Smtp,
                out var newConfig,
                out var validationError,
                requestedConfig.PublicBaseUrl,
                requestedConfig.Theme,
                requestedConfig.Language,
                requestedConfig.AutoStartDesktop,
                requestedConfig.EmailTheme,
                requestedConfig.EmailNotifications,
                requestedConfig.BrandName,
                requestedConfig.EnableAdminPanel,
                requestedConfig.AllowAdminPanelPublicAccess,
                requestedConfig.AdminPanelPort.ToString(CultureInfo.InvariantCulture)) ||
            newConfig is null)
        {
            return (false, validationError);
        }

        await _lifecycleGate.WaitAsync().ConfigureAwait(false);
        try
        {
            LocalizationService.CurrentLanguage = LocalizationService.NormalizeLanguage(newConfig.Language);

            var visitorEndpointChanged = _webApp is null ||
                                         !string.Equals(_currentConfig.ListenIp, newConfig.ListenIp, StringComparison.OrdinalIgnoreCase) ||
                                         _currentConfig.ListenPort != newConfig.ListenPort;

            var adminEndpointChanged = _currentConfig.EnableAdminPanel != newConfig.EnableAdminPanel ||
                                       _currentConfig.AllowAdminPanelPublicAccess != newConfig.AllowAdminPanelPublicAccess ||
                                       _currentConfig.AdminPanelPort != newConfig.AdminPanelPort ||
                                       (newConfig.EnableAdminPanel && _adminWebApp is null) ||
                                       (!newConfig.EnableAdminPanel && _adminWebApp is not null);

            if (!visitorEndpointChanged && !adminEndpointChanged)
            {
                _configStore.Save(newConfig);
                _currentConfig = newConfig;
                _startupWarning = null;
                return (true, null);
            }

            var oldConfig = _currentConfig;

            if (visitorEndpointChanged)
            {
                var oldWebApp = _webApp;
                _webApp = null;
                await DrainAndStopWebServerAsync(oldWebApp).ConfigureAwait(false);
            }

            if (adminEndpointChanged)
            {
                var oldAdminWebApp = _adminWebApp;
                _adminWebApp = null;
                await StopAdminWebServerAsync(oldAdminWebApp).ConfigureAwait(false);
            }

            try
            {
                if (visitorEndpointChanged)
                {
                    _acceptingRequests = true;
                    _drainComplete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    _webApp = await StartWebServerAsync(newConfig).ConfigureAwait(false);
                }

                if (adminEndpointChanged && newConfig.EnableAdminPanel)
                {
                    _adminWebApp = await StartAdminWebServerAsync(newConfig).ConfigureAwait(false);
                }

                _currentConfig = newConfig;
                _startupWarning = null;
                _configStore.Save(newConfig);
                return (true, null);
            }
            catch (Exception ex)
            {
                if (visitorEndpointChanged)
                {
                    var failedWebApp = _webApp;
                    _webApp = null;
                    await DrainAndStopWebServerAsync(failedWebApp).ConfigureAwait(false);
                    try
                    {
                        _acceptingRequests = true;
                        _drainComplete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        _webApp = await StartWebServerAsync(oldConfig).ConfigureAwait(false);
                    }
                    catch
                    {

                    }
                }

                if (adminEndpointChanged)
                {
                    var failedAdminApp = _adminWebApp;
                    _adminWebApp = null;
                    await StopAdminWebServerAsync(failedAdminApp).ConfigureAwait(false);
                    if (oldConfig.EnableAdminPanel)
                    {
                        try
                        {
                            _adminWebApp = await StartAdminWebServerAsync(oldConfig).ConfigureAwait(false);
                        }
                        catch
                        {

                        }
                    }
                }

                return (false, LocalizationService.Format("ErrEndpointSwitchFail", ex.Message));
            }
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _acceptingRequests = false;
        var webApp = _webApp;
        _webApp = null;
        var adminWebApp = _adminWebApp;
        _adminWebApp = null;
        await StopAdminWebServerAsync(adminWebApp).ConfigureAwait(false);
        await DrainAndStopWebServerAsync(webApp).ConfigureAwait(false);
        _oidcKeys.Dispose();
        SqliteConnection.ClearAllPools();
        _lifecycleGate.Dispose();
    }

    private async Task<WebApplication> StartWebServerAsync(ServerConfig config)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = _webArgs,
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, CoreJsonContext.Default);
        });

        builder.WebHost.ConfigureKestrel(options =>
        {
            if (IPAddress.TryParse(config.ListenIp, out var ip))
            {
                if (IPAddress.Any.Equals(ip))
                {
                    options.ListenAnyIP(config.ListenPort);
                }
                else
                {
                    options.Listen(ip, config.ListenPort);
                }
            }
            else
            {
                options.ListenAnyIP(config.ListenPort);
            }
        });

        builder.Services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(15);
        });

        var keysDir = Path.Combine(ServerConfigStore.ResolveDataDirectory(), "keys");
        Directory.CreateDirectory(keysDir);
        builder.Services
            .AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
            .SetApplicationName("FrostPeak.AccountManager");

        builder.Services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/login";
                options.Cookie.Name = AuthCookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromDays(30);
                options.SlidingExpiration = true;
            });
        builder.Services.AddAuthorization();

        var webApp = builder.Build();
        webApp.UseExceptionHandler(errApp =>
        {
            errApp.Run(async context =>
            {
                if (context.Request.Path.StartsWithSegments("/api") ||
                    context.Request.Path.StartsWithSegments("/.well-known"))
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    await context.Response.WriteAsJsonAsync(
                        new ApiNullResponse(false, "SERVER_ERROR", "服务器处理请求时发生异常，请稍后重试。", null),
                        CoreJsonContext.Default.ApiNullResponse);
                    return;
                }

                context.Response.Redirect("/login");
            });
        });

        var forwardedOptions = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedFor
        };
        forwardedOptions.KnownIPNetworks.Clear();
        forwardedOptions.KnownProxies.Clear();
        webApp.UseForwardedHeaders(forwardedOptions);

        webApp.Use(async (context, next) =>
        {
            if (!_acceptingRequests)
            {
                await WriteShuttingDownResponseAsync(context).ConfigureAwait(false);
                return;
            }

            Interlocked.Increment(ref _activeRequests);
            if (!_acceptingRequests)
            {
                if (Interlocked.Decrement(ref _activeRequests) == 0)
                {
                    _drainComplete.TrySetResult();
                }

                await WriteShuttingDownResponseAsync(context).ConfigureAwait(false);
                return;
            }

            try
            {
                await next().ConfigureAwait(false);
            }
            finally
            {
                if (Interlocked.Decrement(ref _activeRequests) == 0 && !_acceptingRequests)
                {
                    _drainComplete.TrySetResult();
                }
            }
        });

        webApp.UsePhysicalWebAssets("wwwroot", () => _currentConfig.Theme, () => _currentConfig.BrandName, _faviconService, injectBrandIntoIndex: true);

        webApp.UseAuthentication();
        webApp.UseAuthorization();
        webApp.MapAuthRoutes(
            _database,
            _verificationService,
            _emailService,
            _webAuthnService,
            _securityChallengeService,
            _oauthService,
            () => _currentConfig.Smtp,
            () => _currentConfig.PublicBaseUrl,
            _notificationDispatcher);
        webApp.MapSecurityRoutes(_database, _webAuthnService, _securityChallengeService, _notificationDispatcher);
        webApp.MapOAuthRoutes(_database, _oauthService, _oidcKeys, () => _currentConfig.PublicBaseUrl, _notificationDispatcher);
        webApp.MapGet("/api/v1/public/policy", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache";
            var lang = LocalizationService.NormalizeLanguage(context.Request.Query["lang"].FirstOrDefault());
            var markdown = _policyStore.ResolveMarkdown(lang);
            return Results.Json(
                new AuthRoutes.ApiResponse<PublicPolicyResponse>(true, "OK", string.Empty, new PublicPolicyResponse(lang, markdown)),
                CoreJsonContext.Default.ApiResponsePublicPolicyResponse);
        });
        webApp.MapPhysicalSpaFallback("wwwroot", () => _currentConfig.BrandName, injectBrandIntoIndex: true);

        try
        {
            await webApp.StartAsync().ConfigureAwait(false);
            return webApp;
        }
        catch
        {
            await webApp.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task<WebApplication> StartAdminWebServerAsync(ServerConfig config)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = _webArgs,
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, CoreJsonContext.Default);
        });

        builder.WebHost.ConfigureKestrel(options =>
        {
            if (config.AllowAdminPanelPublicAccess)
            {
                options.ListenAnyIP(config.AdminPanelPort);
            }
            else
            {
                options.Listen(IPAddress.Loopback, config.AdminPanelPort);
            }
        });

        builder.Services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(10);
        });

        var keysDir = Path.Combine(ServerConfigStore.ResolveDataDirectory(), "keys");
        Directory.CreateDirectory(keysDir);
        builder.Services
            .AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
            .SetApplicationName("FrostPeak.AccountManager");

        builder.Services
            .AddAuthentication(AdminRoutes.AdminAuthScheme)
            .AddCookie(AdminRoutes.AdminAuthScheme, options =>
            {
                options.Cookie.Name = AdminRoutes.AdminAuthScheme;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromHours(12);
                options.SlidingExpiration = true;
                options.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();

        var adminApp = builder.Build();
        adminApp.UseExceptionHandler(errApp =>
        {
            errApp.Run(async context =>
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await context.Response.WriteAsJsonAsync(
                    new ApiNullResponse(false, "SERVER_ERROR", "服务器处理请求时发生异常，请稍后重试。", null),
                    CoreJsonContext.Default.ApiNullResponse);
            });
        });

        var forwardedOptions = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedFor
        };
        forwardedOptions.KnownIPNetworks.Clear();
        forwardedOptions.KnownProxies.Clear();
        adminApp.UseForwardedHeaders(forwardedOptions);

        adminApp.UsePhysicalWebAssets("wwwroot-admin", () => _currentConfig.Theme, () => _currentConfig.BrandName, _faviconService, injectBrandIntoIndex: true);
        adminApp.UseAuthentication();
        adminApp.UseAuthorization();
        adminApp.MapAdminRoutes(this);
        adminApp.MapPhysicalSpaFallback(
            "wwwroot-admin",
            () => _currentConfig.BrandName,
            injectBrandIntoIndex: true,
            missingIndexPlaceholderText: "AccountManager Admin Panel API is active. Place web assets in wwwroot-admin/.");

        try
        {
            await adminApp.StartAsync().ConfigureAwait(false);
            return adminApp;
        }
        catch
        {
            await adminApp.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static async Task StopAdminWebServerAsync(WebApplication? adminWebApp)
    {
        if (adminWebApp is null)
        {
            return;
        }

        try
        {
            await adminWebApp.StopAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        }
        catch
        {

        }

        try
        {
            await adminWebApp.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {

        }
    }

    private async Task DrainAndStopWebServerAsync(WebApplication? webApp)
    {
        _acceptingRequests = false;

        if (Volatile.Read(ref _activeRequests) > 0)
        {
            await Task.WhenAny(_drainComplete.Task, Task.Delay(TimeSpan.FromSeconds(15))).ConfigureAwait(false);
        }

        if (webApp is null)
        {
            return;
        }

        try
        {
            await webApp.StopAsync(TimeSpan.FromSeconds(15)).ConfigureAwait(false);
        }
        catch
        {

        }

        try
        {
            await webApp.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {

        }
    }

    private static async Task WriteShuttingDownResponseAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.Connection = "close";
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            await context.Response.WriteAsJsonAsync(
                new ApiNullResponse(false, "SERVICE_SHUTTING_DOWN", "Server is shutting down.", null),
                CoreJsonContext.Default.ApiNullResponse).ConfigureAwait(false);
        }
    }

    private static bool IsWildcardListenIp(string? listenIp) =>
        string.Equals(listenIp?.Trim(), "0.0.0.0", StringComparison.Ordinal) ||
        string.Equals(listenIp?.Trim(), "::", StringComparison.Ordinal);

    private static bool IsSocketAccessOrPortError(Exception ex)
    {
        for (var cur = ex; cur is not null; cur = cur.InnerException)
        {
            if (cur is SocketException sockEx &&
                (sockEx.SocketErrorCode == SocketError.AccessDenied ||
                 sockEx.SocketErrorCode == SocketError.AddressAlreadyInUse))
            {
                return true;
            }
        }

        return false;
    }
}
