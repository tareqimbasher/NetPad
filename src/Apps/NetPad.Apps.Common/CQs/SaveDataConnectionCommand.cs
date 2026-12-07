using MediatR;
using NetPad.Data;
using NetPad.Data.Events;
using NetPad.Data.Metadata;
using NetPad.Events;

namespace NetPad.Apps.CQs;

public class SaveDataConnectionCommand(DataConnection connection) : Command
{
    public DataConnection Connection { get; } = connection;

    public class Handler(
        IDataConnectionRepository dataConnectionRepository,
        IDataConnectionResourcesCache dataConnectionResourcesCache,
        IMediator mediator,
        IEventBus eventBus)
        : IRequestHandler<SaveDataConnectionCommand, Unit>
    {
        public async Task<Unit> Handle(SaveDataConnectionCommand request, CancellationToken cancellationToken)
        {
            if (request.Connection.Id == default)
            {
                throw new InvalidOperationException("Data connection cannot have a null or empty ID");
            }

            var updated = request.Connection;
            var existing = await dataConnectionRepository.GetAsync(request.Connection.Id);

            await dataConnectionRepository.SaveAsync(updated);

            await eventBus.PublishAsync(new DataConnectionSavedEvent(updated));

            // Read back, because the repository attaches the server to a connection that belongs to one
            var saved = await dataConnectionRepository.GetAsync(updated.Id) ?? updated;
            await mediator.Send(new UpdateDataConnectionInOpenScriptsCommand(saved), cancellationToken);

            if (existing != null && DetailsChanged(existing, saved))
            {
                await dataConnectionResourcesCache.InvalidateAsync(updated.Id);
            }

            return Unit.Value;
        }

        private static readonly HashSet<string> _propertiesThatDoNotAffectResources =
        [
            nameof(DataConnection.Name),
            nameof(DatabaseConnection.ContainsProductionData),
            nameof(DatabaseConnection.Server),
        ];

        private static bool DetailsChanged(DataConnection existing, DataConnection updated)
        {
            if (existing.GetType() != updated.GetType())
            {
                return true;
            }

            return PropertyChangeDetector.HasChanges(existing, updated, _propertiesThatDoNotAffectResources);
        }
    }
}
