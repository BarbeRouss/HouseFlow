using HouseFlow.Application.Common;

namespace HouseFlow.API.Middleware;

/// <summary>
/// Answers <b>413</b> to a request whose declared <c>Content-Length</c> exceeds
/// <see cref="RequestLimits.MaxBodyBytes"/> (issue #538), before anything reads the body. The body of the
/// response is the ProblemDetails written by <c>UseStatusCodePages</c> (no internal detail). It runs after CORS,
/// so the browser can read the 413. Kestrel enforces the same limit on every body, chunked ones included
/// (<c>Program.cs</c>); this middleware is what the in-memory test server exercises, and a cheap early exit
/// in production. An endpoint-level <c>[RequestSizeLimit]</c> (e.g. 16 KB on <c>/connect/register</c>) is
/// applied later and stays stricter.
/// </summary>
public sealed class RequestBodyLimitMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.ContentLength is > RequestLimits.MaxBodyBytes)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return Task.CompletedTask;
        }

        return next(context);
    }
}
