using Durak.Contracts;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { Status = "ok", ProtocolVersion = ProtocolVersion.Current }));

app.Run();
