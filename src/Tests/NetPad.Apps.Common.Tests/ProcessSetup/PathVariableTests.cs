using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging.Abstractions;
using NetPad.Apps.ProcessSetup;

namespace NetPad.Apps.Common.Tests.ProcessSetup;

public class PathVariableTests
{
    private const string Marker = "__MARKER__";

    [Fact]
    public void Finds_The_Value_Between_Markers_Despite_Noise_Before_And_After()
    {
        var output = $"Welcome!\nLast login: today\n{Marker}\n/a/bin:/b/bin\n{Marker}\nGoodbye\n";

        Assert.Equal("/a/bin:/b/bin", PathVariable.FindValueBetweenMarkers(output, Marker));
    }

    [Fact]
    public void Finds_The_Value_Between_Markers_In_Output_With_Windows_Line_Endings()
    {
        var output = $"noise\r\n{Marker}\r\n/a/bin\r\n{Marker}\r\n";

        Assert.Equal("/a/bin", PathVariable.FindValueBetweenMarkers(output, Marker));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/a/bin:/b/bin")]
    [InlineData("__MARKER__\n/a/bin")]
    [InlineData("__MARKER__\n__MARKER__")]
    [InlineData("__MARKER__\n\n__MARKER__")]
    [InlineData("__MARKER__\n/a/bin\n/b/bin\n__MARKER__")]
    [InlineData("echo __MARKER__; printenv PATH; echo __MARKER__")]
    public void Finds_No_Value_Without_A_Single_Line_Between_Two_Markers(string output)
    {
        Assert.Null(PathVariable.FindValueBetweenMarkers(output, Marker));
    }

    [Fact]
    public void Merge_Puts_Shell_Folders_First_Then_The_Current_Folders_The_Shell_Lacks()
    {
        var merged = PathVariable.Merge("/opt/homebrew/bin:/usr/bin:/bin", "/usr/bin:/bin:/usr/sbin:/app/tools");

        Assert.Equal("/opt/homebrew/bin:/usr/bin:/bin:/usr/sbin:/app/tools", merged);
    }

    [Fact]
    public void Merge_Drops_Duplicates_And_Empty_Entries()
    {
        var merged = PathVariable.Merge("/a::/b:/a:", ":/b:/c::/c");

        Assert.Equal("/a:/b:/c", merged);
    }

    [Fact]
    public void Merge_Keeps_The_Shell_Folders_When_There_Is_No_Current_Path()
    {
        Assert.Equal("/a:/b", PathVariable.Merge("/a:/b", null));
    }

    [Fact]
    public void Fallback_On_MacOs_Puts_Existing_Missing_Tool_Folders_In_Front()
    {
        var existing = new[] { "/opt/homebrew/bin", "/usr/local/bin" };

        var path = PathVariable.FallbackPath("/usr/bin:/bin", isMacOs: true, existing.Contains);

        Assert.Equal("/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin", path);
    }

    [Fact]
    public void Fallback_On_MacOs_Leaves_Tool_Folders_Already_In_Path_Where_They_Are()
    {
        var path = PathVariable.FallbackPath("/usr/bin:/usr/local/bin", isMacOs: true, _ => true);

        Assert.Equal("/opt/homebrew/bin:/opt/homebrew/sbin:/usr/local/sbin:/usr/bin:/usr/local/bin", path);
    }

    [Fact]
    public void Fallback_On_MacOs_Leaves_Path_Alone_When_No_Tool_Folder_Is_Missing()
    {
        Assert.Null(PathVariable.FallbackPath("/usr/bin:/usr/local/bin", isMacOs: true, f => f == "/usr/local/bin"));
    }

    [Fact]
    public void Fallback_On_MacOs_Works_Without_A_Current_Path()
    {
        Assert.Equal("/opt/homebrew/bin", PathVariable.FallbackPath(null, isMacOs: true, f => f == "/opt/homebrew/bin"));
    }

    [Fact]
    public void Fallback_Elsewhere_Leaves_Path_Alone()
    {
        Assert.Null(PathVariable.FallbackPath("/usr/bin:/bin", isMacOs: false, _ => true));
    }

    [Fact]
    public async Task Reads_Path_From_A_Shell_That_Prints_Noise()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create(
            """
            echo "Welcome to the fake shell"
            echo "noise on stderr" >&2
            read line
            echo "$1|$2" > "$(dirname "$0")/args"
            eval "$2"
            echo "Bye"
            """,
            env: "PATH=/from/shell:/usr/bin");

        var path = await PathVariable.ReadLoginShellPathAsync(shell.Path, TimeSpan.FromSeconds(10));

        Assert.Equal("/from/shell:/usr/bin", path);
        Assert.StartsWith("-ilc|", File.ReadAllText(Path.Combine(shell.Directory, "args")));
    }

    [Fact]
    public async Task Gives_Up_On_A_Shell_That_Does_Not_Answer_In_Time_And_Stops_It()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create(
            """
            sleep 30 &
            echo $! > "$(dirname "$0")/pid"
            wait
            """);

