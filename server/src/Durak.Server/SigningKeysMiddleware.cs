using Microsoft.Extensions.Options;

namespace Durak.Server;

// Without the keys JwtBearer answers 401 to a valid token.
internal sealed class SigningKeysMiddleware(RequestDelegate next, IdTokenVerifier verifier, TimeProvider time, IOptions<RealtimeOptions> options)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (await HasKeysAsync(context.RequestAborted))
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    }

    private async Task<bool> HasKeysAsync(CancellationToken aborted)
    {
        using var limit = new CancellationTokenSource(options.Value.HelloDeadline, time);
        return await verifier.LoadKeysAsync(limit.Token, aborted);
    }
}
