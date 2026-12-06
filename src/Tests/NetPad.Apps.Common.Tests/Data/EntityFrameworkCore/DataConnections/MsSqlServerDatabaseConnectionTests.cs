using System.Security.Authentication;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.MsSqlServer;
using NetPad.Data;

namespace NetPad.Apps.Common.Tests.Data.EntityFrameworkCore.DataConnections;

public class MsSqlServerDatabaseConnectionTests() : CommonTests(DataConnectionType.MSSQLServer, MsSqlServerDatabaseConnection.ProviderName)
{
    [Theory]
    [MemberData(nameof(ConnectionStringTestData))]
    public void GetConnectionString_ShouldReturnCorrectlyFormattedConnectionString(
        string? host,
        string? port,
        string? databaseName,
        string? userId,
        string? password,
        string? connectionStringAugment,
        string expected
    )
    {
        var connection = CreateConnection();

        connection.Host = host;
        connection.Port = port;
        connection.DatabaseName = databaseName;
        connection.UserId = userId;
        connection.Password = password;
        connection.ConnectionStringAugment = connectionStringAugment;

        var connectionString = connection.GetConnectionString(new NoOpDataConnectionPasswordProtector());

        Assert.Equal(expected, connectionString);
    }

    public static IEnumerable<object?[]> ConnectionStringTestData => new[]
    {
        ["host", "port", "db name", "user id", "password", null, "Data Source=host,port;Initial Catalog=db name;User Id=user id;Password=password;"],
        [null, "port", "db name", "user id", "password", null, "Data Source=,port;Initial Catalog=db name;User Id=user id;Password=password;"],
        ["host", null, "db name", "user id", "password", null, "Data Source=host;Initial Catalog=db name;User Id=user id;Password=password;"],
        ["host", "port", null, "user id", "password", null, "Data Source=host,port;User Id=user id;Password=password;"],
        ["host", "port", "db name", null, "password", null, "Data Source=host,port;Initial Catalog=db name;Password=password;"],
        ["host", "port", "db name", "user id", null, null, "Data Source=host,port;Initial Catalog=db name;User Id=user id;"],
        ["host", "port", "db name", null, null, null, "Data Source=host,port;Initial Catalog=db name;"],
        ["host", "port", "db name", null, null, "Initial Catalog=new db", "Data Source=host,port;Initial Catalog=new db;"],
        new[] { "host", "port", "db name", null, null, "Trust Server Certificate=True;MultipleActiveResultSets=True;", "Data Source=host,port;Initial Catalog=db name;Trust Server Certificate=True;MultipleActiveResultSets=True;" }
    };

    [Theory]
    [InlineData("Authentication=Active Directory Default")]
    [InlineData("Authentication=Active Directory Interactive;Encrypt=True")]
    [InlineData("Encrypt=True;authentication=active directory managed identity")]
    [InlineData("Authentication=ActiveDirectoryDefault")]
    [InlineData("Authentication=\"Active Directory Default\"")]
    [InlineData("Authentication = 'Active Directory Service Principal' ")]
    public void UsesEntraSignIn_IsTrueForActiveDirectoryAuthentication(string connectionStringAugment)
    {
        var connection = new MsSqlServerDatabaseConnection(Guid.NewGuid(), "name")
        {
            ConnectionStringAugment = connectionStringAugment
        };

        Assert.True(MsSqlServerUtils.UsesEntraSignIn(connection));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Trust Server Certificate=True")]
    [InlineData("Authentication=Sql Password")]
    [InlineData("Authentication=")]
    [InlineData("Application Name=Active Directory Default")]
    public void UsesEntraSignIn_IsFalseWithoutActiveDirectoryAuthentication(string? connectionStringAugment)
    {
        var connection = new MsSqlServerDatabaseConnection(Guid.NewGuid(), "name")
        {
            ConnectionStringAugment = connectionStringAugment
        };

        Assert.False(MsSqlServerUtils.UsesEntraSignIn(connection));
    }

    [Fact]
    public void UsesEntraSignIn_ReadsTheServersConnectionStringOnADatabaseOfAServer()
    {
        var server = new MsSqlServerDatabaseServerConnection(Guid.NewGuid(), "server")
        {
            ConnectionStringAugment = "Authentication=Active Directory Default"
        };

        var connection = server.CreateDatabaseConnection("db");

        Assert.True(MsSqlServerUtils.UsesEntraSignIn((IMsSqlServerConnection)connection));
    }

    [Fact]
    public void ExplainConnectionError_ExplainsAnUntrustedCertificate()
    {
        IEntityFrameworkDatabaseConnection[] connections =
        [
            new MsSqlServerDatabaseConnection(Guid.NewGuid(), "database"),
            new MsSqlServerDatabaseServerConnection(Guid.NewGuid(), "server")
        ];
        var exception = new Exception(
            "pre-login handshake failed",
            new AuthenticationException("The remote certificate was rejected by the provided " +
                                        "RemoteCertificateValidationCallback."));

        Assert.All(connections, connection =>
            Assert.StartsWith(
                MsSqlServerConnectionErrors.UntrustedCertificateHint,
                connection.ExplainConnectionError(exception)));
    }

    protected override EntityFrameworkDatabaseConnection CreateConnection()
    {
        return new MsSqlServerDatabaseConnection(Guid.NewGuid(), "name");
    }
}
