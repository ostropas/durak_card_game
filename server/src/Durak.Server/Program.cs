using Durak.Contracts;
using Durak.Matches;
using Durak.Persistence;
using Durak.Server;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var firebaseProjectId = builder.Configuration["Firebase:ProjectId"] ?? throw new InvalidOperationException("Firebase:ProjectId is not configured.");
var databaseConnection = builder.Configuration.GetConnectionString("Durak") ?? throw new InvalidOperationException("ConnectionStrings:Durak is not configured.");

// Cloud Run kills the process 10 seconds after SIGTERM.
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(8));
builder.Services.Configure<RealtimeOptions>(builder.Configuration.GetSection("Realtime"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BaseConfigurationManager>(_ => new ConfigurationManager<OpenIdConnectConfiguration>(
    IdTokenVerifier.MetadataAddress(firebaseProjectId),
    new OpenIdConnectConfigurationRetriever(),
    new HttpClient { Timeout = TimeSpan.FromSeconds(5) }));
builder.Services.AddSingleton(services => ActivatorUtilities.CreateInstance<IdTokenVerifier>(services, firebaseProjectId));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<BaseConfigurationManager>((options, signingKeys) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = IdTokenVerifier.ValidationOf(firebaseProjectId, signingKeys);
    });
builder.Services.AddAuthorization();
builder.Services.AddDbContextFactory<DurakDbContext>(options => options.UseNpgsql(databaseConnection).UseSnakeCaseNamingConvention());
builder.Services.AddSingleton<PlayerStore>();
builder.Services.AddSingleton<IPlayerProfiles>(services => services.GetRequiredService<PlayerStore>());
builder.Services.AddSingleton<TableStore>();
builder.Services.AddSingleton<ITableCatalog>(services => services.GetRequiredService<TableStore>());
builder.Services.AddSingleton<MatchStore>();
builder.Services.AddSingleton<ShopStore>();
builder.Services.AddSingleton<CheatStore>();
builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection("Payments"));
builder.Services.AddSingleton<IPaymentVerifier, TestPaymentVerifier>();
builder.Services.AddSingleton<PlayerConnections>();
builder.Services.AddSingleton<IPlayerMessenger>(services => services.GetRequiredService<PlayerConnections>());
builder.Services.Configure<MatchOptions>(builder.Configuration.GetSection("Matches"));
builder.Services.AddSingleton(services => services.GetRequiredService<IOptions<MatchOptions>>().Value);
builder.Services.AddSingleton<IMatchLog, MatchLog>();
builder.Services.AddSingleton<IMatchResults, MatchResults>();
builder.Services.AddSingleton<MatchRegistry>();
builder.Services.AddSingleton<Matchmaker>();
builder.Services.AddSingleton<RealtimeEndpoint>();

var app = builder.Build();

await using (var database = await app.Services.GetRequiredService<IDbContextFactory<DurakDbContext>>().CreateDbContextAsync())
{
    await database.Database.MigrateAsync();
}

app.UseWhen(context => context.Request.Path.StartsWithSegments("/v1"), api => api.UseMiddleware<SigningKeysMiddleware>());
app.UseAuthentication();
app.UseAuthorization();
app.UseWebSockets();
app.MapGet("/health", () => Results.Ok(new { Status = "ok", ProtocolVersion = ProtocolVersion.Current }));
app.MapGet("/v1/tables", TablesEndpoint.GetAsync).RequireAuthorization();
app.MapPut("/v1/profile", ProfileEndpoint.PutAsync).RequireAuthorization();
app.MapPut("/v1/looks", LooksEndpoint.PutAsync).RequireAuthorization();
app.MapGet("/v1/shop", ShopEndpoint.GetAsync).RequireAuthorization();
app.MapPost("/v1/shop/purchases", ShopEndpoint.BuyAsync).RequireAuthorization();
app.MapPost("/v1/shop/payments", ShopEndpoint.PayAsync).RequireAuthorization();
if (app.Configuration.GetValue<bool>("Cheats:Enabled"))
{
    app.MapPost("/v1/cheats", CheatEndpoint.PostAsync).RequireAuthorization();
}

app.MapGet("/ws", (HttpContext context, RealtimeEndpoint endpoint) => endpoint.HandleAsync(context));

await app.RunAsync();
