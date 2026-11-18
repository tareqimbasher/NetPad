using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NetPad.Apps.Scripts;
using NetPad.Configuration;
using NetPad.Data;
using NetPad.DotNet;
using NetPad.Scripts;

namespace NetPad.Apps.Common.Tests.Scripts;

public sealed class FileSystemScriptRepositoryTests : IDisposable
{
    private const string MultiLineConfig =
        """
        {
          "config": {
            "kind": "Expression",
            "targetFrameworkVersion": "DotNet8"
          }
        }
        """;

    private readonly string _testRoot;
    private readonly string _scriptsDir;
    private readonly Settings _settings;
    private readonly ListLogger _logger = new();
    private readonly List<string> _restrictedPaths = [];

    public FileSystemScriptRepositoryTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "netpad-tests", Guid.NewGuid().ToString("N"));
        _scriptsDir = Path.Combine(_testRoot, "scripts");
        Directory.CreateDirectory(_scriptsDir);

        _settings = new Settings().SetScriptsDirectoryPath(_scriptsDir);
    }

    [Fact]
    public async Task GetSummariesAsync_Lists_Scripts_In_Root_And_Subfolders()
    {
        var rootId = WriteScript("Root.netpad");
        var nestedId = WriteScript(Path.Combine("Folder", "Nested", "Deep.netpad"));

        var summaries = await CreateRepository().GetSummariesAsync();

        Assert.Equal(2, summaries.Count);
        var root = Assert.Single(summaries, s => s.Id == rootId);
        Assert.Equal("Root", root.Name);
        Assert.Equal(Path.Combine(_scriptsDir, "Root.netpad"), root.Path);
        var nested = Assert.Single(summaries, s => s.Id == nestedId);
        Assert.Equal("Deep", nested.Name);
        Assert.Equal(Path.Combine(_scriptsDir, "Folder", "Nested", "Deep.netpad"), nested.Path);
    }

    [Fact]
    public async Task GetSummariesAsync_Skips_Hidden_Files_And_Folders()
    {
        var visibleId = WriteScript("Visible.netpad");
        WriteScript(Path.Combine(".hidden", "InHidden.netpad"));
        WriteScript(".HiddenFile.netpad");

        // A leading dot hides a file on Unix only
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(Path.Combine(_scriptsDir, ".hidden"), FileAttributes.Hidden | FileAttributes.Directory);
            File.SetAttributes(Path.Combine(_scriptsDir, ".HiddenFile.netpad"), FileAttributes.Hidden);
        }

        var summaries = await CreateRepository().GetSummariesAsync();

        Assert.Equal(visibleId, Assert.Single(summaries).Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid\n{}\n#Code\n")]
    [InlineData("<id>\nnot json\n#Code\n")]
    [InlineData("<id>\n{}\nx.Dump();")]
    [InlineData("<id>\n#Code\nx.Dump();")]
    [InlineData("<id>\n{\"config\":{\"references\":[{}]}}\n#Code\n")]
    public async Task GetSummariesAsync_Skips_Invalid_Script_And_Lists_The_Rest(string content)
    {
        var validId = WriteScript("Valid.netpad");
        WriteFile("Invalid.netpad", content.Replace("<id>", Guid.NewGuid().ToString()));

        var summaries = await CreateRepository().GetSummariesAsync();

        Assert.Equal(validId, Assert.Single(summaries).Id);
    }

    [Fact]
    public async Task GetSummariesAsync_Logs_One_Warning_Naming_The_Skipped_File()
    {
        WriteScript("Valid.netpad");
        var invalidPath = WriteFile("Invalid.netpad", "not-a-guid\n{}\n#Code\n");

        await CreateRepository().GetSummariesAsync();

        var entry = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains(invalidPath, entry.Message);
        Assert.Contains("Invalid or non-existent ID.", entry.Message);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task GetSummariesAsync_Lists_Script_With_Config_Spanning_Several_Lines()
    {
        var id = Guid.NewGuid();
        WriteFile("Pretty.netpad", $"{id}\n{MultiLineConfig}\n#Code\nx.Dump();");

        var summaries = await CreateRepository().GetSummariesAsync();

        var summary = Assert.Single(summaries);
        Assert.Equal(id, summary.Id);
        Assert.Equal(ScriptKind.Expression, summary.Kind);
        Assert.Equal(DotNetFrameworkVersion.DotNet8, summary.TargetFrameworkVersion);
    }

    [Fact]
    public async Task GetSummariesAsync_Skips_Unreadable_Subfolder()
    {
        if (OperatingSystem.IsWindows()) return;

        var validId = WriteScript("Valid.netpad");
        WriteScript(Path.Combine("Locked", "Hidden.netpad"));
        Restrict(Path.Combine(_scriptsDir, "Locked"));

        var summaries = await CreateRepository().GetSummariesAsync();

        Assert.Equal(validId, Assert.Single(summaries).Id);
    }

    [Fact]
    public async Task GetSummariesAsync_Skips_Unreadable_File()
    {
        if (OperatingSystem.IsWindows()) return;

        var validId = WriteScript("Valid.netpad");
        WriteScript("Unreadable.netpad");
        Restrict(Path.Combine(_scriptsDir, "Unreadable.netpad"));

        var summaries = await CreateRepository().GetSummariesAsync();

        Assert.Equal(validId, Assert.Single(summaries).Id);
    }

    [Fact]
    public async Task GetSummariesAsync_Skips_Dangling_Symlink()
    {
        if (OperatingSystem.IsWindows()) return;

        var validId = WriteScript("Valid.netpad");
        File.CreateSymbolicLink(Path.Combine(_scriptsDir, "Dangling.netpad"), Path.Combine(_testRoot, "missing.netpad"));

        var summaries = await CreateRepository().GetSummariesAsync();

        Assert.Equal(validId, Assert.Single(summaries).Id);
    }

    [Fact]
    public async Task GetSummariesAsync_Returns_Path_With_Colon_Unchanged()
    {
        if (OperatingSystem.IsWindows()) return;

        WriteScript("a:b.netpad");

        var summaries = await CreateRepository().GetSummariesAsync();

        var summary = Assert.Single(summaries);
        Assert.Equal(Path.Combine(_scriptsDir, "a:b.netpad"), summary.Path);
        Assert.Equal("a:b", summary.Name);
    }

    [Fact]
    public async Task GetSummariesAsync_Returns_Empty_List_When_Scripts_Folder_Is_Missing()
    {
        var repository = CreateRepository();
        Directory.Delete(_scriptsDir, true);

        var summaries = await repository.GetSummariesAsync();

        Assert.Empty(summaries);
    }

    [Fact]
    public async Task GetAsync_By_Id_Finds_Script_Beside_Unreadable_File()
    {
        if (OperatingSystem.IsWindows()) return;

        WriteScript("Unreadable.netpad");
        Restrict(Path.Combine(_scriptsDir, "Unreadable.netpad"));
        var id = WriteScript("Wanted.netpad");

        var script = await CreateRepository().GetAsync(id);

        Assert.NotNull(script);
        Assert.Equal(id, script.Id);
        Assert.Equal("Wanted", script.Name);
    }

    private FileSystemScriptRepository CreateRepository() =>
        new(
            _settings,
            new Mock<IDataConnectionRepository>().Object,
            new Mock<IDotNetInfo>().Object,
            _logger);

    private Guid WriteScript(string relativePath)
    {
        var script = new Script(
            Guid.NewGuid(),
            Script.GetNameFromPath(relativePath),
            new ScriptConfig(ScriptKind.Program, DotNetFrameworkVersion.DotNet8),
            "Console.WriteLine(\"hi\");");

        WriteFile(relativePath, ScriptSerializer.Serialize(script));
        return script.Id;
    }

    private string WriteFile(string relativePath, string content)
    {
        var path = Path.Combine(_scriptsDir, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    [UnsupportedOSPlatform("windows")]
    private void Restrict(string path)
    {
        _restrictedPaths.Add(path);
        File.SetUnixFileMode(path, UnixFileMode.None);
    }

    public void Dispose()
    {
        if (!OperatingSystem.IsWindows())
        {
            foreach (var path in _restrictedPaths)
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        if (Directory.Exists(_testRoot))
        {
            Directory.Delete(_testRoot, true);
        }
    }

    private sealed class ListLogger : ILogger<FileSystemScriptRepository>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) => NullLogger.Instance.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception), exception));
        }
    }
}
