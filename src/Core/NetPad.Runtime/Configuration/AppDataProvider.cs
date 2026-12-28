using System.Diagnostics;
using System.IO;
using NetPad.Application;
using NetPad.IO;

namespace NetPad.Configuration;

/// <summary>
/// Provides paths to common directories where the application stores data and files.
/// </summary>
public static class AppDataProvider
{
    /// <summary>
    /// Path of NetPad's local data directory.
    /// </summary>
    public static readonly DirectoryPath AppDataDirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppIdentifier.AppName);

    /// <summary>Where user-defined data is stored.</summary>
    public static readonly DirectoryPath UserDataDirectoryPath = AppDataDirectoryPath.Combine("User");

    /// <summary>Where log files are stored.</summary>
    public static readonly DirectoryPath LogDirectoryPath = AppDataDirectoryPath.Combine("Logs");

    // Static fields initialize in order, and TempDirectoryPath needs these two.
    private static readonly DirectoryPath _systemTempDirectoryPath =
        Path.Combine(Path.GetTempPath(), AppIdentifier.AppName);

    private static readonly DirectoryPath? _userCacheDirectoryPath = FindUserCacheDirectoryPath();

    /// <summary>
    /// Where NetPad keeps temporary files, including the file with its URL and access token.
    /// </summary>
    /// <remarks>
    /// The system's temp directory is shared by all users on Linux and FreeBSD, so this is in the user's cache directory
    /// there. The MCP server (NetPadConnectionDiscovery.cs) and the Tauri app (dotnet_server_manager.rs) work out this
    /// path on their own and must be kept in step.
    /// </remarks>
    public static readonly DirectoryPath TempDirectoryPath =
        PlatformUtil.IsOSLinuxOrFreeBsd() && _userCacheDirectoryPath != null
            ? _userCacheDirectoryPath.Combine("Temp")
            : _systemTempDirectoryPath;

    /// <summary>A per-process temp directory to avoid collisions when multiple NetPad instances run simultaneously.</summary>
    public static readonly DirectoryPath ProcessTempDirectoryPath =
        TempDirectoryPath.Combine($"pid_{Environment.ProcessId.ToString()}");

    private static readonly DirectoryPath _cacheDirectoryPath =
        _userCacheDirectoryPath ?? TempDirectoryPath.Combine("Cache");

    /// <summary>A directory where the "External" execution model caches its script build/deployments.</summary>
    public static readonly DirectoryPath ExternalExecutionModelDeploymentCacheDirectoryPath =
        _cacheDirectoryPath.Combine("Execution", "External", "BuildCache");

    /// <summary>A directory where the "ClientServer" execution model deploys and runs its child script-host processes.</summary>
    public static readonly DirectoryPath ClientServerProcessesDirectoryPath =
        ProcessTempDirectoryPath.Combine("Execution", "ClientServer", "Processes");

    /// <summary>A directory where assets that are generated while scaffolding a database connection are stored temporarily.</summary>
    public static readonly DirectoryPath TypedDataContextTempDirectoryPath =
        ProcessTempDirectoryPath.Combine("TypedDataContexts");

    /// <summary>A directory where assets generated while scaffolding a database connection are cached.</summary>
    public static readonly DirectoryPath TypedDataContextCacheDirectoryPath =
        AppDataDirectoryPath.Combine("Cache", "TypedDataContexts");

    /// <summary>The path to the settings file.</summary>
    public static readonly FilePath SettingsFilePath = AppDataDirectoryPath.CombineFilePath("settings.json");

    /// <summary>The path to the file where data connections are stored.</summary>
    public static readonly FilePath ConnectionsFilePath = AppDataDirectoryPath.CombineFilePath("data-connections.json");

    /// <summary>The path to the file where trivial data is stored.</summary>
    public static readonly FilePath TrivialDataFilePath = AppDataDirectoryPath.CombineFilePath("key-values.txt");

    /// <summary>
    /// All environment variables defined by this application.
    /// </summary>
    public static class AppEnvironmentVariables
    {
        public static string? CacheDirectory => Environment.GetEnvironmentVariable("NETPAD_CACHE_DIR");
    }

    private static DirectoryPath? FindUserCacheDirectoryPath()
    {
        // Try to get it from env variable first
        var envVar = AppEnvironmentVariables.CacheDirectory;
        if (!string.IsNullOrWhiteSpace(envVar)
            && Path.IsPathRooted(envVar)
            && DirectoryPath.TryParse(envVar, out var dirPath))
        {
            return dirPath;
        }

        if (PlatformUtil.IsOSLinuxOrFreeBsd())
        {
            //$XDG_CACHE_HOME if defined otherwise $HOME/.cache
            envVar = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            if (!string.IsNullOrWhiteSpace(envVar) && Path.IsPathRooted(envVar))
            {
                var path = Path.Combine(envVar, AppIdentifier.AppName);
                if (DirectoryPath.TryParse(path, out dirPath))
                {
                    return dirPath;
                }
            }

            envVar = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(envVar) && Path.IsPathRooted(envVar))
            {
                return Path.Combine(envVar, ".cache", AppIdentifier.AppName);
            }
        }
        else if (PlatformUtil.IsOSMacOs())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Caches");
        }

        return null;
    }

    /// <summary>
    /// Gets the directories where this or an older version of NetPad may have left temporary files.
    /// </summary>
    public static IEnumerable<DirectoryPath> GetTempDirectoriesToCleanUp()
    {
        if (TempDirectoryPath.Exists())
        {
            yield return TempDirectoryPath;
        }

        // Older versions used the shared system temp directory on Linux and FreeBSD. If another user owns it, they
        // could swap its contents for links while we delete, so it is only cleaned when it is ours.
        if (_systemTempDirectoryPath != TempDirectoryPath
            && _systemTempDirectoryPath.Exists()
            && Try.Run(() => FileSystemUtil.CreatePrivateDirectory(_systemTempDirectoryPath.Path)))
        {
            yield return _systemTempDirectoryPath;
        }
    }

    /// <summary>
    /// Deletes per-process temp directories left behind by previous NetPad instances that are no longer running.
    /// </summary>
    public static void CleanUpStaleTempDirectories(DirectoryPath tempDirectory)
    {
        foreach (var dir in Directory.GetDirectories(tempDirectory.Path, "pid_*"))
        {
            var dirName = Path.GetFileName(dir);

            if (!int.TryParse(dirName.AsSpan("pid_".Length), out int pid))
            {
                continue;
            }

            // Skip our own directory
            if (pid == Environment.ProcessId)
            {
                continue;
            }

            try
            {
                using var _ = Process.GetProcessById(pid);
                // Process is still running, skip
                continue;
            }
            catch (ArgumentException)
            {
                // Process is not running
            }

            try
            {
                Directory.Delete(dir, true);
            }
            catch
            {
                // Ignore
            }
        }
    }

    public static class Defaults
    {
        private static DirectoryPath? _scriptsDirectoryPath;

        public static DirectoryPath ScriptsDirectoryPath
        {
            get
            {
                if (_scriptsDirectoryPath != null)
                {
                    return _scriptsDirectoryPath;
                }

                DirectoryPath dir;

                var documentsDir = new DirectoryPath(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Documents"));

                if (documentsDir.IsWritable())
                {
                    dir = documentsDir.Combine(AppIdentifier.AppName, "Scripts");
                }
                else
                {
                    dir = FallbackScriptsDirectoryPath;
                }

                _scriptsDirectoryPath = dir;

                return _scriptsDirectoryPath;
            }
        }

        public static DirectoryPath FallbackScriptsDirectoryPath { get; } = AppDataDirectoryPath.Combine("Scripts");

        public static DirectoryPath AutoSaveScriptsDirectoryPath { get; } =
            AppDataDirectoryPath.Combine("AutoSave", "Scripts");

        public static DirectoryPath PackageCacheDirectoryPath { get; } =
            AppDataDirectoryPath.Combine("Cache", "Packages");
    }
}
