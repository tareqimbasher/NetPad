using Microsoft.AspNetCore.Http;
using NetPad.Apps.Security;
using NetPad.Host.Middlewares;

namespace NetPad.Apps.App.Tests.Host.Middlewares;

public class TokenValidationMiddlewareTests
{
    private const string FilesPath = "/files/%2Fhome%2Fuser%2F.ssh%2Fid_ed25519";

    private readonly SecurityToken _securityToken = new();

    [Theory]
    [InlineData(FilesPath)]
    [InlineData("/files/%2Fhome%2Fuser%2Fnotes.txt")]
    [InlineData("/scripts/some.script")]
    public async Task DottedPathOfMatchedRoute_WithoutToken_IsRejected(string path)
    {
        var context = CreateContext(path);

        Assert.False(await PassesAsync(context));
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task FilesCookieFromSpaPage_IsAcceptedForFiles()
    {
        var context = CreateContext(FilesPath);
        context.Request.Headers.Cookie = await GetFilesCookieFromSpaPageAsync();

        Assert.True(await PassesAsync(context));
    }

    [Theory]
    [InlineData("GET", "/settings")]
    [InlineData("GET", "/filesystem")]
    [InlineData("POST", FilesPath)]
    public async Task FilesCookieFromSpaPage_IsRejectedForAnythingElse(string method, string path)
    {
        var context = CreateContext(path);
        context.Request.Method = method;
        context.Request.Headers.Cookie = await GetFilesCookieFromSpaPageAsync();

        Assert.False(await PassesAsync(context));
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task WrongFilesCookieValue_IsRejected()
    {
        var cookieName = (await GetFilesCookieFromSpaPageAsync()).Split('=')[0];
        var context = CreateContext(FilesPath);
        context.Request.Headers.Cookie = $"{cookieName}={_securityToken.Token}";

        Assert.False(await PassesAsync(context));
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    private async Task<string> GetFilesCookieFromSpaPageAsync()
    {
        var context = CreateContext("/", matchesEndpoint: false);
        context.Request.QueryString = new QueryString($"?token={_securityToken.Token}");

        Assert.True(await PassesAsync(context));

        return context.Response.Headers.SetCookie.ToString().Split(';')[0];
    }

    private async Task<bool> PassesAsync(HttpContext context)
    {
        var passed = false;
        var middleware = new TokenValidationMiddleware(_ =>
        {
            passed = true;
            return Task.CompletedTask;
        }, _securityToken);

        await middleware.InvokeAsync(context);

        return passed;
    }

    private static DefaultHttpContext CreateContext(string path, bool matchesEndpoint = true)
    {
        var context = new DefaultHttpContext
        {
            Request = { Method = HttpMethods.Get, Path = path }
        };

        if (matchesEndpoint)
        {
            context.SetEndpoint(new Endpoint(null, null, null));
        }

        return context;
    }
}
