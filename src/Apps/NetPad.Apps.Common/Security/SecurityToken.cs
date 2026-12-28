using System.Security.Cryptography;
using System.Text;

namespace NetPad.Apps.Security;

/// <summary>
/// Generates and validates a per-process security token used to authenticate
/// requests to the local HTTP backend.
/// </summary>
public class SecurityToken
{
    private const string DevToken = "dev";
    private readonly byte[] _tokenBytes;
    private readonly byte[] _filesCookieValueBytes;

    public SecurityToken()
    {
        Token = GenerateToken();
        _tokenBytes = Encoding.UTF8.GetBytes(Token);
        FilesCookieValue = Convert.ToHexString(HMACSHA256.HashData(_tokenBytes, "netpad-files-cookie"u8)).ToLowerInvariant();
        _filesCookieValueBytes = Encoding.UTF8.GetBytes(FilesCookieValue);
    }

    public string Token { get; }

    /// <summary>
    /// A value derived from <see cref="Token"/> that is only accepted for reading files through <c>/files</c>. It goes
    /// in a cookie, and browsers send cookies to every port on localhost, so it must not reveal the token itself.
    /// </summary>
    public string FilesCookieValue { get; }

    public bool Validate(string? candidate)
    {
        if (candidate == null)
        {
            return false;
        }

#if DEBUG
        if (candidate == DevToken)
        {
            return true;
        }
#endif

        return FixedTimeEquals(candidate, _tokenBytes);
    }

    public bool ValidateFilesCookie(string? candidate)
    {
        return candidate != null && FixedTimeEquals(candidate, _filesCookieValueBytes);
    }

    private static bool FixedTimeEquals(string candidate, byte[] expected)
    {
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), expected);
    }

    private static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
