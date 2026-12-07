using MediatR;
using Moq;
using NetPad.Apps.CQs;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.PostgreSql;
using NetPad.Data;
using NetPad.Data.Metadata;
using NetPad.Events;

namespace NetPad.Apps.Common.Tests.CQs;

public class SaveDatabaseServerCommandHandlerTests
{
    private readonly Guid _serverId = Guid.NewGuid();
    private readonly Mock<IDataConnectionRepository> _repository = new();
    private readonly Mock<IDataConnectionResourcesCache> _cache = new();
    private readonly SaveDatabaseServerCommand.Handler _handler;
    private readonly DatabaseConnection _retainedDatabase;

    public SaveDatabaseServerCommandHandlerTests()
    {
        var existingServer = CreateServer(host: "old-host");
        _retainedDatabase = existingServer.CreateDatabaseConnection("db");

        _repository.Setup(r => r.GetServerAsync(_serverId)).ReturnsAsync(existingServer);
        _repository.Setup(r => r.GetAllAsync()).ReturnsAsync([_retainedDatabase]);

        _handler = new SaveDatabaseServerCommand.Handler(
            _repository.Object,
            _cache.Object,
            Mock.Of<IMediator>(),
            new EventBus());
    }

    [Fact]
    public async Task Rename_DoesNotMarkResourcesOfRetainedDatabasesOutOfDate()
    {
        await _handler.Handle(
            new SaveDatabaseServerCommand(CreateServer(name: "New name", host: "old-host")),
            CancellationToken.None);

        _cache.Verify(c => c.InvalidateAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ChangedDetails_MarkResourcesOfRetainedDatabasesOutOfDate()
    {
        await _handler.Handle(new SaveDatabaseServerCommand(CreateServer(host: "new-host")), CancellationToken.None);

        _cache.Verify(c => c.InvalidateAsync(_retainedDatabase.Id), Times.Once);
    }

    private PostgreSqlDatabaseServerConnection CreateServer(string name = "Server", string host = "localhost")
    {
        return new PostgreSqlDatabaseServerConnection(_serverId, name)
        {
            Host = host,
            SelectedDatabaseNames = ["db"]
        };
    }
}