        var stopwatch = Stopwatch.StartNew();
        await Assert.ThrowsAsync<TimeoutException>(
            () => PathVariable.ReadLoginShellPathAsync(shell.Path, TimeSpan.FromMilliseconds(500)));

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10));
        var sleepPid = int.Parse(File.ReadAllText(Path.Combine(shell.Directory, "pid")).Trim());
        Assert.True(await HasStoppedAsync(sleepPid));
    }

    [Fact]
    public async Task Reads_Path_From_A_Shell_That_Exits_With_An_Error_After_Printing_It()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create("eval \"$2\"\nexit 3", env: "PATH=/from/shell");

        Assert.Equal("/from/shell", await PathVariable.ReadLoginShellPathAsync(shell.Path, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Fails_When_The_Shell_Exits_With_An_Error_Before_Printing_Path()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create("exit 3");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => PathVariable.ReadLoginShellPathAsync(shell.Path, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Fails_When_The_Shell_Prints_No_Markers()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create("echo /a/bin");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => PathVariable.ReadLoginShellPathAsync(shell.Path, TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Fails_When_The_Shell_Cannot_Be_Started()
    {
        if (OperatingSystem.IsWindows()) return;

        await Assert.ThrowsAnyAsync<Exception>(
            () => PathVariable.ReadLoginShellPathAsync("/no/such/shell", TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void Does_Nothing_On_Windows()
    {
        if (!OperatingSystem.IsWindows()) return;

        var step = new PathVariable(NullLogger<PathVariable>.Instance, hasControllingTerminal: false);

        step.ApplyToCurrentProcess();

        Assert.Same(Task.CompletedTask, step.Update);
    }

    private static async Task<bool> HasStoppedAsync(int pid)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            try
            {
                using var process = Process.GetProcessById(pid);
                if (process.HasExited) return true;
            }
            catch (ArgumentException)
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public class PathVariableCollection
{
    public const string Name = "Changes PATH and SHELL for the test process";
}

[Collection(PathVariableCollection.Name)]
public sealed class PathVariableApplyTests : IDisposable
{
    private readonly string? _originalPath = Environment.GetEnvironmentVariable(PathVariable.Name);
    private readonly string? _originalShell = Environment.GetEnvironmentVariable("SHELL");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(PathVariable.Name, _originalPath);
        Environment.SetEnvironmentVariable("SHELL", _originalShell);
    }

    [Fact]
    public async Task Merges_The_Login_Shell_Path_Into_This_Process()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create("eval \"$2\"", env: "PATH=/from/shell:/usr/bin");
        Environment.SetEnvironmentVariable("SHELL", shell.Path);
        Environment.SetEnvironmentVariable(PathVariable.Name, "/usr/bin:/bin");

        var step = CreateStep();
        step.ApplyToCurrentProcess();
        await step.Update;

        Assert.Equal("/from/shell:/usr/bin:/bin", Environment.GetEnvironmentVariable(PathVariable.Name));
    }

    [Fact]
    public void Leaves_Path_Alone_When_Started_From_A_Terminal()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create("eval \"$2\"", env: "PATH=/from/shell:/usr/bin");
        Environment.SetEnvironmentVariable("SHELL", shell.Path);
        Environment.SetEnvironmentVariable(PathVariable.Name, "/usr/bin:/bin");

        var step = new PathVariable(NullLogger<PathVariable>.Instance, hasControllingTerminal: true);
        step.ApplyToCurrentProcess();

        Assert.Same(Task.CompletedTask, step.Update);
        Assert.Equal("/usr/bin:/bin", Environment.GetEnvironmentVariable(PathVariable.Name));
    }

    [Fact]
    public async Task Keeps_Every_Current_Folder_When_The_Shell_Fails()
    {
        if (OperatingSystem.IsWindows()) return;

        using var shell = FakeShell.Create("exit 1");
        Environment.SetEnvironmentVariable("SHELL", shell.Path);
        Environment.SetEnvironmentVariable(PathVariable.Name, "/usr/bin:/bin");

        var step = CreateStep();
        step.ApplyToCurrentProcess();
        await step.Update;

        Assert.EndsWith("/usr/bin:/bin", Environment.GetEnvironmentVariable(PathVariable.Name));
    }

    [Fact]
    public async Task Does_Not_Fail_Without_A_Shell()
    {
        if (OperatingSystem.IsWindows()) return;

        Environment.SetEnvironmentVariable("SHELL", null);
        Environment.SetEnvironmentVariable(PathVariable.Name, "/usr/bin:/bin");

        var step = CreateStep();
        step.ApplyToCurrentProcess();
        await step.Update;

        Assert.EndsWith("/usr/bin:/bin", Environment.GetEnvironmentVariable(PathVariable.Name));
    }

    private static PathVariable CreateStep() => new(NullLogger<PathVariable>.Instance, hasControllingTerminal: false);
}

/// <summary>
/// An executable script in a temporary folder that stands in for the user's shell.
/// </summary>
internal sealed class FakeShell : IDisposable
{
    private FakeShell(string directory)
    {
        Directory = directory;
        Path = System.IO.Path.Combine(directory, "shell");
    }

    public string Directory { get; }
    public string Path { get; }

    /// <param name="body">The script body. The shell's arguments are in $1 and $2.</param>
    /// <param name="env">Variables the script runs with, in the form <c>NAME=value</c>.</param>
    [UnsupportedOSPlatform("windows")]
    public static FakeShell Create(string body, string? env = null)
    {
        var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"netpad-fake-shell-{Guid.NewGuid()}");
        System.IO.Directory.CreateDirectory(directory);

        var shell = new FakeShell(directory);
        var exportLine = env == null ? string.Empty : $"export {env}\n";
        File.WriteAllText(shell.Path, $"#!/bin/sh\n{exportLine}{body}\n");
        File.SetUnixFileMode(shell.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        return shell;
    }

    public void Dispose()
    {
        try
        {
            System.IO.Directory.Delete(Directory, true);
        }
        catch
        {
            // A leftover temporary folder does not matter.
        }
    }
}
