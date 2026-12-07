using MediatR;
using NetPad.Data;
using NetPad.Data.Metadata;

namespace NetPad.Apps.CQs;

/// <summary>
/// Marks the resources of every database of a server as out of date. They are generated again the next time each
/// connection is used.
/// </summary>
public class RefreshDatabaseServerCommand(Guid serverId) : Command
{
    public Guid ServerId { get; } = serverId;

    public class Handler(
        IDataConnectionRepository dataConnectionRepository,
        IDataConnectionResourcesCache dataConnectionResourcesCache)
        : IRequestHandler<RefreshDatabaseServerCommand, Unit>
    {
        public async Task<Unit> Handle(RefreshDatabaseServerCommand request, CancellationToken cancellationToken)
        {
            var connections = (await dataConnectionRepository.GetAllAsync())
                .OfType<DatabaseConnection>()
                .Where(c => c.ServerId == request.ServerId);

            foreach (var connection in connections)
            {
                await dataConnectionResourcesCache.InvalidateAsync(connection.Id);
            }

            return Unit.Value;
        }
    }
}
