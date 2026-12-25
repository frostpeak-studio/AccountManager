using System.IO;
using System.IO.Pipes;
using AccountManager.Contracts;
using AccountManager.Core.Services;

namespace AccountManager.Core;

public sealed class AdminPipeServer : IAsyncDisposable
{
    private readonly KernelHost _host;
    private readonly CancellationTokenSource _cts = new();
    private Task? _acceptLoopTask;

    public AdminPipeServer(KernelHost host)
    {
        _host = host;
    }

    public void Start()
    {
        _acceptLoopTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(
                    KernelConstants.AdminPipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                var connectedPipe = pipe;
                pipe = null;
                _ = Task.Run(() => HandleConnectionAsync(connectedPipe, cancellationToken), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                pipe?.Dispose();
                break;
            }
            catch
            {
                pipe?.Dispose();
                try
                {
                    await Task.Delay(100, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        await using (pipe)
        {
            while (!cancellationToken.IsCancellationRequested && pipe.IsConnected)
            {
                AdminPipeRequest? request;
                try
                {
                    request = await PipeFraming.ReadMessageAsync(
                        pipe,
                        ContractsJsonContext.Default.AdminPipeRequest,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (IOException)
                {
                    break;
                }
                catch
                {
                    break;
                }

                if (request is null)
                {
                    break;
                }

                var response = await DispatchAsync(request, cancellationToken).ConfigureAwait(false);

                try
                {
                    await PipeFraming.WriteMessageAsync(
                        pipe,
                        response,
                        ContractsJsonContext.Default.AdminPipeResponse,
                        cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    break;
                }

                if (string.Equals(request.Action, PipeActions.Shutdown, StringComparison.Ordinal))
                {
                    _host.RequestShutdown();
                    break;
                }
            }
        }
    }

    private async Task<AdminPipeResponse> DispatchAsync(AdminPipeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            switch (request.Action)
            {
                case PipeActions.GetStatus:
                    return new AdminPipeResponse(true, Status: _host.GetStatus());

                case PipeActions.GetVersions:
                    return new AdminPipeResponse(true, Versions: _host.GetVersions());

                case PipeActions.SaveConfig:
                {
                    if (request.Config is null)
                    {
                        return Fail("INVALID_REQUEST", "Missing configuration payload.");
                    }

                    var (ok, err) = await _host.ApplyConfigAsync(request.Config).ConfigureAwait(false);
                    return ok
                        ? new AdminPipeResponse(true, Status: _host.GetStatus())
                        : Fail("CONFIG_ERROR", err);
                }

                case PipeActions.SendTestEmail:
                {
                    if (request.SendTestEmail is null)
                    {
                        return Fail("INVALID_REQUEST", "Missing email test payload.");
                    }

                    await _host.EmailService.SendTestEmailAsync(
                        request.SendTestEmail.Smtp,
                        request.SendTestEmail.Recipient,
                        cancellationToken).ConfigureAwait(false);
                    return new AdminPipeResponse(true);
                }

                case PipeActions.ListUsers:
                {
                    var users = _host.Database.SearchUsers(request.SearchQuery)
                        .Select(ToUserDto)
                        .ToList();
                    return new AdminPipeResponse(true, Users: users);
                }

                case PipeActions.CreateUser:
                {
                    if (request.CreateUser is null)
                    {
                        return Fail("INVALID_REQUEST", "Missing create user payload.");
                    }

                    var cmd = request.CreateUser;
                    var res = _host.Database.CreateAccount(
                        cmd.Username,
                        cmd.Email,
                        cmd.Password,
                        cmd.FirstName,
                        cmd.MiddleName,
                        cmd.LastName,
                        cmd.BirthDate,
                        cmd.Gender);

                    return res.Success && res.User is not null
                        ? new AdminPipeResponse(true, User: ToUserDto(res.User), Versions: _host.GetVersions())
                        : Fail(res.ErrorCode ?? "VALIDATION_ERROR", res.ErrorMessage);
                }

                case PipeActions.UpdateUser:
                {
                    if (request.UpdateUser is null)
                    {
                        return Fail("INVALID_REQUEST", "Missing update user payload.");
                    }

                    var cmd = request.UpdateUser;
                    var res = _host.Database.UpdateAccount(
                        cmd.Id,
                        cmd.Email,
                        cmd.Username,
                        cmd.NewPassword,
                        cmd.FirstName,
                        cmd.MiddleName,
                        cmd.LastName,
                        cmd.BirthDate,
                        cmd.Gender,
                        cmd.IsAdmin);

                    return res.Success && res.User is not null
                        ? new AdminPipeResponse(true, User: ToUserDto(res.User), Versions: _host.GetVersions())
                        : Fail(res.ErrorCode ?? "VALIDATION_ERROR", res.ErrorMessage);
                }

                case PipeActions.DeleteUser:
                {
                    if (string.IsNullOrWhiteSpace(request.TargetId))
                    {
                        return Fail("INVALID_REQUEST", "Missing user ID.");
                    }

                    var res = _host.Database.DeleteAccount(request.TargetId);
                    return res.Success
                        ? new AdminPipeResponse(true, Versions: _host.GetVersions())
                        : Fail(res.ErrorCode ?? "DELETE_ERROR", res.ErrorMessage);
                }

                case PipeActions.ListOAuthApps:
                {
                    var apps = _host.Database.SearchOAuthApps(request.SearchQuery)
                        .Select(ToOAuthAppDto)
                        .ToList();
                    return new AdminPipeResponse(true, OAuthApps: apps);
                }

                case PipeActions.CreateOAuthApp:
                {
                    if (request.UpsertOAuthApp is null)
                    {
                        return Fail("INVALID_REQUEST", "Missing OAuth application payload.");
                    }

                    var cmd = request.UpsertOAuthApp;
                    var res = _host.Database.CreateOAuthApp(
                        cmd.DisplayName,
                        cmd.IconUrl,
                        cmd.ClientId,
                        cmd.ClientSecret,
                        cmd.RedirectUris);

                    return res.Success && res.App is not null
                        ? new AdminPipeResponse(true, OAuthApp: ToOAuthAppDto(res.App), Versions: _host.GetVersions())
                        : Fail("VALIDATION_ERROR", res.ErrorMessage);
                }

                case PipeActions.UpdateOAuthApp:
                {
                    if (request.UpsertOAuthApp is null || string.IsNullOrWhiteSpace(request.UpsertOAuthApp.Id))
                    {
                        return Fail("INVALID_REQUEST", "Missing OAuth application ID or payload.");
                    }

                    var cmd = request.UpsertOAuthApp;
                    var res = _host.Database.UpdateOAuthApp(
                        cmd.Id!,
                        cmd.DisplayName,
                        cmd.IconUrl,
                        cmd.ClientId,
                        cmd.ClientSecret,
                        cmd.RedirectUris);

                    return res.Success && res.App is not null
                        ? new AdminPipeResponse(true, OAuthApp: ToOAuthAppDto(res.App), Versions: _host.GetVersions())
                        : Fail("VALIDATION_ERROR", res.ErrorMessage);
                }

                case PipeActions.DeleteOAuthApp:
                {
                    if (string.IsNullOrWhiteSpace(request.TargetId))
                    {
                        return Fail("INVALID_REQUEST", "Missing OAuth application ID.");
                    }

                    var res = _host.Database.DeleteOAuthApp(request.TargetId);
                    return res.Success
                        ? new AdminPipeResponse(true, Versions: _host.GetVersions())
                        : Fail("DELETE_ERROR", res.ErrorMessage);
                }

                case PipeActions.MoveOAuthApp:
                {
                    if (string.IsNullOrWhiteSpace(request.TargetId) || request.MoveUp is null)
                    {
                        return Fail("INVALID_REQUEST", "Missing OAuth application ID or move direction.");
                    }

                    var res = _host.Database.MoveOAuthApp(request.TargetId, request.MoveUp.Value);
                    return res.Success
                        ? new AdminPipeResponse(true, Versions: _host.GetVersions())
                        : Fail("MOVE_ERROR", res.ErrorMessage);
                }

                case PipeActions.GetFavicon:
                    return new AdminPipeResponse(true, Favicon: _host.FaviconService.GetStatus());

                case PipeActions.SaveFavicon:
                {
                    var (ok, favStatus, err) = _host.FaviconService.SaveOrClear(
                        request.SaveFavicon?.IconBytes,
                        request.SaveFavicon?.Extension);
                    return ok
                        ? new AdminPipeResponse(true, Status: _host.GetStatus(), Favicon: favStatus)
                        : Fail("FAVICON_ERROR", err);
                }

                case PipeActions.GetPolicyDocs:
                    return new AdminPipeResponse(true, PolicyDocs: _host.PolicyStore.GetCurrent());

                case PipeActions.SavePolicyDocs:
                {
                    var (ok, savedDocs, err) = _host.PolicyStore.Save(request.PolicyDocs);
                    return ok
                        ? new AdminPipeResponse(true, PolicyDocs: savedDocs)
                        : Fail("POLICY_ERROR", err);
                }

                case PipeActions.Shutdown:
                    return new AdminPipeResponse(true);

                default:
                    return Fail("UNKNOWN_ACTION", $"Unsupported action: {request.Action}");
            }
        }
        catch (Exception ex)
        {
            return Fail("INTERNAL_ERROR", ex.Message);
        }
    }

    private static AdminPipeResponse Fail(string code, string? message) =>
        new(false, ErrorCode: code, ErrorMessage: message);

    private static UserViewDto ToUserDto(UserRecord u) => new(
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

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        if (_acceptLoopTask is not null)
        {
            try
            {
                await _acceptLoopTask.ConfigureAwait(false);
            }
            catch
            {

            }
        }

        _cts.Dispose();
    }
}
