using MediatR;
using NetPad.Data.Metadata;

namespace NetPad.Apps.CQs;

/// <summary>
/// Marks a data connection's resources as out of date. They are generated again the next time the connection is used.
/// </summary>
public class RefreshDataConnectionCommand(Guid id) : Command
{
    public Guid ConnectionId { get; } = id;

    public class Handler(IDataConnectionResourcesCache dataConnectionResourcesCache)
        : IRequestHandler<RefreshDataConnectionCommand, Unit>
    {
        public async Task<Unit> Handle(RefreshDataConnectionCommand request, CancellationToken cancellationToken)
        {
            await dataConnectionResourcesCache.InvalidateAsync(request.ConnectionId);
            return Unit.Value;
        }
    }
}
