using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Durak.Server.IntegrationTests.Support;

internal sealed class OpenRequests : IStartupFilter
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (context, handle) =>
            {
                Interlocked.Increment(ref _count);
                try
                {
                    await handle(context);
                }
                finally
                {
                    Interlocked.Decrement(ref _count);
                }
            });
            next(app);
        };
    }
}
