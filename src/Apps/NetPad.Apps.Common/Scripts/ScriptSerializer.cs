using Microsoft.CodeAnalysis;
using NetPad.Common;
using NetPad.Data;
using NetPad.DotNet;
using NetPad.Exceptions;
using NetPad.Scripts;

namespace NetPad.Apps.Scripts;

/// <summary>
/// Serializes and deserializes the standard NetPad script file format.
/// </summary>
public static class ScriptSerializer
{
    private const string CodeMarker = "#Code";

    public static string Serialize(Script script)
    {
        SerializedDataConnection? serializedDataConnection = null;

        if (script.DataConnection is DatabaseConnection dbConnection)
        {
            serializedDataConnection = new SerializedDatabaseConnection
            {
                Id = dbConnection.Id,
                Name = dbConnection.Name,
                Type = dbConnection.Type,
                Host = dbConnection.Host,
                Port = dbConnection.Port,
                DatabaseName = dbConnection.DatabaseName,
                UserId = dbConnection.UserId,
                ContainsProductionData = dbConnection.ContainsProductionData,
                ConnectionStringAugment = dbConnection.ConnectionStringAugment
            };
        }
        else if (script.DataConnection != null)
        {
            serializedDataConnection = new SerializedDataConnection
            {
                Id = script.DataConnection.Id,
                Name = script.DataConnection.Name,
                Type = script.DataConnection.Type
            };
        }

        var scriptData = new ScriptData(ScriptConfigData.From(script.Config), serializedDataConnection);

        return $"{script.Id}\n" +
               $"{JsonSerializer.Serialize(scriptData)}\n" +
               $"{CodeMarker}\n" +
               $"{script.Code}";
    }

    public static async Task<Script> DeserializeAsync(string name, string data, IDataConnectionRepository dataConnectionRepository, IDotNetInfo dotNetInfo)
    {
        using var reader = new StringReader(data);
        var header = ReadHeader(name, reader);
        var code = reader.ReadToEnd();

        var script = new Script(header.Id, name, header.Data.Config.ToScriptConfig(dotNetInfo), code);

        if (header.Data.DataConnection != null)
        {
            var connection = await dataConnectionRepository.GetAsync(header.Data.DataConnection.Id);

            if (connection == null)
            {
                // TODO create a new connection
            }

            if (connection != null)
            {
                script.SetDataConnection(connection);
            }
        }

        return script;
    }

    /// <summary>
    /// Reads the ID from the first line of a script file, or null if that line is not a valid script ID.
    /// </summary>
    public static Guid? ReadId(TextReader reader)
    {
        return Guid.TryParse(reader.ReadLine(), out var id) && id != Guid.Empty ? id : null;
    }

    /// <summary>
    /// Reads the ID and config at the top of a script file, stopping after the code marker line so that
    /// the rest of <paramref name="reader"/> is the script's code.
    /// </summary>
    /// <param name="name">The script name, used in error messages.</param>
    /// <param name="reader">A reader positioned at the start of the script file.</param>
    /// <exception cref="InvalidScriptFormatException">The ID, code marker or config is missing or invalid.</exception>
    public static ScriptHeader ReadHeader(string name, TextReader reader)
    {
        var id = ReadId(reader) ?? throw new InvalidScriptFormatException(name, "Invalid or non-existent ID.");

        var configLines = new List<string>();
        var foundCodeMarker = false;

        while (reader.ReadLine() is { } line)
        {
            if (line.Trim() == CodeMarker)
            {
                foundCodeMarker = true;
                break;
            }

            configLines.Add(line);
        }

        if (!foundCodeMarker)
        {
            throw new InvalidScriptFormatException(name, $"The script is missing {CodeMarker} identifier.");
        }

        var scriptDataStr = string.Join("\n", configLines).Trim();
        if (string.IsNullOrWhiteSpace(scriptDataStr))
        {
            throw new InvalidScriptFormatException(name, "The script is missing its config data.");
        }

        ScriptData? scriptData;
        try
        {
            scriptData = DeserializeScriptData(scriptDataStr);
        }
        catch (Exception ex)
        {
            throw new InvalidScriptFormatException(name, $"Could not deserialize config data: {ex.Message}", ex);
        }

        if (scriptData == null)
        {
            throw new InvalidScriptFormatException(name, "Could not deserialize config data");
        }

        return new ScriptHeader(id, scriptData);
    }

    private static ScriptData? DeserializeScriptData(string json)
    {
        var scriptData = JsonSerializer.Deserialize<ScriptData>(json);

        if (scriptData == null || scriptData.Config == null!)
        {
            var config = JsonSerializer.Deserialize<ScriptConfigData>(json);

            if (config == null) return null;

            scriptData = new ScriptData(config, null);
        }

        return scriptData;
    }

    /// <summary>
    /// The ID and config stored at the top of a script file, before its code.
    /// </summary>
    public record ScriptHeader(Guid Id, ScriptData Data);

    public class ScriptData(ScriptConfigData config, SerializedDataConnection? dataConnection)
    {
        public ScriptConfigData Config { get; } = config;
        public SerializedDataConnection? DataConnection { get; } = dataConnection;
    }

    public class ScriptConfigData
    {
        public ScriptKind? Kind { get; set; }
        public DotNetFrameworkVersion? TargetFrameworkVersion { get; set; }
        public OptimizationLevel OptimizationLevel { get; set; }
        public bool UseAspNet { get; set; }
        public List<string>? Namespaces { get; set; }
        public List<Reference>? References { get; set; }

        public static ScriptConfigData From(ScriptConfig config)
        {
            return new ScriptConfigData()
            {
                Kind = config.Kind,
                TargetFrameworkVersion = config.TargetFrameworkVersion,
                OptimizationLevel = config.OptimizationLevel,
                UseAspNet = config.UseAspNet,
                Namespaces = config.Namespaces,
                References = config.References
            };
        }

        public ScriptConfig ToScriptConfig(IDotNetInfo dotNetInfo)
        {
            return new ScriptConfig(
                Kind ?? ScriptKind.Program,
                TargetFrameworkVersion ?? dotNetInfo.GetLatestSupportedDotNetSdkVersion()?.GetFrameworkVersion() ?? GlobalConsts.AppDotNetFrameworkVersion,
                Namespaces,
                References,
                OptimizationLevel,
                UseAspNet
            );
        }
    }

    public class SerializedDataConnection
    {
        public Guid Id { get; set; }
        public string? Name { get; set; }
        public DataConnectionType Type { get; set; }
    }

    public class SerializedDatabaseConnection : SerializedDataConnection
    {
        public string? Host { get; set; }
        public string? Port { get; set; }
        public string? DatabaseName { get; set; }
        public string? UserId { get; set; }
        public bool ContainsProductionData { get; set; }
        public string? ConnectionStringAugment { get; set; }
    }
}
