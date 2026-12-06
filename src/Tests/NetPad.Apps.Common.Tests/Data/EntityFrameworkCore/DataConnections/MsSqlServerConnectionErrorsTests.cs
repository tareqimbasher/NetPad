using System.Security.Authentication;
using NetPad.Apps.Data.EntityFrameworkCore.DataConnections.MsSqlServer;

namespace NetPad.Apps.Common.Tests.Data.EntityFrameworkCore.DataConnections;

public class MsSqlServerConnectionErrorsTests
{
    private const string PreLoginHandshakeFailure =
        "Microsoft.Data.SqlClient.SqlException (0x80131904): A connection was successfully established with the " +
        "server, but then an error occurred during the pre-login handshake. (provider: TCP Provider, error: 35 - An " +
        "internal exception was caught)";

    public static TheoryData<string, string> UntrustedCertificateErrors => new()
    {
        {
            "SqlClient 2.1 and 5.1 on Linux",
            PreLoginHandshakeFailure + "\n" +
            " ---> System.Security.Authentication.AuthenticationException: The remote certificate was rejected by the " +
            "provided RemoteCertificateValidationCallback.\n" +
            "   at Microsoft.Data.SqlClient.SNI.SNITCPHandle.EnableSsl(UInt32 options)\n" +
            "ClientConnectionId:06f7f707-6ab2-4428-86c9-798b3a0f9dc5\n" +
            "Error Number:-2146893019,State:0,Class:20"
        },
        {
            "SqlClient 5.2 and 6.1 on Linux",
            PreLoginHandshakeFailure + "\n" +
            " ---> System.Security.Authentication.AuthenticationException: Certificate failed chain validation. " +
            "Error(s): 'self-signed certificate, [Status: UntrustedRoot]\n'.\n" +
            "Certificate name mismatch. The provided 'DataSource' or 'HostNameInCertificate' does not match the name " +
            "in the certificate.\n" +
            "Error Number:-2146893019,State:0,Class:20"
        },
        {
            "SqlClient 7.1 on Linux",
            PreLoginHandshakeFailure + "\n" +
            " ---> System.Security.Authentication.AuthenticationException: Authentication failed, see inner exception.\n" +
            " ---> System.Security.Authentication.AuthenticationException: Certificate failed chain validation. " +
            "Error(s): 'self-signed certificate, [Status: UntrustedRoot]\n'.\n" +
            "Error Number:-2146893019,State:0,Class:20"
        },
        {
            "ef.dll output of a scaffold on SqlClient 5.1",
            "Scaffolding process failed with exit code: 1.\n" +
            "Output: To protect potentially sensitive information in your connection string, you should move it " +
            "out of source code.\n" +
            PreLoginHandshakeFailure + "\n" +
            " ---> System.Security.Authentication.AuthenticationException: The remote certificate was rejected by the " +
            "provided RemoteCertificateValidationCallback.\n" +
            "   at System.Net.Security.SslStream.SendAuthResetSignal(ReadOnlySpan`1 alert, ExceptionDispatchInfo exception)\n" +
            "Error: "
        },
        {
            "ef.dll output of a scaffold on SqlClient 7.1",
            "Scaffolding process failed with exit code: 1.\n" +
            "Output: \n" +
            "Error: To protect potentially sensitive information in your connection string, you should move it " +
            "out of source code.\n" +
            PreLoginHandshakeFailure + "\n" +
            " ---> System.Security.Authentication.AuthenticationException: Authentication failed, see inner exception.\n" +
            " ---> System.Security.Authentication.AuthenticationException: Certificate failed chain validation. " +
            "Error(s): 'self-signed certificate, [Status: UntrustedRoot]\n'."
        },
        {
            "Native networking on Windows, untrusted root",
            "Microsoft.Data.SqlClient.SqlException (0x80131904): A connection was successfully established with the " +
            "server, but then an error occurred during the login process. (provider: SSL Provider, error: 0 - The " +
            "certificate chain was issued by an authority that is not trusted.)\n" +
            " ---> System.ComponentModel.Win32Exception (0x80090325): The certificate chain was issued by an " +
            "authority that is not trusted.\n" +
            "Error Number:-2146893019,State:0,Class:20"
        },
        {
            "Native networking on Windows in another language",
            "Microsoft.Data.SqlClient.SqlException (0x80131904): Es wurde erfolgreich eine Verbindung mit dem Server " +
            "hergestellt. (provider: SSL Provider, error: 0 - Die Zertifikatkette wurde von einer nicht " +
            "vertrauenswürdigen Zertifizierungsstelle ausgestellt.)\n" +
            "Error Number:-2146893019,State:0,Class:20"
        },
        {
            "Native networking on Windows, expired certificate",
            "Microsoft.Data.SqlClient.SqlException (0x80131904): (provider: SSL Provider, error: 0 - The received " +
            "certificate has expired.)\n" +
            "Error Number:-2146893016,State:0,Class:20"
        },
        {
            "Native networking on Windows, name mismatch",
            "Microsoft.Data.SqlClient.SqlException (0x80131904): (provider: SSL Provider, error: 0 - The target " +
            "principal name is incorrect.)\n" +
            "Error Number:-2146893022,State:0,Class:20"
        },
    };

