using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NetPad.Application;
using NetPad.Compilation;
using NetPad.Compilation.Scripts;
using NetPad.Compilation.Scripts.Dependencies;
using NetPad.Configuration;
using NetPad.Data;
using NetPad.Data.Events;
using NetPad.Data.Security;
using NetPad.DotNet;
using NetPad.DotNet.CodeAnalysis;
using NetPad.Events;
using NetPad.Exceptions;
using NetPad.ExecutionModel;
using NetPad.ExecutionModel.ClientServer;
using NetPad.ExecutionModel.ClientServer.ScriptHost;
using NetPad.IO;
using NetPad.IO.IPC.Stdio;
using NetPad.Presentation;
using NetPad.Scripts;

namespace NetPad.Runtime.Tests.ExecutionModel.ClientServer;

public class ClientServerScriptRunnerTests : IDisposable
{
    private static readonly TimeSpan _testTimeout = TimeSpan.FromSeconds(5);

    private readonly Script _script;
    private readonly Mock<IScriptDependencyResolver> _depResolver;
    private readonly Mock<IScriptCompiler> _compiler;
    private readonly Mock<IAppStatusMessagePublisher> _statusPublisher;
    private readonly Mock<IDotNetInfo> _dotNetInfo;
    private readonly EventBus _eventBus;
    private readonly Mock<IScriptHostProcessManager> _processManager;
    private readonly Mock<IScriptHostProcessManagerFactory> _processManagerFactory;
    private readonly CapturingOutputWriter _outputCapture;
    private readonly Settings _settings;

    // Signal that fires when the mock process manager's RunScript is called
    private TaskCompletionSource _runScriptCalled = new();

    public ClientServerScriptRunnerTests()
    {
        _script = ScriptTestHelper.CreateScript();
        _script.UpdateCode("Console.WriteLine(1);");

        _depResolver = new Mock<IScriptDependencyResolver>();
        _depResolver
            .Setup(r => r.GetDependenciesAsync(
                It.IsAny<Script>(),
                It.IsAny<Action<ScriptDependencyResolutionProgress>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScriptDependencies([], []));

        _compiler = new Mock<IScriptCompiler>();

        _statusPublisher = new Mock<IAppStatusMessagePublisher>();
        _statusPublisher
            .Setup(p => p.PublishTransientAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<AppStatusMessageSeverity>()))
            .Returns(Task.CompletedTask);
        _statusPublisher
            .Setup(p => p.PublishNoticeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<AppStatusMessageSeverity>()))
            .Returns(Task.CompletedTask);

        _dotNetInfo = new Mock<IDotNetInfo>();

        _eventBus = new EventBus();
        _settings = new Settings();

        _processManager = new Mock<IScriptHostProcessManager>();
        _processManager
            .Setup(pm => pm.RunScript(
                It.IsAny<Guid>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<FilePath>(),
                It.IsAny<string[]>()))
            .Callback(() => _runScriptCalled.TrySetResult());

        _processManagerFactory = new Mock<IScriptHostProcessManagerFactory>();
        _processManagerFactory
            .Setup(f => f.Create(
                It.IsAny<Script>(),
                It.IsAny<WorkingDirectory>(),
                It.IsAny<Action<StdioIpcGateway>>(),
                It.IsAny<Action<string>>(),
                It.IsAny<Action<string>>()))
            .Returns(_processManager.Object);

