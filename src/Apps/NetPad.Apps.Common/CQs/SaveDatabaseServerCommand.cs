using MediatR;
using NetPad.Data;
using NetPad.Data.Events;
using NetPad.Data.Metadata;
using NetPad.Events;

namespace NetPad.Apps.CQs;

public class SaveDatabaseServerCommand(DatabaseServerConnection server) : Command
{
    public DatabaseServerConnection Server { get; } = server;

    public class Handler(
        IDataConnectionRepository dataConnectionRepository,
        IDataConnectionResourcesCache dataConnectionResourcesCache,
        IMediator mediator,
        IEventBus eventBus)
        : IRequestHandler<SaveDatabaseServerCommand, Unit>
    {
        private static readonly HashSet<string> _propertiesThatDoNotAffectResources =
        [
            nameof(DatabaseServerConnection.Name),
            nameof(DatabaseServerConnection.ContainsProductionData),
            nameof(DatabaseServerConnection.SelectedDatabaseNames),
        ];

        public async Task<Unit> Handle(SaveDatabaseServerCommand request, CancellationToken cancellationToken)
        {
            var server = request.Server;

            if (server.Id == Guid.Empty)
            {
                throw new InvalidOperationException("Database server connection cannot have a null or empty ID.");
            }

            var existingServer = await dataConnectionRepository.GetServerAsync(server.Id);
            bool connectionDetailsChanged = existingServer != null
                                            && PropertyChangeDetector.HasChanges(existingServer, server,
                                                _propertiesThatDoNotAffectResources);

            // Get existing connections attached to this server
            var allConnections = (await dataConnectionRepository.GetAllAsync())
                .OfType<DatabaseConnection>()
                .Where(c => c.ServerId == server.Id)
                .ToList();

            var existingDbNames = allConnections
                .Select(c => c.DatabaseName)
                .Where(n => n != null)
                .Cast<string>()
                .ToHashSet();

            var selectedDbNames = server.SelectedDatabaseNames;

            // Determine which databases were added and removed
            var added = selectedDbNames.Except(existingDbNames).ToList();
            var removed = existingDbNames.Except(selectedDbNames).ToList();

            // Save the server first
            await dataConnectionRepository.SaveServerAsync(server);

            // Delete connections for removed databases
            foreach (var dbName in removed)
            {
                var connection = allConnections.FirstOrDefault(c => c.DatabaseName == dbName);
                if (connection != null)
                {
                    await mediator.Send(new DeleteDataConnectionCommand(connection.Id), cancellationToken);
                }
            }

            // Create connections for newly added databases
            foreach (var dbName in added)
            {
                var connection = server.CreateDatabaseConnection(dbName);
                await mediator.Send(new SaveDataConnectionCommand(connection), cancellationToken);
            }

            var retainedIds = allConnections
                .Where(c => c.DatabaseName != null && !removed.Contains(c.DatabaseName))
                .Select(c => c.Id)
                .ToHashSet();

            // Read again, so each connection comes with the server as it was just saved
            var retained = (await dataConnectionRepository.GetAllAsync())
                .Where(c => retainedIds.Contains(c.Id));

            foreach (var connection in retained)
            {
                await mediator.Send(new UpdateDataConnectionInOpenScriptsCommand(connection), cancellationToken);

                if (connectionDetailsChanged)
                {
                    await dataConnectionResourcesCache.InvalidateAsync(connection.Id);
                }
            }

            await eventBus.PublishAsync(new DatabaseServerSavedEvent(server));

            return Unit.Value;
        }
    }
}
