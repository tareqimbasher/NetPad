using System.Text.RegularExpressions;

namespace NetPad.Apps.Data.EntityFrameworkCore.DataConnections.MsSqlServer;

/// <summary>
/// Recognizes SQL Server connection failures that the user can fix in the connection's settings.
/// </summary>
internal static class MsSqlServerConnectionErrors
{
    public const string UntrustedCertificateHint =
        "The server's certificate is not trusted. If the server uses a self-signed certificate, tick " +
        "\"Trust server certificate\" on the connection.";

    // Schannel errors that native networking on Windows reports as the error number
    private const int UntrustedRootErrorNumber = -2146893019;
    private const int ExpiredCertificateErrorNumber = -2146893016;
    private const int WrongPrincipalErrorNumber = -2146893022;

    // Managed networking (Linux, macOS) puts the cause in an inner AuthenticationException. Its wording changes
    // between driver versions but always mentions the certificate, unlike other TLS failures such as a protocol
    // version the server does not accept.
    private static readonly Regex _rejectedCertificate = new(
        @"AuthenticationException: [^\r\n]*certificate",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex _errorNumber = new(
        @"Error Number:\s*(-?\d+)",
        RegexOptions.CultureInvariant);

    public static string? Explain(Exception exception)
    {
        return IsUntrustedCertificate(exception.ToString())
            ? $"{UntrustedCertificateHint}\n\n{exception.Message}"
            : null;
    }

    /// <summary>
    /// Expects the full error text, including inner exceptions, as <see cref="Exception.ToString"/> writes it.
    /// </summary>
    public static bool IsUntrustedCertificate(string errorText)
    {
        if (errorText.Contains("AuthenticationException", StringComparison.Ordinal))
        {
            return _rejectedCertificate.IsMatch(errorText);
        }

        // Native networking on Windows has no AuthenticationException and words its messages in the language of the
        // operating system, so the error number is the reliable sign.
        var errorNumbers = _errorNumber.Matches(errorText)
            .Select(match => int.TryParse(match.Groups[1].Value, out var number) ? number : 0)
            .ToHashSet();

        if (errorNumbers.Contains(UntrustedRootErrorNumber) || errorNumbers.Contains(ExpiredCertificateErrorNumber))
        {
            return true;
        }

        // A name mismatch shares its number with Kerberos failures of Windows sign-in, so it only counts when the TLS
        // layer reported it.
        return errorNumbers.Contains(WrongPrincipalErrorNumber)
               && errorText.Contains("SSL Provider", StringComparison.OrdinalIgnoreCase);
    }
}
