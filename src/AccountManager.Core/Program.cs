using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using AccountManager.Contracts;
using AccountManager.Core.Services;

namespace AccountManager.Core;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var dataDir = ServerConfigStore.ResolveDataDirectory();
        var configPath = Path.Combine(dataDir, "server-config.json");
        LocalizationService.CurrentLanguage = ServerConfigStore.TryReadLanguageOrSystem(configPath);

        var isHeadlessContainer = !OperatingSystem.IsWindows() || ServerConfigStore.IsRunningInContainer();

        Mutex? kernelMutex = null;
        var hasHandle = false;

        if (!isHeadlessContainer)
        {
            kernelMutex = new Mutex(initiallyOwned: false, KernelConstants.KernelMutexName, out var createdNew);
            try
            {
                hasHandle = createdNew && kernelMutex.WaitOne(0, false);
            }
            catch (AbandonedMutexException)
            {
                hasHandle = true;
            }

            if (!hasHandle)
            {
                if (Environment.UserInteractive)
                {
                    NativeMessageBox.ShowError(
                        LocalizationService.T("KernelAlreadyRunning"),
                        KernelConstants.ProductDisplayName);
                }

                kernelMutex.Dispose();
                return 1;
            }
        }

        try
        {
            var isAutoStart = args.Any(a => string.Equals(a, KernelConstants.AutoStartArgument, StringComparison.OrdinalIgnoreCase));
            var webArgs = args
                .Where(a => !string.Equals(a, KernelConstants.AutoStartArgument, StringComparison.OrdinalIgnoreCase))
                .ToArray();

            var configStore = new ServerConfigStore(configPath);
            await using var host = new KernelHost(webArgs, configStore);

            using var sigTermReg = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
            {
                ctx.Cancel = true;
                host.RequestShutdown();
            });
            using var sigIntReg = PosixSignalRegistration.Create(PosixSignal.SIGINT, ctx =>
            {
                ctx.Cancel = true;
                host.RequestShutdown();
            });
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                host.RequestShutdown();
            };

            await host.InitializeAsync().ConfigureAwait(false);

            AdminPipeServer? pipeServer = null;
            if (!isHeadlessContainer)
            {
                pipeServer = new AdminPipeServer(host);
                pipeServer.Start();

                if (isAutoStart && host.CurrentConfig.AutoStartDesktop)
                {
                    TryLaunchDesktopWindow();
                }
            }
            else
            {
                var cfg = host.CurrentConfig;
                Console.WriteLine($"[{KernelConstants.ProductName}] v{KernelConstants.CurrentAppVersion} started.");
                Console.WriteLine($"[{KernelConstants.ProductName}] Data directory: {dataDir}");
                Console.WriteLine($"[{KernelConstants.ProductName}] Visitor panel:  {cfg.ListenUrl}");
                if (cfg.EnableAdminPanel)
                {
                    Console.WriteLine($"[{KernelConstants.ProductName}] Admin panel:    {cfg.AdminListenUrl}");
                }
            }

            try
            {
                await host.WaitForShutdownAsync().ConfigureAwait(false);
            }
            finally
            {
                if (pipeServer is not null)
                {
                    await pipeServer.DisposeAsync().ConfigureAwait(false);
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            if (isHeadlessContainer)
            {
                Console.Error.WriteLine($"[{KernelConstants.ProductName}] Fatal error: {ex}");
            }
            else if (Environment.UserInteractive)
            {
                NativeMessageBox.ShowError(
                    LocalizationService.Format("AppStartFailMsg", ex.Message),
                    KernelConstants.ProductDisplayName);
            }

            return 1;
        }
        finally
        {
            if (kernelMutex is not null)
            {
                if (hasHandle)
                {
                    try
                    {
                        kernelMutex.ReleaseMutex();
                    }
                    catch
                    {

                    }
                }

                kernelMutex.Dispose();
            }
        }
    }

    private static void TryLaunchDesktopWindow()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var desktopExe = Path.Combine(AppContext.BaseDirectory, KernelConstants.DesktopExecutableName);
            if (!File.Exists(desktopExe))
            {
                return;
            }

            Process.Start(new ProcessStartInfo(desktopExe)
            {
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true
            });
        }
        catch
        {

        }
    }
}
