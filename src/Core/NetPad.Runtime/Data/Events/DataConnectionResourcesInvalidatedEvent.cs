using NetPad.Events;

namespace NetPad.Data.Events;

/// <summary>
/// Published when a data connection's cached resources are out of date and were removed.
/// </summary>
public class DataConnectionResourcesInvalidatedEvent(Guid dataConnectionId) : IEvent
{
    public Guid DataConnectionId { get; } = dataConnectionId;
}
