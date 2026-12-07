using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NetPad.Apps.CQs;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.PostgreSql;
using NetPad.Common;
using NetPad.Data;
using NetPad.Data.Metadata;
using NetPad.Events;
using NetPad.ExecutionModel;
using NetPad.Scripts;
using NetPad.Sessions;

namespace NetPad.Apps.Common.Tests.CQs;

public class SaveDataConnectionCommandHandlerTests
{
    private readonly Guid _connectionId = Guid.NewGuid();
    private readonly EventBus _eventBus = new();
    private readonly Mock<IDataConnectionRepository> _repository = new();
    private readonly Mock<IDataConnectionResourcesCache> _cache = new();
    private readonly List<ScriptEnvironment> _openEnvironments = [];
    private readonly ServiceProvider _serviceProvider;
    private readonly SaveDataConnectionCommand.Handler _handler;
    private DataConnection? _stored;

    public SaveDataConnectionCommandHandlerTests()
    {
        _repository.Setup(r => r.GetAsync(_connectionId)).ReturnsAsync(() => _stored);
        _repository.Setup(r => r.SaveAsync(It.IsAny<DataConnection>())).Callback<DataConnection>(c => _stored = c);

        var session = new Mock<ISession>();
        session.Setup(s => s.GetOpened()).Returns(() => _openEnvironments.ToList());

        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<UpdateDataConnectionInOpenScriptsCommand>(), It.IsAny<CancellationToken>()))
            .Returns((UpdateDataConnectionInOpenScriptsCommand command, CancellationToken ct) =>
                new UpdateDataConnectionInOpenScriptsCommand.Handler(session.Object).Handle(command, ct));

        var services = new ServiceCollection();
        services.AddSingleton<IEventBus>(_eventBus);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Mock.Of<IScriptRunnerFactory>(f =>
            f.CreateRunner(It.IsAny<Script>()) == Mock.Of<IScriptRunner>()));
        _serviceProvider = services.BuildServiceProvider();

        _handler = new SaveDataConnectionCommand.Handler(_repository.Object, _cache.Object, mediator.Object, _eventBus);
    }

    [Fact]
    public async Task OpenScriptThatUsesTheConnection_HoldsTheSavedConnection()
    {
        _stored = CreateConnection(host: "old-host");
        var script = OpenScriptWith(_stored);
        var saved = CreateConnection(host: "new-host");

        await _handler.Handle(new SaveDataConnectionCommand(saved), CancellationToken.None);

        Assert.Same(saved, script.DataConnection);
    }

    [Fact]
    public async Task Rename_DoesNotMarkResourcesOutOfDate()
    {
        _stored = CreateConnection(name: "Old name");

        await _handler.Handle(new SaveDataConnectionCommand(CreateConnection(name: "New name")), CancellationToken.None);

        _cache.Verify(c => c.InvalidateAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task ChangedDetails_MarkResourcesOutOfDate()
    {
        _stored = CreateConnection(host: "old-host");

        await _handler.Handle(new SaveDataConnectionCommand(CreateConnection(host: "new-host")), CancellationToken.None);

        _cache.Verify(c => c.InvalidateAsync(_connectionId), Times.Once);
    }

    [Fact]
    public async Task NewConnection_DoesNotMarkResourcesOutOfDate()
    {
        await _handler.Handle(new SaveDataConnectionCommand(CreateConnection()), CancellationToken.None);

        _cache.Verify(c => c.InvalidateAsync(It.IsAny<Guid>()), Times.Never);
    }

    private PostgreSqlDatabaseConnection CreateConnection(string name = "Connection", string host = "localhost")
    {
        return new PostgreSqlDatabaseConnection(_connectionId, name) { Host = host, DatabaseName = "db" };
    }

    private Script OpenScriptWith(DataConnection connection)
    {
        var script = new Script(
            Guid.NewGuid(),
            "Script",
            new ScriptConfig(ScriptKind.Program, GlobalConsts.AppDotNetFrameworkVersion));
        script.SetDataConnection(connection);
        _openEnvironments.Add(new ScriptEnvironment(script, _serviceProvider.CreateScope()));
        return script;
    }
}
