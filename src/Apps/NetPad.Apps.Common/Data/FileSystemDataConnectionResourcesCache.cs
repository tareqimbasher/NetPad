using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using NetPad.Data;
using NetPad.Data.Events;
using NetPad.Data.Metadata;
using NetPad.Data.Metadata.ChangeDetection;
using NetPad.DotNet;
using NetPad.Events;

namespace NetPad.Apps.Data;

/// <summary>
/// Caches resources that are generated for data connections like assemblies, database structure...etc.
/// </summary>
public sealed partial class FileSystemDataConnectionResourcesCache(
    IDataConnectionResourcesRepository dataConnectionResourcesRepository,
    IDataConnectionSchemaChangeDetectionStrategyFactory dataConnectionSchemaChangeDetectionStrategyFactory,
    IDataConnectionResourcesGeneratorFactory dataConnectionResourcesGeneratorFactory,
    IEventBus eventBus,
    ILogger<FileSystemDataConnectionResourcesCache> logger)
    : IDataConnectionResourcesCache, IDisposable
{
    record ResourceGenerationLock(Guid DataConnectionId, DotNetFrameworkVersion TargetFrameworkVersion);

    /// <summary>
    /// A <see cref="GetResourcesAsync"/> call that is in progress. It is out of date once the connection is invalidated.
    /// </summary>
    private sealed class ResourcesRequest(Guid dataConnectionId)
    {
        public Guid DataConnectionId { get; } = dataConnectionId;
        public bool IsOutOfDate { get; set; }
    }

    private static readonly SemaphoreSlim _resourceGenerationThrottle = new(Math.Clamp(Environment.ProcessorCount / 2, 1, 3));
    private readonly ConcurrentDictionary<ResourceGenerationLock, SemaphoreSlim> _resourceGenerationLocks = new();
    private readonly ConcurrentDictionary<ResourceGenerationLock, ResourceGenerationProgress> _resourceGenerationProgress = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<DotNetFrameworkVersion, DataConnectionResources>> _memoryCache = new();
    private readonly HashSet<ResourcesRequest> _requestsInProgress = [];

    public async Task<bool> HasCachedResourcesAsync(Guid dataConnectionId, DotNetFrameworkVersion targetFrameworkVersion)
    {
        try
        {
            bool hasMemCachedResources = _memoryCache.TryGetValue(dataConnectionId, out var frameworks)
                                         && frameworks.ContainsKey(targetFrameworkVersion);

            return hasMemCachedResources || await dataConnectionResourcesRepository.HasResourcesAsync(dataConnectionId, targetFrameworkVersion);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking if data connection {DataConnectionId} has resources for .NET framework version {DotNetFramework}",
                dataConnectionId,
                targetFrameworkVersion);
            return false;
        }
    }

    public async Task<IList<DotNetFrameworkVersion>> GetCachedDotNetFrameworkVersions(Guid dataConnectionId)
    {
        if (_memoryCache.TryGetValue(dataConnectionId, out var frameworks))
        {
            return frameworks.Keys.ToArray();
        }

        return await dataConnectionResourcesRepository.GetCachedDotNetFrameworkVersionsAsync(dataConnectionId);
    }

    public async Task InvalidateAsync(Guid dataConnectionId)
    {
        lock (_requestsInProgress)
        {
            foreach (var request in _requestsInProgress.Where(r => r.DataConnectionId == dataConnectionId))
            {
                request.IsOutOfDate = true;
            }
        }

        await RemoveCachedResourcesAsync(dataConnectionId);

        await eventBus.PublishAsync(new DataConnectionResourcesInvalidatedEvent(dataConnectionId));
    }

    public async Task RemoveCachedResourcesAsync(Guid dataConnectionId)
    {
        try
        {
            await dataConnectionResourcesRepository.DeleteAsync(dataConnectionId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error removing data connection {DataConnectionId} resources from repository", dataConnectionId);
        }


        _memoryCache.TryRemove(dataConnectionId, out _);
    }

    private async Task RemoveCachedResourcesAsync(Guid dataConnectionId, DotNetFrameworkVersion targetFrameworkVersion)
    {
        try
        {
            await dataConnectionResourcesRepository.DeleteAsync(dataConnectionId, targetFrameworkVersion);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error removing data connection {DataConnectionId} resources for .NET framework version {DotNetFramework} from repository",
                dataConnectionId,
                targetFrameworkVersion);
        }

        if (_memoryCache.TryGetValue(dataConnectionId, out var frameworks))
        {
            frameworks.TryRemove(targetFrameworkVersion, out _);
        }
    }

    public async Task<DataConnectionResources> GetResourcesAsync(
        DataConnection dataConnection,
        DotNetFrameworkVersion targetFrameworkVersion,
        Action<DataConnectionSetupStage>? reportStage = null,
        CancellationToken cancellationToken = default)
    {
        var request = new ResourcesRequest(dataConnection.Id);
        lock (_requestsInProgress)
        {
            _requestsInProgress.Add(request);
        }

        DataConnectionResources resources;
        bool isOutOfDate;

        try
        {
            resources = await GetOrGenerateResourcesAsync(
                dataConnection,
                targetFrameworkVersion,
                reportStage,
                cancellationToken);
        }
        finally
        {
            // A request stops being tracked only after it has cached its result. So either InvalidateAsync marks it
            // and it removes that result below, or InvalidateAsync runs after it and removes the result itself.
            lock (_requestsInProgress)
            {
                _requestsInProgress.Remove(request);
                isOutOfDate = request.IsOutOfDate;
            }
        }

        if (isOutOfDate)
        {
            logger.LogDebug(
                "Data connection {DataConnectionId} changed while its resources were being loaded, removing them",
                dataConnection.Id);
            await RemoveCachedResourcesAsync(dataConnection.Id, targetFrameworkVersion);
            await eventBus.PublishAsync(new DataConnectionResourcesInvalidatedEvent(dataConnection.Id));
        }

        return resources;
    }

    private async Task<DataConnectionResources> GetOrGenerateResourcesAsync(
        DataConnection dataConnection,
        DotNetFrameworkVersion targetFrameworkVersion,
        Action<DataConnectionSetupStage>? reportStage,
        CancellationToken cancellationToken)
    {
        DataConnectionResources? resources;

        if ((resources = await GetCached(dataConnection, targetFrameworkVersion, reportStage)) != null)
        {
            return resources;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var lckKey = new ResourceGenerationLock(dataConnection.Id, targetFrameworkVersion);
        var lck = _resourceGenerationLocks.GetOrAdd(lckKey, static _ => new SemaphoreSlim(1, 1));
        var progress = _resourceGenerationProgress.GetOrAdd(lckKey, _ => new ResourceGenerationProgress(logger));

        // Before the lock, so a caller waiting on another caller's generation sees its stages
        using var progressCallback = reportStage == null ? null : progress.AddCallback(reportStage);

        await lck.WaitAsync(cancellationToken);

        try
        {
            // Double check after acquiring lock
            if ((resources = await GetCached(dataConnection, targetFrameworkVersion, reportStage)) != null)
            {
                return resources;
            }

            await _resourceGenerationThrottle.WaitAsync(cancellationToken);
            try
            {
                logger.LogTrace("Generating data connection resources for: {DataConnectionId}", dataConnection.Id);
                _ = eventBus.PublishAsync(new DataConnectionResourcesUpdatingEvent(dataConnection, targetFrameworkVersion));

                var generator = dataConnectionResourcesGeneratorFactory.Create(dataConnection);

                resources = await generator.GenerateResourcesAsync(
                    dataConnection,
                    targetFrameworkVersion,
                    stage =>
                    {
                        progress.ReportStage(stage);
                        _ = eventBus.PublishAsync(new DataConnectionResourcesUpdateProgressEvent(
                            dataConnection,
                            targetFrameworkVersion,
                            stage));
                    });

                await OnResourceGeneratedAsync(resources, targetFrameworkVersion);

                UpdateMemCacheAndGetCachedValue(resources, targetFrameworkVersion);

                return resources;
            }
            finally
            {
                progress.GenerationEnded();
                _resourceGenerationThrottle.Release();
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error generating data connection resources for: {DataConnectionId}", dataConnection.Id);
            _ = eventBus.PublishAsync(new DataConnectionResourcesUpdateFailedEvent(dataConnection, targetFrameworkVersion, ex));
            throw;
        }
        finally
        {
            lck.Release();
        }
    }

    public void Dispose()
    {
        foreach (var lockKey in _resourceGenerationLocks.Keys)
        {
            if (_resourceGenerationLocks.TryRemove(lockKey, out var semaphore))
            {
                semaphore.Dispose();
            }
        }
    }
}
