using Clips.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("Env/config.json");

builder.Services
    .AddApiServices()
    .AddDatabase(builder.Configuration)
    .AddApplicationServices()
    .AddAuthenticationServices(builder.Configuration)
    .AddApplicationSettings()
    .AddStorage();

var app = builder.Build();

await app.SeedRolesAsync();
await app.SeedAdminAsync();
await app.SeedGamesAsync();
app.UseApiPipeline();

app.Run();
