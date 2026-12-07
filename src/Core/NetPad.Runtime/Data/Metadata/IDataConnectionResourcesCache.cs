using NetPad.DotNet;

namespace NetPad.Data.Metadata;

/// <summary>
/// A cache for generated data connection resources.
/// </summary>
public interface IDataConnectionResourcesCache
{
    /// <summary>
    /// Determines if data connection has cached resources for the target .NET framework version.
    /// </summary>
    Task<bool> HasCachedResourcesAsync(Guid dataConnectionId, DotNetFrameworkVersion targetFrameworkVersion);

    /// <summary>
    /// Gets a list of <see cref="DotNetFrameworkVersion"/>s that have cached resources for a data connection.
    /// </summary>
    /// <param name="dataConnectionId"></param>
    /// <returns></returns>
    Task<IList<DotNetFrameworkVersion>> GetCachedDotNetFrameworkVersions(Guid dataConnectionId);

    /// <summary>
    /// Marks the resources of a data connection as out of date: removes them for all .NET framework versions and
    /// publishes a <see cref="NetPad.Data.Events.DataConnectionResourcesInvalidatedEvent"/>. Resources are
    /// generated again the next time something uses the connection.
    /// </summary>
    /// <remarks>
    /// Does not wait for a load of the connection's resources that is in progress, such as a scaffold. When such a
    /// load ends, what it cached is removed and the event is published again.
    /// </remarks>
    Task InvalidateAsync(Guid dataConnectionId);

    /// <summary>
    /// Removes all cached resources for data connection, without telling the rest of the app.
    /// </summary>
    Task RemoveCachedResourcesAsync(Guid dataConnectionId);

    /// <summary>
    /// Gets resource assets needed to use data connection on the target .NET framework.
    /// </summary>
    /// <param name="dataConnection"></param>
    /// <param name="targetFrameworkVersion"></param>
    /// <param name="reportStage">
    /// Called synchronously, in order, with each setup stage this call waits on. A caller that joins a generation
    /// already in progress is first told the stage it joined at. It must return quickly and not block.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancels waiting for resources. It does not cancel a generation that has started.
    /// </param>
    Task<DataConnectionResources> GetResourcesAsync(
        DataConnection dataConnection,
        DotNetFrameworkVersion targetFrameworkVersion,
        Action<DataConnectionSetupStage>? reportStage = null,
        CancellationToken cancellationToken = default);
}
