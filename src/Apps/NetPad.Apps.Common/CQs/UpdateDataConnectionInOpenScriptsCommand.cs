using MediatR;
using NetPad.Data;
using NetPad.Sessions;

namespace NetPad.Apps.CQs;

/// <summary>
/// Gives every open script that uses a data connection the connection as it was just saved.
/// </summary>
/// <remarks>
/// An open script holds its own copy of its connection, which a save does not change. Without this, the script
/// keeps running and scaffolding with the connection's details from before the save.
/// </remarks>
public class UpdateDataConnectionInOpenScriptsCommand(DataConnection connection) : Command
{
    public DataConnection Connection { get; } = connection;

    public class Handler(ISession session) : IRequestHandler<UpdateDataConnectionInOpenScriptsCommand, Unit>
    {
        public Task<Unit> Handle(UpdateDataConnectionInOpenScriptsCommand request, CancellationToken cancellationToken)
        {
            var connection = request.Connection;

            foreach (var environment in session.GetOpened())
            {
                if (environment.Script.DataConnection?.Id == connection.Id)
                {
                    environment.Script.SetDataConnection(connection);
                }
            }

            return Task.FromResult(Unit.Value);
        }
    }
}
