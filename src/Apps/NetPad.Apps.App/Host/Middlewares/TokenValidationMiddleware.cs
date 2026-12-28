using System.IO;
using Microsoft.AspNetCore.Http;
using NetPad.Apps.Security;

namespace NetPad.Host.Middlewares;

public class TokenValidationMiddleware(RequestDelegate next, SecurityToken securityToken)
{
    private static readonly PathString _identifierPath = new("/app/identifier");
    private static readonly PathString _filesPath = new("/files");

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsExempt(context))
        {
            await next(context);
            return;
        }

        if (securityToken.Validate(ExtractToken(context)))
        {
            // A request that matches no endpoint gets the SPA page.
            if (context.GetEndpoint() == null)
            {
                AppendFilesCookie(context);
            }
        }
        else if (!HasValidFilesCookie(context))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next(context);
    }

    private static bool IsExempt(HttpContext context)
    {
        var path = context.Request.Path;

        if (path.StartsWithSegments(_identifierPath))
        {
            return true;
        }

#if DEBUG
        if (path.StartsWithSegments("/swagger"))
        {
            return true;
        }

        // The webpack dev server serves static assets (.js, .css, .woff, etc.) through UseSpa(), after this
        // middleware. In release, UseSpaStaticFiles() serves them before it. An API route can also have a dot in its
        // path, so only requests that match no endpoint are exempt.
        if (context.GetEndpoint() == null && Path.HasExtension(path.Value))
        {
            return true;
        }
#endif

        return false;
    }

    // The <img>, <video> and <audio> tags that show dumped files can't send the token, so /files also accepts a cookie.
    private bool HasValidFilesCookie(HttpContext context)
    {
        var request = context.Request;

        return (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
               && request.Path.StartsWithSegments(_filesPath)
               && securityToken.ValidateFilesCookie(request.Cookies[GetFilesCookieName(context)]);
    }

    private void AppendFilesCookie(HttpContext context)
    {
        // Not marked Secure because the backend is plain http.
        context.Response.Cookies.Append(GetFilesCookieName(context), securityToken.FilesCookieValue, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Path = _filesPath
        });
    }

    // Browsers share cookies between all ports on localhost, so each running backend needs its own cookie name.
    private static string GetFilesCookieName(HttpContext context) => $"netpad-files-{context.Connection.LocalPort}";

    private static string? ExtractToken(HttpContext context)
    {
        // Query parameter: ?token=xxx
        string? token = context.Request.Query["token"];
        if (!string.IsNullOrEmpty(token)) return token;

        // SignalR sends token as ?access_token=xxx
        token = context.Request.Query["access_token"];
        if (!string.IsNullOrEmpty(token)) return token;

        // Header: X-NetPad-Token
        token = context.Request.Headers["X-NetPad-Token"];
        if (!string.IsNullOrEmpty(token)) return token;

        // Authorization: Bearer xxx
        string? auth = context.Request.Headers.Authorization;
        if (auth != null && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return auth["Bearer ".Length..];
        }

        return null;
    }
}
