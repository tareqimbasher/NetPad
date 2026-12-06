using NetPad.Apps.Data.EntityFrameworkCore;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.MariaDb;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.MsSqlServer;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.MySql;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.Oracle;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.PostgreSql;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.SQLite;
using NetPad.DotNet;

namespace NetPad.Apps.Common.Tests.Data.EntityFrameworkCore;

public class EntityFrameworkPackageUtilsTests
{
    private static readonly DotNetFrameworkVersion[] _frameworks =
    [
        DotNetFrameworkVersion.DotNet6,
        DotNetFrameworkVersion.DotNet7,
        DotNetFrameworkVersion.DotNet8,
        DotNetFrameworkVersion.DotNet9,
        DotNetFrameworkVersion.DotNet10,
        DotNetFrameworkVersion.DotNet11,
    ];

    private static readonly Func<EntityFrameworkDatabaseConnection>[] _connections =
    [
        () => new MsSqlServerDatabaseConnection(Guid.NewGuid(), "test"),
        () => new SQLiteDatabaseConnection(Guid.NewGuid(), "test"),
        () => new PostgreSqlDatabaseConnection(Guid.NewGuid(), "test"),
        () => new MySqlDatabaseConnection(Guid.NewGuid(), "test"),
        () => new MariaDbDatabaseConnection(Guid.NewGuid(), "test"),
        () => new OracleDatabaseConnection(Guid.NewGuid(), "test"),
    ];