    public static TheoryData<string, string> OtherErrors => new()
    {
        {
            "TLS protocol mismatch on managed networking",
            PreLoginHandshakeFailure + "\n" +
            " ---> System.Security.Authentication.AuthenticationException: Authentication failed because the remote " +
            "party sent a TLS alert: 'ProtocolVersion'.\n" +
            "Error Number:-2146893019,State:0,Class:20"
        },
        {
            "Kerberos failure of Windows sign-in",
            "Microsoft.Data.SqlClient.SqlException (0x80131904): The target principal name is incorrect.  Cannot " +
            "generate SSPI context.\n" +
            "Error Number:-2146893022,State:0,Class:20"
        },
        {
            "Wrong password",
            "Microsoft.Data.SqlClient.SqlException (0x80131904): Login failed for user 'sa'.\n" +
            "Error Number:18456,State:1,Class:14"
        },
        {
            "Unknown host",
            "Microsoft.Data.SqlClient.SqlException (0x80131904): A network-related or instance-specific error " +
            "occurred while establishing a connection to SQL Server. (provider: TCP Provider, error: 35 - An " +
            "internal exception was caught)\n" +
            " ---> System.Net.Sockets.SocketException (00000001, 11): Resource temporarily unavailable\n" +
            "Error Number:11,State:0,Class:20"
        },
        {
            "Entra sign-in provider missing",
            "Scaffolding process failed with exit code: 1.\n" +
            "Output: System.NotSupportedException: Cannot find an authentication provider for " +
            "'ActiveDirectoryDefault'. Install the 'Microsoft.Data.SqlClient.Extensions.Azure' NuGet package"
        },
    };

    [Theory]
    [MemberData(nameof(UntrustedCertificateErrors))]
    public void IsUntrustedCertificate_RecognizesCertificateFailures(string source, string errorText)
    {
        Assert.True(MsSqlServerConnectionErrors.IsUntrustedCertificate(errorText), source);
    }

    [Theory]
    [MemberData(nameof(OtherErrors))]
    public void IsUntrustedCertificate_IgnoresOtherFailures(string source, string errorText)
    {
        Assert.False(MsSqlServerConnectionErrors.IsUntrustedCertificate(errorText), source);
    }

    [Fact]
    public void Explain_PutsTheHintBeforeTheOriginalMessage()
    {
        var exception = new Exception(
            "A connection was successfully established with the server, but then an error occurred during the " +
            "pre-login handshake.",
            new AuthenticationException("The remote certificate was rejected by the provided " +
                                        "RemoteCertificateValidationCallback."));

        var explanation = MsSqlServerConnectionErrors.Explain(exception);

        Assert.Equal($"{MsSqlServerConnectionErrors.UntrustedCertificateHint}\n\n{exception.Message}", explanation);
    }

    [Fact]
    public void Explain_ReturnsNullForAnUnrecognizedFailure()
    {
        var exception = new Exception("Login failed for user 'sa'.");

        Assert.Null(MsSqlServerConnectionErrors.Explain(exception));
    }

    [Fact]
    public void UntrustedCertificateHint_NamesTheCheckbox()
    {
        Assert.Contains("\"Trust server certificate\"", MsSqlServerConnectionErrors.UntrustedCertificateHint);
    }
}
