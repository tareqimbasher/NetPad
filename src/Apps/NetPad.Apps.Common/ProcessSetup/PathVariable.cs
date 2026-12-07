using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace NetPad.Apps.ProcessSetup;

/// <summary>
/// Adds the folders from the user's login shell PATH to this process's PATH on macOS and Linux, so the processes
/// NetPad starts (the script-host, the dotnet CLI) find the same tools a terminal does.
/// </summary>
/// <remarks>Only the GUI needs this, the CLI already runs in a terminal with the user's PATH.</remarks>
/// <param name="hasControllingTerminal">Whether this process has a controlling terminal. Checked when null.</param>
public class PathVariable(ILogger<PathVariable> logger, bool? hasControllingTerminal = null) : IProcessSetupStep
{
    public const string Name = "PATH";

    private const char Separator = ':';
    private const string Marker = "__NETPAD_PATH__";
    private static readonly TimeSpan _shellTimeout = TimeSpan.FromSeconds(10);

    private static readonly string[] _macOsToolFolders =
    [
        "/opt/homebrew/bin",
        "/opt/homebrew/sbin",
        "/usr/local/bin",
        "/usr/local/sbin",
    ];

    /// <summary>
    /// The background update started by <see cref="ApplyToCurrentProcess"/>. It never fails.
    /// </summary>
    public Task Update { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Starts updating PATH in the background and returns without waiting for it.
    /// </summary>
    public void ApplyToCurrentProcess()
    {
        if (PlatformUtil.IsOSWindows())
        {
            return;
        }

        if (hasControllingTerminal ?? HasControllingTerminal())
        {
            logger.LogDebug("Started from a terminal, so PATH is left as it is");
            return;
        }

        Update = Task.Run(UpdateAsync);
    }

    // Opening /dev/tty fails with "No such device or address" when the process has no controlling terminal, and
    // succeeds when it has one even if all its standard streams are redirected.
    private static bool HasControllingTerminal()
    {
        try
        {
            using var terminal = File.OpenHandle("/dev/tty", FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task UpdateAsync()
    {
        var currentPath = Environment.GetEnvironmentVariable(Name);
        var shell = Environment.GetEnvironmentVariable("SHELL");

        if (string.IsNullOrWhiteSpace(shell))
        {
            logger.LogDebug("SHELL is not set, there is no login shell to ask for PATH");
        }
        else
        {
            try
            {
                var shellPath = await ReadLoginShellPathAsync(shell, _shellTimeout).ConfigureAwait(false);
                SetPath(currentPath, Merge(shellPath, currentPath), "the login shell");
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not read PATH from the login shell");
            }
        }

        var fallbackPath = FallbackPath(currentPath, PlatformUtil.IsOSMacOs(), Directory.Exists);
        if (fallbackPath != null)
        {
            SetPath(currentPath, fallbackPath, "the usual tool folders");
        }
    }

    private void SetPath(string? currentPath, string newPath, string source)
    {
        Environment.SetEnvironmentVariable(Name, newPath);

        var added = Split(newPath).Except(Split(currentPath)).ToArray();
        logger.LogDebug("Added {Count} folders to PATH from {Source}: {Added}", added.Length, source, added);
    }

    /// <summary>
    /// Runs <paramref name="shell"/> as an interactive login shell and returns the PATH it sets up.
    /// </summary>
    /// <exception cref="TimeoutException">The shell did not answer within <paramref name="timeout"/>.</exception>
    /// <exception cref="InvalidOperationException">The shell failed or did not print PATH.</exception>
    internal static async Task<string> ReadLoginShellPathAsync(string shell, TimeSpan timeout)
    {
        // Only ';' and 'echo' are shell syntax here, so the command also works in shells like fish.
        var startInfo = new ProcessStartInfo(shell)
        {
            ArgumentList = { "-ilc", $"echo {Marker}; /usr/bin/printenv PATH; echo {Marker}" },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var process = Process.Start(startInfo)
                         ?? throw new InvalidOperationException($"Could not start {shell}");

        process.StandardInput.Close();
        _ = DiscardAsync(process.StandardError);

        using var timeoutSource = new CancellationTokenSource(timeout);
        string output;

        try
        {
            output = await ReadUntilClosingMarkerAsync(process.StandardOutput)
                .WaitAsync(timeoutSource.Token)
                .ConfigureAwait(false);

            await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested)
        {
            if (process.IsProcessRunning())
            {
                process.Kill(entireProcessTree: true);
            }

            throw new TimeoutException($"{shell} did not answer within {timeout.TotalSeconds} seconds");
        }

        return FindValueBetweenMarkers(output, Marker)
            ?? throw new InvalidOperationException($"{shell} did not print PATH between the markers");
    }

    // Stops at the closing marker instead of reading to the end, because a background program started by the
    // shell's profile can keep the output open long after the shell exits.
    private static async Task<string> ReadUntilClosingMarkerAsync(StreamReader reader)
    {
        var lines = new List<string>();
        var markersSeen = 0;

        try
        {
            while (markersSeen < 2 && await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                lines.Add(line);

                if (line == Marker)
                {
                    markersSeen++;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // The read was given up after a timeout and the process disposed, so nothing waits for this result.
        }

        return string.Join('\n', lines);
    }

    private static async Task DiscardAsync(StreamReader reader)
    {
        try
        {
            await reader.BaseStream.CopyToAsync(Stream.Null).ConfigureAwait(false);
        }
        catch
        {
            // The stream is closed when the process is disposed.
        }
    }

    /// <summary>
    /// Returns the single line printed between the first two lines that read <paramref name="marker"/>, or null
    /// if there is no such line.
    /// </summary>
    internal static string? FindValueBetweenMarkers(string output, string marker)
    {
        var lines = output.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        var start = Array.IndexOf(lines, marker);
        if (start < 0)
        {
            return null;
        }

        var end = Array.IndexOf(lines, marker, start + 1);
        if (end != start + 2 || lines[start + 1].Length == 0)
        {
            return null;
        }

        return lines[start + 1];
    }

    /// <summary>
    /// Returns the folders of <paramref name="shellPath"/> in order, followed by the folders of
    /// <paramref name="currentPath"/> that it does not have, without duplicates or empty entries.
    /// </summary>
    internal static string Merge(string shellPath, string? currentPath)
    {
        return string.Join(Separator, Split(shellPath).Concat(Split(currentPath)).Distinct(StringComparer.Ordinal));
    }

    /// <summary>
    /// The PATH to use when the login shell cannot be asked, or null when PATH should stay as it is. On macOS, the
    /// usual Homebrew folders that are on disk but not yet in <paramref name="currentPath"/> go in front of it, since
    /// apps started from Finder or the Dock get only the system folders.
    /// </summary>
    internal static string? FallbackPath(string? currentPath, bool isMacOs, Func<string, bool> directoryExists)
    {
        if (!isMacOs)
        {
            return null;
        }

        var current = Split(currentPath).ToHashSet(StringComparer.Ordinal);
        var foldersToAdd = _macOsToolFolders.Where(f => !current.Contains(f) && directoryExists(f)).ToArray();
        if (foldersToAdd.Length == 0)
        {
            return null;
        }

        return string.IsNullOrEmpty(currentPath)
            ? string.Join(Separator, foldersToAdd)
            : $"{string.Join(Separator, foldersToAdd)}{Separator}{currentPath}";
    }

    private static IEnumerable<string> Split(string? path) =>
        (path ?? string.Empty).Split(Separator, StringSplitOptions.RemoveEmptyEntries);
}
