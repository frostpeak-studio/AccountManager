using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using AccountManager.Contracts;

namespace AccountManager.Desktop.Services;

public sealed record KernelBootstrapResult(
    bool Success,
    string? ErrorMessage,
    KernelStatusDto? Status);

public sealed class AdminPipeClient
{
    public static string ReadLocalPreferredLanguageOrSystem()
    {
        try
        {
            var configPath = Path.Combine(AppContext.BaseDirectory, "data", "server-config.json");
            if (File.Exists(configPath))
            {
                var json = File.ReadAllText(configPath);
                var cfg = JsonSerializer.Deserialize(json, ContractsJsonContext.Default.ServerConfig);
                if (cfg is not null && LocalizationService.TryMapLanguage(cfg.Language, out var mapped))
                {
                    return mapped;
                }
            }
        }
        catch
        {

        }

        return LocalizationService.ResolveSystemLanguage();
    }

    public async Task<KernelBootstrapResult> EnsureLocalKernelAsync(CancellationToken cancellationToken = default)
    {
        var currentDir = KernelConstants.NormalizeDirectory(AppContext.BaseDirectory);

        var (connected, initialStatus) = await TryGetStatusOnceAsync(350, cancellationToken).ConfigureAwait(false);
        if (connected && initialStatus is not null)
        {
            return ValidateKernelDirectory(initialStatus, currentDir);
        }

        if (IsKernelMutexPresent())
        {
            var waited = await WaitForKernelStatusAsync(startedProcess: null, TimeSpan.FromSeconds(8), cancellationToken).ConfigureAwait(false);
            if (!waited.Success || waited.Status is null)
            {
                return waited;
            }

            return ValidateKernelDirectory(waited.Status, currentDir);
        }

        var coreExePath = Path.Combine(AppContext.BaseDirectory, KernelConstants.CoreExecutableName);
        if (!File.Exists(coreExePath))
        {
            return new KernelBootstrapResult(
                false,
                LocalizationService.Format("KernelMissingError", KernelConstants.CoreExecutableName),
                null);
        }

        Process? launched = null;
        try
        {
            launched = Process.Start(new ProcessStartInfo(coreExePath)
            {
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch (Exception ex)
        {
            return new KernelBootstrapResult(
                false,
                LocalizationService.Format("KernelConnectionLostError", ex.Message),
                null);
        }

        try
        {
            var ready = await WaitForKernelStatusAsync(launched, TimeSpan.FromSeconds(12), cancellationToken).ConfigureAwait(false);
            if (!ready.Success || ready.Status is null)
            {
                return ready;
            }

            return ValidateKernelDirectory(ready.Status, currentDir);
        }
        finally
        {
            launched?.Dispose();
        }
    }

    public async Task<AdminPipeResponse> SendAsync(
        AdminPipeRequest request,
        int connectTimeoutMs = 3000,
        CancellationToken cancellationToken = default)
    {
        using var pipe = new NamedPipeClientStream(
            ".",
            KernelConstants.AdminPipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous);

        await pipe.ConnectAsync(connectTimeoutMs, cancellationToken).ConfigureAwait(false);
        await PipeFraming.WriteMessageAsync(pipe, request, ContractsJsonContext.Default.AdminPipeRequest, cancellationToken).ConfigureAwait(false);
        var response = await PipeFraming.ReadMessageAsync(pipe, ContractsJsonContext.Default.AdminPipeResponse, cancellationToken).ConfigureAwait(false);
        if (response is null)
        {
            throw new EndOfStreamException("Local kernel closed the IPC connection without a response.");
        }

        return response;
    }

    public Task<AdminPipeResponse> GetStatusAsync(CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.GetStatus), cancellationToken: ct);

    public Task<AdminPipeResponse> GetVersionsAsync(CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.GetVersions), connectTimeoutMs: 1200, cancellationToken: ct);

    public Task<AdminPipeResponse> SaveConfigAsync(ServerConfig config, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.SaveConfig, Config: config), connectTimeoutMs: 15000, cancellationToken: ct);

