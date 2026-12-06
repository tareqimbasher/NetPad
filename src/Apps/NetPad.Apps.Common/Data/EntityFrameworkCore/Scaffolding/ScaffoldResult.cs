using NetPad.Data.Metadata;
using NetPad.DotNet;
using NetPad.DotNet.References;

namespace NetPad.Apps.Data.EntityFrameworkCore.Scaffolding;

public class ScaffoldResult(
    ScaffoldedDatabaseModel model,
    AssemblyImage assembly,
    DatabaseStructure? databaseStructure,
    IReadOnlyList<PackageReference> requiredReferences)
{
    public ScaffoldedDatabaseModel Model { get; } = model;
    public AssemblyImage Assembly { get; } = assembly;
    public DatabaseStructure? DatabaseStructure { get; } = databaseStructure;
    public IReadOnlyList<PackageReference> RequiredReferences { get; } = requiredReferences;
}
