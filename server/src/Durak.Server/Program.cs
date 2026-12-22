using Durak.Contracts;
using Durak.Server;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Cloud Run kills the process 10 seconds after SIGTERM.
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(8));
builder.Services.AddSingleton<EchoEndpoint>();
builder.Services.AddRateLimiter(options => options.AddConcurrencyLimiter(
    EchoEndpoint.ConnectionPolicy,
    limiter => limiter.PermitLimit = EchoEndpoint.MaxConnections));

var app = builder.Build();

app.UseWebSockets();
app.UseRateLimiter();
app.MapGet("/health", () => Results.Ok(new { Status = "ok", ProtocolVersion = ProtocolVersion.Current }));
app.MapGet("/ws", (HttpContext context, EchoEndpoint echo) => echo.HandleAsync(context))
    .RequireRateLimiting(EchoEndpoint.ConnectionPolicy);

app.Run();
