using System.IO;
using Microsoft.Extensions.Logging;
using NetPad.Apps;
using NetPad.Apps.UiInterop;
using NetPad.Configuration;
using NetPad.Configuration.Events;
using NetPad.Events;
using NetPad.Scripts;
using NetPad.Scripts.Events;

namespace NetPad.BackgroundServices;

/// <summary>
/// Monitors scripts directory, on disk, for changes and notifies IPC clients when changes are detected.
/// </summary>
public class ScriptsFileWatcherBackgroundService : BackgroundService
{
    private readonly Settings _settings;
    private readonly IEventBus _eventBus;
    private readonly Action _pushDirectoryChanged;
    private readonly Lock _watcherLock = new();
    private FileSystemWatcher? _scriptDirWatcher;
    private string? _watchedDirPath;
    private bool _stopped;
    private EventSubscriptionToken? _settingsUpdatedToken;

    public ScriptsFileWatcherBackgroundService(
        IScriptRepository scriptRepository,
        IIpcService ipcService,
        IEventBus eventBus,
        Settings settings,
        ILoggerFactory loggerFactory
    ) : base(loggerFactory)
    {
        _settings = settings;
        _eventBus = eventBus;

        _pushDirectoryChanged = new Func<Task>(async () =>
        {
            try
            {
                var scripts = await scriptRepository.GetSummariesAsync();
                await ipcService.SendAsync(new ScriptDirectoryChangedEvent(scripts));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Could not refresh the scripts list");
            }
        }).DebounceAsync();
    }

    protected override Task StartingAsync(CancellationToken stoppingToken)
    {
        lock (_watcherLock)
        {
            Watch(_settings.ScriptsDirectoryPath);
        }

        _settingsUpdatedToken = _eventBus.Subscribe<SettingsUpdatedEvent>(ev =>
        {
            OnSettingsUpdated(ev.Settings);
            return Task.CompletedTask;
        });

        return Task.CompletedTask;
    }

    private void OnSettingsUpdated(Settings settings)
    {
        lock (_watcherLock)
        {
            if (_stopped || settings.ScriptsDirectoryPath == _watchedDirPath)
            {
                return;
            }

            Watch(settings.ScriptsDirectoryPath);
        }

        _pushDirectoryChanged();
    }

    // Call while holding the watcher lock.
    private void Watch(string dirPath)
    {
        _scriptDirWatcher?.Dispose();
        _scriptDirWatcher = null;
        _watchedDirPath = dirPath;

        try
        {
            Directory.CreateDirectory(dirPath);
            _scriptDirWatcher = CreateWatcher(dirPath);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(
                "Could not watch scripts directory {DirectoryPath}, the scripts list will not update on its own: {Reason}",
                dirPath,
                ex.Message);
        }
    }

    private FileSystemWatcher CreateWatcher(string dirPath)
    {
        var watcher = new FileSystemWatcher(dirPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.LastWrite
                           | NotifyFilters.FileName
                           | NotifyFilters.DirectoryName
        };

        watcher.Created += (_, _) => _pushDirectoryChanged();
        watcher.Changed += (_, _) => _pushDirectoryChanged();
        watcher.Deleted += (_, _) => _pushDirectoryChanged();
        watcher.Renamed += (_, _) => _pushDirectoryChanged();

        watcher.Error += (_, args) =>
        {
            Logger.LogWarning("Scripts directory watcher error: {Reason}", args.GetException().Message);
            _pushDirectoryChanged();
        };

        try
        {
            watcher.EnableRaisingEvents = true;
        }
        catch
        {
            watcher.Dispose();
            throw;
        }

        return watcher;
    }

    protected override Task StoppingAsync(CancellationToken cancellationToken)
    {
        _settingsUpdatedToken?.Dispose();
        _settingsUpdatedToken = null;

        lock (_watcherLock)
        {
            _stopped = true;
            _scriptDirWatcher?.Dispose();
            _scriptDirWatcher = null;
        }

        return Task.CompletedTask;
    }
}