    public static TheoryData<int, DotNetFrameworkVersion> Combinations()
    {
        var data = new TheoryData<int, DotNetFrameworkVersion>();

        for (var i = 0; i < _connections.Length; i++)
        {
            foreach (var framework in _frameworks)
            {
                data.Add(i, framework);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void ProviderReference_IsTheConnectionsProviderAtAStableVersion(
        int connectionIndex,
        DotNetFrameworkVersion framework)
    {
        var connection = _connections[connectionIndex]();

        var provider = EntityFrameworkPackageUtils.GetProviderReference(connection, framework);

        Assert.Equal(connection.EntityFrameworkProviderName, provider.PackageId);
        Assert.False(new SemanticVersion(provider.Version).IsPrerelease, provider.Version);
    }

    [Theory]
    [InlineData(DotNetFrameworkVersion.DotNet5)]
    [InlineData((DotNetFrameworkVersion)int.MaxValue)]
    public void ProviderReference_ThrowsForUnsupportedFrameworkVersion(DotNetFrameworkVersion framework)
    {
        var connection = new SQLiteDatabaseConnection(Guid.NewGuid(), "test");

        Assert.Throws<ArgumentOutOfRangeException>(
            () => EntityFrameworkPackageUtils.GetProviderReference(connection, framework));
    }

    [Fact]
    public void DesignTimeReferences_AreDesignAndToolsAtTheGivenVersion()
    {
        var packages = EntityFrameworkPackageUtils.GetDesignTimeReferences("9.0.4");

        Assert.Equal(
            [
                (EntityFrameworkPackageUtils.DesignPackageId, "9.0.4"),
                (EntityFrameworkPackageUtils.ToolsPackageId, "9.0.4")
            ],
            packages.Select(p => (p.PackageId, p.Version)));
    }

    private const string EntraSignIn = "Authentication=Active Directory Default";

    private static ProjectAssetsFile RestoreOf(params string[] packages)
    {
        return new ProjectAssetsFile(
            [],
            packages
                .Select(package => package.Split('/'))
                .Select(parts => new ProjectAssetsLibrary(parts[0], parts[1], parts[0].ToLowerInvariant(), []))
                .ToArray());
    }

    private static readonly ProjectAssetsFile _sqlClient7Restore = RestoreOf(
        "Microsoft.EntityFrameworkCore.SqlServer/11.0.0",
        "Microsoft.Data.SqlClient/7.1.1",
        $"{EntityFrameworkPackageUtils.SqlClientExtensionsAbstractionsPackageId}/7.1.1");

    private static readonly ProjectAssetsFile _sqlClient6Restore = RestoreOf(
        "Microsoft.EntityFrameworkCore.SqlServer/10.0.15",
        "Microsoft.Data.SqlClient/6.1.7",
        "Azure.Identity/1.17.1");

    [Fact]
    public void SignInReferences_AddTheAzurePackage_ForEntraSignInOnADriverThatKeepsItSeparate()
    {
        var connection = new MsSqlServerDatabaseConnection(Guid.NewGuid(), "test")
        {
            ConnectionStringAugment = EntraSignIn
        };

        var packages = EntityFrameworkPackageUtils.GetSignInReferences(connection, _sqlClient7Restore);

        Assert.Equal(
            [(EntityFrameworkPackageUtils.SqlClientAzurePackageId, "7.1.1")],
            packages.Select(p => (p.PackageId, p.Version)));
    }

    [Fact]
    public void SignInReferences_PinTheAzurePackageToTheAbstractionsVersionTheDriverResolved()
    {
        var connection = new MsSqlServerDatabaseConnection(Guid.NewGuid(), "test")
        {
            ConnectionStringAugment = EntraSignIn
        };
        var restore = RestoreOf(
            "Microsoft.Data.SqlClient/7.2.0",
            $"{EntityFrameworkPackageUtils.SqlClientExtensionsAbstractionsPackageId}/7.2.1");

        var package = Assert.Single(EntityFrameworkPackageUtils.GetSignInReferences(connection, restore));

        Assert.Equal("7.2.1", package.Version);
    }

    [Fact]
    public void SignInReferences_AddTheAzurePackage_ForADatabaseOfAServerWithEntraSignIn()
    {
        var server = new MsSqlServerDatabaseServerConnection(Guid.NewGuid(), "server")
        {
            ConnectionStringAugment = EntraSignIn
        };
        var connection = (EntityFrameworkDatabaseConnection)server.CreateDatabaseConnection("db");

        Assert.Single(EntityFrameworkPackageUtils.GetSignInReferences(connection, _sqlClient7Restore));
    }

    [Fact]
    public void SignInReferences_AreEmpty_ForEntraSignInOnADriverWithItBuiltIn()
    {
        var connection = new MsSqlServerDatabaseConnection(Guid.NewGuid(), "test")
        {
            ConnectionStringAugment = EntraSignIn
        };

        Assert.Empty(EntityFrameworkPackageUtils.GetSignInReferences(connection, _sqlClient6Restore));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Trust Server Certificate=True")]
    [InlineData("Authentication=Sql Password")]
    public void SignInReferences_AreEmpty_WithoutEntraSignIn(string? connectionStringAugment)
    {
        var connection = new MsSqlServerDatabaseConnection(Guid.NewGuid(), "test")
        {
            ConnectionStringAugment = connectionStringAugment
        };

        Assert.Empty(EntityFrameworkPackageUtils.GetSignInReferences(connection, _sqlClient7Restore));
    }

    [Fact]
    public void SignInReferences_AreEmpty_ForOtherProviders()
    {
        var connection = new PostgreSqlDatabaseConnection(Guid.NewGuid(), "test")
        {
            ConnectionStringAugment = EntraSignIn
        };

        Assert.Empty(EntityFrameworkPackageUtils.GetSignInReferences(connection, _sqlClient7Restore));
    }

    [Theory]
    [InlineData(EntityFrameworkPackageUtils.DesignPackageId, true)]
    [InlineData(EntityFrameworkPackageUtils.ToolsPackageId, true)]
    [InlineData("microsoft.entityframeworkcore.tools", true)]
    [InlineData(MsSqlServerDatabaseConnection.ProviderName, false)]
    [InlineData(EntityFrameworkPackageUtils.SqlClientAzurePackageId, false)]
    public void IsDesignTimePackage_IsTrueOnlyForThePackagesScaffoldingUses(string packageId, bool expected)
    {
        Assert.Equal(expected, EntityFrameworkPackageUtils.IsDesignTimePackage(packageId));
    }
}
