using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Soenneker.Git.Runners.Windows.Utils.Abstract;
using Soenneker.Managers.Runners.Abstract;
using Soenneker.Utils.File.Abstract;

namespace Soenneker.Git.Runners.Windows;

/// <summary>
/// Represents the console hosted service.
/// </summary>
public sealed class ConsoleHostedService : IHostedService
{
    private static readonly string[] _unnecessaryBinFiles =
    [
        "Avalonia.Base.dll",
        "Avalonia.Controls.dll",
        "Avalonia.Win32.dll",
        "Avalonia.Themes.Fluent.dll",
        "Avalonia.Dialogs.dll",
        "Avalonia.DesignerSupport.dll",
        "libSkiaSharp.dll",
        "SkiaSharp.dll",
        "libHarfBuzzSharp.dll",
        "HarfBuzzSharp.dll",
        "System.Text.Json.dll",
        "System.CommandLine.dll"
    ];

    private readonly ILogger<ConsoleHostedService> _logger;

    private readonly IHostApplicationLifetime _appLifetime;
    private readonly IRunnersManager _runnersManager;
    private readonly IFileOperationsUtil _fileOperationsUtil;
    private readonly IFileUtil _fileUtil;

    private int? _exitCode;

    public ConsoleHostedService(ILogger<ConsoleHostedService> logger, IHostApplicationLifetime appLifetime, IRunnersManager runnersManager,
        IFileOperationsUtil fileOperationsUtil, IFileUtil fileUtil)
    {
        _logger = logger;
        _appLifetime = appLifetime;
        _runnersManager = runnersManager;
        _fileOperationsUtil = fileOperationsUtil;
        _fileUtil = fileUtil;
    }

    /// <summary>
    /// Starts the console hosted service and begins its background work.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes after the console hosted service has started.</returns>
    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        _appLifetime.ApplicationStarted.Register(static state =>
        {
            var (service, token) = ((ConsoleHostedService, CancellationToken))state!;
            _ = service.RunAsync(token);
        }, (this, cancellationToken));

        return Task.CompletedTask;
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        // Yield off the host's startup callback without wrapping the asynchronous work in Task.Run.
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        if (cancellationToken.IsCancellationRequested)
            return;

        _logger.LogInformation("Running console hosted service ...");

        try
        {
            string extractionDir = await _fileOperationsUtil.Process(cancellationToken);

            foreach (string file in _unnecessaryBinFiles)
            {
                string filePath = Path.Combine(extractionDir, "bin", file);

                await _fileUtil.TryDeleteIfExists(filePath, cancellationToken: cancellationToken);
            }

            await _runnersManager.PushIfChangesNeededForDirectory(Path.Combine("win-x64", "git"), extractionDir, Constants.Library,
                $"https://github.com/soenneker/{Constants.Library}", false, cancellationToken, _fileOperationsUtil.Version);

            _logger.LogInformation("Complete!");

            _exitCode = 0;
        }
        catch (Exception e)
        {
            if (Debugger.IsAttached)
                Debugger.Break();

            _logger.LogError(e, "Unhandled exception");
            _exitCode = 1;
        }
        finally
        {
            // Stop the application once the work is done
            _appLifetime.StopApplication();
        }
    }

    /// <summary>
    /// Stops the console hosted service and waits for its background work to finish.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes after the console hosted service has stopped.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("Exiting with return code: {exitCode}", _exitCode);

        // Exit code may be null if the user cancelled via Ctrl+C/SIGTERM
        Environment.ExitCode = _exitCode.GetValueOrDefault(-1);
        return Task.CompletedTask;
    }
}