        _outputCapture = new CapturingOutputWriter();
    }

    private TestableScriptRunner CreateRunner(Script? script = null)
    {
        var runner = new TestableScriptRunner(
            script ?? _script,
            _depResolver.Object,
            _compiler.Object,
            _statusPublisher.Object,
            _dotNetInfo.Object,
            _eventBus,
            _settings,
            NullLogger<ClientServerScriptRunner>.Instance,
            _processManagerFactory.Object);

        runner.AddOutput(_outputCapture);
        return runner;
    }

    /// <summary>
    /// Waits for the background Task.Run to reach the point where RunScript is called,
    /// then resets the signal for the next run.
    /// </summary>
    private async Task WaitForRunScriptCalled()
    {
        await _runScriptCalled.Task.WaitAsync(_testTimeout);
        _runScriptCalled = new TaskCompletionSource();
    }

    /// <summary>
    /// Starts a run, waits for it to reach the process manager, then stops it.
    /// Returns after the run is fully stopped.
    /// </summary>
    private async Task RunAndStop(ClientServerScriptRunner runner)
    {
        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();
        await runner.StopScriptAsync();
    }

    private void SetupCompilationSuccess()
    {
        var parsingResult = new CodeParsingResult(
            new SourceCode(new Code("user code")),
            new SourceCode(new Code("bootstrapper")),
            null);

        var compilationResult = new CompilationResult(
            true,
            new AssemblyName("TestScript"),
            "TestScript.dll",
            [0x00],
            ImmutableArray<Diagnostic>.Empty);

        _compiler
            .Setup(c => c.ParseAndCompile(
                It.IsAny<string>(),
                It.IsAny<Script>(),
                It.IsAny<ScriptDependencies>(),
                It.IsAny<CancellationToken>()))
            .Returns(new ParseAndCompileResult(parsingResult, compilationResult));
    }

    private void SetupCompilationFailure()
    {
        var parsingResult = new CodeParsingResult(
            new SourceCode(new Code("bad code")),
            new SourceCode(new Code("bootstrapper")),
            null);

        var compilationResult = new CompilationResult(
            false,
            new AssemblyName("TestScript"),
            "TestScript.dll",
            [],
            ImmutableArray<Diagnostic>.Empty);

        _compiler
            .Setup(c => c.ParseAndCompile(
                It.IsAny<string>(),
                It.IsAny<Script>(),
                It.IsAny<ScriptDependencies>(),
                It.IsAny<CancellationToken>()))
            .Returns(new ParseAndCompileResult(parsingResult, compilationResult));
    }

    public void Dispose()
    {
    }

    #region Compilation Failure

    [Fact]
    public async Task CompilationFailure_ReturnsRunAttemptFailure()
    {
        SetupCompilationFailure();
        using var runner = CreateRunner();

        var result = await runner.RunScriptAsync(new RunOptions());

        Assert.False(result.IsRunAttemptSuccessful);
    }

    [Fact]
    public async Task CompilationFailure_NeverCallsProcessManager()
    {
        SetupCompilationFailure();
        using var runner = CreateRunner();

        await runner.RunScriptAsync(new RunOptions());

        _processManager.Verify(
            pm => pm.RunScript(
                It.IsAny<Guid>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<FilePath>(),
                It.IsAny<string[]>()),
            Times.Never);
    }

    [Fact]
    public async Task CompilationFailure_WritesErrorOutput()
    {
        SetupCompilationFailure();
        using var runner = CreateRunner();

        await runner.RunScriptAsync(new RunOptions());

        Assert.Contains(_outputCapture.Writes, o => o is ScriptOutput { Kind: ScriptOutputKind.Error });
    }

    #endregion

    #region Script-Host Cannot Start

    [Fact]
    public async Task ScriptHostCannotStart_ReturnsRunAttemptFailure()
    {
        SetupCompilationSuccess();
        PreventScriptHostFromStarting();
        using var runner = CreateRunner();

        var result = await runner.RunScriptAsync(new RunOptions()).WaitAsync(_testTimeout);

        Assert.False(result.IsRunAttemptSuccessful);
    }

    [Fact]
    public async Task ScriptHostCannotStart_FailsBeforeGatheringDependencies()
    {
        SetupCompilationSuccess();
        PreventScriptHostFromStarting();
        using var runner = CreateRunner();

        await runner.RunScriptAsync(new RunOptions()).WaitAsync(_testTimeout);

        _depResolver.Verify(
            r => r.GetDependenciesAsync(
                It.IsAny<Script>(),
                It.IsAny<Action<ScriptDependencyResolutionProgress>?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        _processManager.Verify(
            pm => pm.RunScript(
                It.IsAny<Guid>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<FilePath>(),
                It.IsAny<string[]>()),
            Times.Never);
    }

    [Fact]
    public async Task ScriptHostCannotStart_WritesTheReasonAsErrorOutput()
    {
        SetupCompilationSuccess();
        PreventScriptHostFromStarting("Cannot run script: a runtime is missing.");
        using var runner = CreateRunner();

        await runner.RunScriptAsync(new RunOptions()).WaitAsync(_testTimeout);

        var error = Assert.Single(_outputCapture.Writes.OfType<ScriptOutput>(), o => o.Kind == ScriptOutputKind.Error);
        Assert.Equal("Cannot run script: a runtime is missing.", error.Body);
    }

    [Fact]
    public async Task ScriptHostCannotStart_PublishesCouldNotRunNotice()
    {
        SetupCompilationSuccess();
        PreventScriptHostFromStarting();
        using var runner = CreateRunner();

        await runner.RunScriptAsync(new RunOptions()).WaitAsync(_testTimeout);

        _statusPublisher.Verify(
            p => p.PublishNoticeAsync(_script.Id, "Could not run script", AppStatusMessageSeverity.Error),
            Times.Once);
    }

    private void PreventScriptHostFromStarting(string reason = "Cannot run script.")
    {
        _processManager.Setup(pm => pm.EnsureCanStart()).Throws(new CannotRunScriptException(reason));
    }

    #endregion

    #region Successful Run

    [Fact]
    public async Task SuccessfulCompilation_CallsProcessManagerRunScript()
    {
        SetupCompilationSuccess();
        using var runner = CreateRunner();

        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        _processManager.Verify(
            pm => pm.RunScript(
                It.IsAny<Guid>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<DirectoryPath>(),
                It.IsAny<FilePath>(),
                It.IsAny<string[]>()),
            Times.Once);

        await runner.StopScriptAsync();
    }

    [Fact]
    public async Task Compilation_UsesDependenciesReturnedByResolver()
    {
        SetupCompilationSuccess();
        var dependencies = new ScriptDependencies([], []);
        _depResolver
            .Setup(r => r.GetDependenciesAsync(
                It.IsAny<Script>(),
                It.IsAny<Action<ScriptDependencyResolutionProgress>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(dependencies);
        using var runner = CreateRunner();

        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        _compiler.Verify(
            c => c.ParseAndCompile(
                It.IsAny<string>(),
                It.IsAny<Script>(),
                It.Is<ScriptDependencies>(d => ReferenceEquals(d, dependencies)),
                It.IsAny<CancellationToken>()),
            Times.Once);

        await runner.StopScriptAsync();
    }

    #endregion

    #region Already Running Guard

    [Fact]
    public async Task RunWhileAlreadyRunning_ReturnsSameTask()
    {
        SetupCompilationSuccess();
        using var runner = CreateRunner();

        var task1 = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        var task2 = runner.RunScriptAsync(new RunOptions());

        Assert.Same(task1, task2);

        await runner.StopScriptAsync();
    }

    #endregion

    #region Cancellation

    [Fact]
    public async Task StopScript_ReturnsRunCancelled()
    {
        SetupCompilationSuccess();
        using var runner = CreateRunner();

        var runTask = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        await runner.StopScriptAsync();
        var result = await runTask;

        Assert.True(result.IsRunCancelled);
    }

    #endregion

    #region Script-Host Restart

    [Fact]
    public async Task AfterUserStop_NextRunRestartsScriptHost()
    {
        SetupCompilationSuccess();
        using var runner = CreateRunner();

        // First run, then stop
        await RunAndStop(runner);

        // Reset mock to track calls from second run only
        _processManager.Invocations.Clear();

        // Second run: should restart because user requested stop
        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        _processManager.Verify(pm => pm.StopScriptHost(), Times.Once);

        await runner.StopScriptAsync();
    }

    [Fact]
    public void HasScriptChangedEnoughToRestartScriptHost_DetectsFrameworkChange()
    {
        var script = ScriptTestHelper.CreateScript(frameworkVersion: DotNetFrameworkVersion.DotNet9);
        var run = new ScriptRun(script);

        script.Config.SetTargetFrameworkVersion(DotNetFrameworkVersion.DotNet8);

        Assert.True(run.HasScriptChangedEnoughToRestartScriptHost(script));
        run.Dispose();
    }

    [Fact]
    public void HasScriptChangedEnoughToRestartScriptHost_DetectsDataConnectionChange()
    {
        var script = ScriptTestHelper.CreateScript();
        var dataConnection = CreateMockDataConnection();
        script.SetDataConnection(dataConnection);
        var run = new ScriptRun(script);

        script.SetDataConnection(null);

        Assert.True(run.HasScriptChangedEnoughToRestartScriptHost(script));
        run.Dispose();
    }

    #endregion

    #region Cache Invalidation

    [Fact]
    public async Task DataConnectionResourcesUpdating_InvalidatesCacheAndRecompilesOnNextRun()
    {
        SetupCompilationSuccess();
        var dataConnection = CreateMockDataConnection();
        _script.SetDataConnection(dataConnection);
        using var runner = CreateRunner();

        // First run, then stop
        await RunAndStop(runner);

        // Publish event that simulates data connection resources changing
        await _eventBus.PublishAsync(
            new DataConnectionResourcesUpdatingEvent(dataConnection, DotNetFrameworkVersion.DotNet9));

        _compiler.Invocations.Clear();

        // Second run: should recompile (cache was invalidated)
        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        _compiler.Verify(
            c => c.ParseAndCompile(
                It.IsAny<string>(),
                It.IsAny<Script>(),
                It.IsAny<ScriptDependencies>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        await runner.StopScriptAsync();
    }

    [Fact]
    public async Task DataConnectionResourcesInvalidated_InvalidatesCacheAndRecompilesOnNextRun()
    {
        SetupCompilationSuccess();
        var dataConnection = CreateMockDataConnection();
        _script.SetDataConnection(dataConnection);
        using var runner = CreateRunner();

        await RunAndStop(runner);

        await _eventBus.PublishAsync(new DataConnectionResourcesInvalidatedEvent(dataConnection.Id));

        _compiler.Invocations.Clear();

        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        _compiler.Verify(
            c => c.ParseAndCompile(
                It.IsAny<string>(),
                It.IsAny<Script>(),
                It.IsAny<ScriptDependencies>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        await runner.StopScriptAsync();
    }

    [Fact]
    public async Task CompilationCacheHit_SkipsRecompilation()
    {
        SetupCompilationSuccess();
        using var runner = CreateRunner();

        // First run: compiles
        await RunAndStop(runner);

        _compiler.Invocations.Clear();

        // Second run with same code: should use cache
        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        _compiler.Verify(
            c => c.ParseAndCompile(
                It.IsAny<string>(),
                It.IsAny<Script>(),
                It.IsAny<ScriptDependencies>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        await runner.StopScriptAsync();
    }

    #endregion

    #region Dependency Resolution Status

    [Fact]
    public async Task DependencyResolutionProgress_ShownInOrder_BeforeCompiling()
    {
        SetupCompilationSuccess();
        var messages = CaptureTransientStatusMessages();
        SetupDependencyResolutionProgress(
            new ScriptDependencyResolutionProgress.SettingUpDataConnection(DataConnectionSetupStage.Scaffolding),
            new ScriptDependencyResolutionProgress.SettingUpDataConnection(DataConnectionSetupStage.Compiling),
            new ScriptDependencyResolutionProgress.LoadingReferenceAssets());
        using var runner = CreateRunner();

        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        Assert.Equal(
            [
                (_script.Id, "Gathering dependencies..."),
                (_script.Id, "Scaffolding database..."),
                (_script.Id, "Compiling data context..."),
                (_script.Id, "Gathering dependencies..."),
                (_script.Id, "Compiling..."),
            ],
            messages.TakeWhile(m => m.Text != "Preparing..."));

        await runner.StopScriptAsync();
    }

    [Fact]
    public async Task DependencyResolutionProgress_AfterRunIsStopped_NotShown()
    {
        SetupCompilationSuccess();
        var messages = CaptureTransientStatusMessages();
        Action<ScriptDependencyResolutionProgress>? capturedReportProgress = null;
        var resolverCalled = new TaskCompletionSource();
        var releaseResolver = new TaskCompletionSource();
        _depResolver
            .Setup(r => r.GetDependenciesAsync(
                It.IsAny<Script>(),
                It.IsAny<Action<ScriptDependencyResolutionProgress>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(async (
                Script _,
                Action<ScriptDependencyResolutionProgress>? reportProgress,
                CancellationToken _) =>
            {
                capturedReportProgress = reportProgress;
                resolverCalled.SetResult();
                await releaseResolver.Task;
                return new ScriptDependencies([], []);
            });
        using var runner = CreateRunner();

        var runTask = runner.RunScriptAsync(new RunOptions());
        await resolverCalled.Task.WaitAsync(_testTimeout);
        await runner.StopScriptAsync();
        capturedReportProgress!(
            new ScriptDependencyResolutionProgress.SettingUpDataConnection(DataConnectionSetupStage.Compiling));
        capturedReportProgress(new ScriptDependencyResolutionProgress.LoadingReferenceAssets());
        releaseResolver.SetResult();
        await runTask.WaitAsync(_testTimeout);

        Assert.DoesNotContain(messages, m => m.Text == "Compiling data context...");
        Assert.Equal("Stopped", messages.Last().Text);
    }

    [Fact]
    public async Task DependencyResolutionWithoutProgress_GatheringDependenciesThenCompilingShown()
    {
        SetupCompilationSuccess();
        var messages = CaptureTransientStatusMessages();
        using var runner = CreateRunner();

        _ = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();

        Assert.Equal(
            [
                (_script.Id, "Gathering dependencies..."),
                (_script.Id, "Compiling..."),
            ],
            messages.TakeWhile(m => m.Text != "Preparing..."));

        await runner.StopScriptAsync();
    }

    [Fact]
    public async Task RunStartedWhileStoppedRunIsInSetup_StoppedRunSetupReturning_DoesNotAffectNewRun()
    {
        SetupCompilationSuccess();
        var (firstSetupStarted, releaseFirstSetup) = BlockFirstDependencyResolution(failAfterRelease: false);
        using var runner = CreateRunner();

        _ = runner.RunScriptAsync(new RunOptions());
        await firstSetupStarted.WaitAsync(_testTimeout);
        await runner.StopScriptAsync();
        var secondRunTask = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();
        releaseFirstSetup.SetResult();

        Assert.False(secondRunTask.IsCompleted);
        _statusPublisher.Verify(
            p => p.PublishNoticeAsync(It.IsAny<Guid>(), "Could not run script", It.IsAny<AppStatusMessageSeverity>()),
            Times.Never);

        await runner.StopScriptAsync();
    }

    [Fact]
    public async Task RunStartedWhileStoppedRunIsInSetup_StoppedRunSetupFailing_DoesNotAffectNewRun()
    {
        SetupCompilationSuccess();
        var (firstSetupStarted, releaseFirstSetup) = BlockFirstDependencyResolution(failAfterRelease: true);
        using var runner = CreateRunner();

        _ = runner.RunScriptAsync(new RunOptions());
        await firstSetupStarted.WaitAsync(_testTimeout);
        await runner.StopScriptAsync();
        var secondRunTask = runner.RunScriptAsync(new RunOptions());
        await WaitForRunScriptCalled();
        releaseFirstSetup.SetResult();

        Assert.False(secondRunTask.IsCompleted);
        _statusPublisher.Verify(
            p => p.PublishNoticeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<AppStatusMessageSeverity>()),
            Times.Never);
        Assert.DoesNotContain(_outputCapture.Writes, o => o is ScriptOutput { Kind: ScriptOutputKind.Error });

        await runner.StopScriptAsync();
    }

    /// <summary>
    /// Makes the first run's dependency resolution wait until released, then return or throw. Later runs' resolutions
    /// return at once.
    /// </summary>
    private (Task FirstSetupStarted, TaskCompletionSource ReleaseFirstSetup) BlockFirstDependencyResolution(
        bool failAfterRelease)
    {
        var firstSetupStarted = new TaskCompletionSource();
        var releaseFirstSetup = new TaskCompletionSource();
        var calls = 0;

        _depResolver
            .Setup(r => r.GetDependenciesAsync(
                It.IsAny<Script>(),
                It.IsAny<Action<ScriptDependencyResolutionProgress>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(async (Script _, Action<ScriptDependencyResolutionProgress>? _, CancellationToken _) =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    firstSetupStarted.SetResult();
                    await releaseFirstSetup.Task;

                    if (failAfterRelease)
                    {
                        throw new InvalidOperationException("Dependency resolution failed");
                    }
                }

                return new ScriptDependencies([], []);
            });

        return (firstSetupStarted.Task, releaseFirstSetup);
    }

    private void SetupDependencyResolutionProgress(params ScriptDependencyResolutionProgress[] reports)
    {
        _depResolver
            .Setup(r => r.GetDependenciesAsync(
                It.IsAny<Script>(),
                It.IsAny<Action<ScriptDependencyResolutionProgress>?>(),
                It.IsAny<CancellationToken>()))
            .Callback((Script _, Action<ScriptDependencyResolutionProgress>? reportProgress, CancellationToken _) =>
            {
                foreach (var report in reports)
                {
                    reportProgress?.Invoke(report);
                }
            })
            .ReturnsAsync(new ScriptDependencies([], []));
    }

    private ConcurrentQueue<(Guid ScriptId, string Text)> CaptureTransientStatusMessages()
    {
        var messages = new ConcurrentQueue<(Guid ScriptId, string Text)>();
        _statusPublisher
            .Setup(p => p.PublishTransientAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<AppStatusMessageSeverity>()))
            .Callback((Guid scriptId, string text, AppStatusMessageSeverity _) => messages.Enqueue((scriptId, text)))
            .Returns(Task.CompletedTask);
        return messages;
    }

    #endregion

    #region CorrectUncaughtExceptionStackTraceLineNumber

    [Fact]
    public void LineCorrection_AdjustsLineNumbers()
    {
        var input = "Unhandled exception. System.Exception: error\n   at Program.Main() :line 15";

        var result = ClientServerScriptRunner.CorrectUncaughtExceptionStackTraceLineNumber(input, 10);

        Assert.Contains(":line5", result);
        Assert.DoesNotContain(":line 15", result);
    }

    [Fact]
    public void LineCorrection_MultipleLines_CorrectsBoth()
    {
        var input = "   at Foo() :line 20\n   at Bar() :line 30";

        var result = ClientServerScriptRunner.CorrectUncaughtExceptionStackTraceLineNumber(input, 5);

        Assert.Contains(":line15", result);
        Assert.Contains(":line25", result);
    }

    #endregion

    #region Helpers

    private static DataConnection CreateMockDataConnection()
    {
        var mock = new Mock<DataConnection>(Guid.NewGuid(), "TestDb", DataConnectionType.PostgreSQL)
        {
            CallBase = true
        };
        mock.Setup(x => x.TestConnectionAsync(It.IsAny<IDataConnectionPasswordProtector>()))
            .ReturnsAsync(DataConnectionTestResult.Succeeded(null));
        return mock.Object;
    }

    /// <summary>
    /// Subclass that overrides filesystem deployment methods to no-op.
    /// </summary>
    private class TestableScriptRunner(
        Script script,
        IScriptDependencyResolver scriptDependencyResolver,
        IScriptCompiler scriptCompiler,
        IAppStatusMessagePublisher appStatusMessagePublisher,
        IDotNetInfo dotNetInfo,
        IEventBus eventBus,
        Settings settings,
        ILogger<ClientServerScriptRunner> logger,
        IScriptHostProcessManagerFactory scriptHostProcessManagerFactory)
        : ClientServerScriptRunner(
            script, scriptDependencyResolver, scriptCompiler, appStatusMessagePublisher,
            dotNetInfo, eventBus, settings, logger, scriptHostProcessManagerFactory)
    {
        protected override void DeployScriptHostExecutable(WorkingDirectory workingDirectory) { }

        protected override Task DeploySharedDependenciesAsync(
            WorkingDirectory workingDirectory, ScriptDependencies dependencies) => Task.CompletedTask;

        protected override Task<(DirectoryPath, FilePath)> DeployScriptDependenciesAsync(
            byte[] scriptAssembly, ScriptDependencies dependencies)
            => Task.FromResult<(DirectoryPath, FilePath)>((
                new DirectoryPath(Path.GetTempPath()),
                new FilePath(Path.Combine(Path.GetTempPath(), "test-script.dll"))));

        protected override Task WriteScriptConfigAsync(DirectoryPath scriptDeployDir) => Task.CompletedTask;
    }

    private class CapturingOutputWriter : IOutputWriter<object>
    {
        public ConcurrentBag<object> Writes { get; } = [];

        public Task WriteAsync(object? output, string? title = null, CancellationToken cancellationToken = default)
        {
            if (output != null) Writes.Add(output);
            return Task.CompletedTask;
        }
    }

    #endregion
}
