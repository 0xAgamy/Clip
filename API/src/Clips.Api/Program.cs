using Clips.Api.Extensions;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Configuration.AddJsonFile("Env/config.json");

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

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
    await app.EnsureBucketCorsAsync();
    app.UseApiPipeline();

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Clips API terminated unexpectedly.");
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}
