using System.Linq;
using Microsoft.Extensions.Logging;
using NetPad.Application;
using NetPad.Apps;
using NetPad.Apps.Plugins;
using NetPad.Apps.Security;
using NetPad.Compilation;
using NetPad.Configuration;
using NetPad.Data;
using NetPad.DotNet;
using NetPad.Scripts;
using NetPad.Sessions;

namespace NetPad.BackgroundServices;

/// <summary>
/// Runs setup operations when the app starts and cleanup when the app is stopping.
/// </summary>
public class AppSetupAndCleanupBackgroundService(
    ISession session,
    IScriptRepository scriptRepository,
    IAutoSaveScriptRepository autoSaveScriptRepository,
    ITrivialDataStore trivialDataStore,
    IPluginManager pluginManager,
    IAppStatusMessagePublisher appStatusMessagePublisher,
    IDotNetInfo dotNetInfo,
    ILoggerFactory loggerFactory)
    : BackgroundService(loggerFactory)
{
    protected override async Task StartingAsync(CancellationToken stoppingToken)
    {
        // Clean up temp directories and stale connection files left behind by previous instances
        _ = Task.Run(() =>
        {
            foreach (var tempDirectory in AppDataProvider.GetTempDirectoriesToCleanUp())
            {
                AppDataProvider.CleanUpStaleTempDirectories(tempDirectory);
                ConnectionFileManager.CleanupStale(tempDirectory);
            }
        }, stoppingToken);

        // Pre-warm framework assembly cache in the background
        _ = Task.Run(PreWarmFrameworkAssemblies, stoppingToken);

        // Open auto-saved scripts
        var autoSavedScripts = await autoSaveScriptRepository.GetScriptsAsync();
        await session.OpenAsync(autoSavedScripts, false);

        try
        {
            // Open scripts from the previous session
            var previousSessionOpenScriptIds = trivialDataStore.Get<Guid[]>(Session.OpenScriptsSaveKey)?
                .Where(sid => !session.IsOpen(sid))
                .ToHashSet();

            if (previousSessionOpenScriptIds?.Count > 0)
            {
                var scripts = await scriptRepository.GetAsync(previousSessionOpenScriptIds);
                await session.OpenAsync(scripts, false);
            }
        }
        catch (Exception e)
        {
            Logger.LogError(e, "Error opening scripts from previous session");
        }

        await session.ActivateBestCandidateAsync();
    }

    private void PreWarmFrameworkAssemblies()
    {
        try
        {
            foreach (var version in dotNetInfo.GetSupportedFrameworkVersions())
            {
                try
                {
                    var root = dotNetInfo.LocateDotNetRootDirectoryForFramework(version);
                    if (root != null)
                    {
                        FrameworkAssemblies.PreWarm(new IO.DirectoryPath(root), version);
                    }
                }
                catch (Exception ex)
                {
                    Logger.LogDebug(ex, "Failed to pre-warm framework assembly cache for {Framework}", version);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to pre-warm framework assembly caches");
        }
    }

    protected override async Task StoppingAsync(CancellationToken cancellationToken)
    {
        _ = appStatusMessagePublisher.PublishTransientAsync("Closing...");

        var environments = session.GetOpened();

        try
        {
            var scriptIds = environments.Select(e => e.Script.Id).ToArray();
            await session.CloseAsync(scriptIds, false, false);
        }
        catch (Exception e)
        {
            Logger.LogError(e, "Error closing environments");
        }

        Try.Run(AppDataProvider.ProcessTempDirectoryPath.DeleteIfExists);
        Try.Run(ConnectionFileManager.Delete);

        foreach (var registration in pluginManager.PluginRegistrations)
        {
            try
            {
                await registration.Plugin.CleanupAsync();
            }
            catch (Exception e)
            {
                Logger.LogError(e, "Error cleaning up plugin: {PluginName} ({PluginId})",
                    registration.Plugin.Name,
                    registration.Plugin.Id);
            }
        }
    }
}