    public Task<AdminPipeResponse> SendTestEmailAsync(SmtpConfig smtp, string recipient, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.SendTestEmail, SendTestEmail: new SendTestEmailCommand(smtp, recipient)), connectTimeoutMs: 20000, cancellationToken: ct);

    public Task<AdminPipeResponse> ListUsersAsync(string? query, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.ListUsers, SearchQuery: query), cancellationToken: ct);

    public Task<AdminPipeResponse> CreateUserAsync(CreateUserCommand command, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.CreateUser, CreateUser: command), cancellationToken: ct);

    public Task<AdminPipeResponse> UpdateUserAsync(UpdateUserCommand command, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.UpdateUser, UpdateUser: command), cancellationToken: ct);

    public Task<AdminPipeResponse> DeleteUserAsync(string userId, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.DeleteUser, TargetId: userId), cancellationToken: ct);

    public Task<AdminPipeResponse> ListOAuthAppsAsync(string? query, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.ListOAuthApps, SearchQuery: query), cancellationToken: ct);

    public Task<AdminPipeResponse> CreateOAuthAppAsync(UpsertOAuthAppCommand command, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.CreateOAuthApp, UpsertOAuthApp: command), cancellationToken: ct);

    public Task<AdminPipeResponse> UpdateOAuthAppAsync(UpsertOAuthAppCommand command, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.UpdateOAuthApp, UpsertOAuthApp: command), cancellationToken: ct);

    public Task<AdminPipeResponse> DeleteOAuthAppAsync(string appId, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.DeleteOAuthApp, TargetId: appId), cancellationToken: ct);

    public Task<AdminPipeResponse> MoveOAuthAppAsync(string appId, bool moveUp, CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.MoveOAuthApp, TargetId: appId, MoveUp: moveUp), cancellationToken: ct);

    public Task<AdminPipeResponse> GetFaviconAsync(CancellationToken ct = default) =>
        SendAsync(
            new AdminPipeRequest(PipeActions.GetFavicon),
            connectTimeoutMs: 2500,
            cancellationToken: ct);

    public Task<AdminPipeResponse> SaveFaviconAsync(byte[]? iconBytes, string? extension, CancellationToken ct = default) =>
        SendAsync(
            new AdminPipeRequest(PipeActions.SaveFavicon, SaveFavicon: new SaveFaviconCommand(iconBytes, extension)),
            connectTimeoutMs: 3000,
            cancellationToken: ct);

    public Task<AdminPipeResponse> GetPolicyDocsAsync(CancellationToken ct = default) =>
        SendAsync(
            new AdminPipeRequest(PipeActions.GetPolicyDocs),
            connectTimeoutMs: 2500,
            cancellationToken: ct);

    public Task<AdminPipeResponse> SavePolicyDocsAsync(PolicyDocsDto docs, CancellationToken ct = default) =>
        SendAsync(
            new AdminPipeRequest(PipeActions.SavePolicyDocs, PolicyDocs: docs),
            connectTimeoutMs: 3000,
            cancellationToken: ct);

    public Task<AdminPipeResponse> ShutdownKernelAsync(CancellationToken ct = default) =>
        SendAsync(new AdminPipeRequest(PipeActions.Shutdown), connectTimeoutMs: 2000, cancellationToken: ct);

    public async Task<KernelBootstrapResult> RestartKernelAsync(int? knownKernelPid = null, CancellationToken cancellationToken = default)
    {
        var pid = knownKernelPid;
        if (pid is null)
        {
            var (connected, status) = await TryGetStatusOnceAsync(400, cancellationToken).ConfigureAwait(false);
            if (connected && status is not null)
            {
                pid = status.ProcessId;
            }
        }

        try
        {
            await ShutdownKernelAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {

        }

        await WaitForPreviousKernelExitAsync(pid, TimeSpan.FromSeconds(15), cancellationToken).ConfigureAwait(false);
        return await EnsureLocalKernelAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task WaitForPreviousKernelExitAsync(int? pid, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;

        if (pid is int kernelPid && kernelPid > 0)
        {
            try
            {
                using var process = Process.GetProcessById(kernelPid);
                if (!process.HasExited)
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    var remaining = deadline - DateTimeOffset.UtcNow;
                    if (remaining > TimeSpan.Zero)
                    {
                        cts.CancelAfter(remaining);
                        await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
                    }
                }
            }
            catch
            {

            }
        }

        while (DateTimeOffset.UtcNow < deadline && IsKernelMutexPresent())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<KernelBootstrapResult> WaitForKernelStatusAsync(
        Process? startedProcess,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (connected, status) = await TryGetStatusOnceAsync(350, cancellationToken).ConfigureAwait(false);
            if (connected && status is not null)
            {
                return new KernelBootstrapResult(true, null, status);
            }

            if (startedProcess is not null && startedProcess.HasExited)
            {

                var (raceConnected, raceStatus) = await TryGetStatusOnceAsync(350, cancellationToken).ConfigureAwait(false);
                if (raceConnected && raceStatus is not null)
                {
                    return new KernelBootstrapResult(true, null, raceStatus);
                }

                return new KernelBootstrapResult(
                    false,
                    LocalizationService.Format("KernelExitedEarlyError", startedProcess.ExitCode),
                    null);
            }

            await Task.Delay(150, cancellationToken).ConfigureAwait(false);
        }

        return new KernelBootstrapResult(false, LocalizationService.T("KernelStartTimeoutError"), null);
    }

    private async Task<(bool Connected, KernelStatusDto? Status)> TryGetStatusOnceAsync(int timeoutMs, CancellationToken cancellationToken)
    {
        try
        {
            var resp = await SendAsync(new AdminPipeRequest(PipeActions.GetStatus), timeoutMs, cancellationToken).ConfigureAwait(false);
            return resp.Success && resp.Status is not null ? (true, resp.Status) : (false, null);
        }
        catch
        {
            return (false, null);
        }
    }

    private static KernelBootstrapResult ValidateKernelDirectory(KernelStatusDto status, string currentDir)
    {
        var kernelDir = KernelConstants.NormalizeDirectory(status.BaseDirectory);
        if (!string.Equals(kernelDir, currentDir, StringComparison.OrdinalIgnoreCase))
        {
            return new KernelBootstrapResult(false, LocalizationService.T("OtherKernelRunning"), null);
        }

        return new KernelBootstrapResult(true, null, status);
    }

    private static bool IsKernelMutexPresent()
    {
        if (Mutex.TryOpenExisting(KernelConstants.KernelMutexName, out var mutex))
        {
            mutex.Dispose();
            return true;
        }

        return false;
    }
}
