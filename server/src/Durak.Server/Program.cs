using Durak.Contracts;
using Durak.Matches;
using Durak.Server;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var firebaseProjectId = builder.Configuration["Firebase:ProjectId"] ?? throw new InvalidOperationException("Firebase:ProjectId is not configured.");

// Cloud Run kills the process 10 seconds after SIGTERM.
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(8));
builder.Services.Configure<RealtimeOptions>(builder.Configuration.GetSection("Realtime"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BaseConfigurationManager>(_ => new ConfigurationManager<OpenIdConnectConfiguration>(
    IdTokenVerifier.MetadataAddress(firebaseProjectId),
    new OpenIdConnectConfigurationRetriever(),
    new HttpClient { Timeout = TimeSpan.FromSeconds(5) }));
builder.Services.AddSingleton(services => ActivatorUtilities.CreateInstance<IdTokenVerifier>(services, firebaseProjectId));
builder.Services.AddSingleton<PlayerConnections>();
builder.Services.AddSingleton<IPlayerMessenger>(services => services.GetRequiredService<PlayerConnections>());
builder.Services.Configure<MatchOptions>(builder.Configuration.GetSection("Matches"));
builder.Services.AddSingleton(services => services.GetRequiredService<IOptions<MatchOptions>>().Value);
builder.Services.AddSingleton<MatchRegistry>();
builder.Services.AddSingleton<Matchmaker>();
builder.Services.AddSingleton<RealtimeEndpoint>();

var app = builder.Build();

app.UseWebSockets();
app.MapGet("/health", () => Results.Ok(new { Status = "ok", ProtocolVersion = ProtocolVersion.Current }));
app.MapGet("/ws", (HttpContext context, RealtimeEndpoint endpoint) => endpoint.HandleAsync(context));

app.Run();
