using FileService.Infrastructure.Postgres.Database;
using FileService.WEB.Configurations;
using FileService.WEB.Endpoints;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Shared.Framework.Hosting;
using Shared.Framework.Middlewares;

Log.Logger = SharedHosting.CreateBootstrapLogger();
SharedHosting.EnableSerilogSelfLog();

try
{
    Log.Information("Starting web application");

    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddProgramDependencies(builder.Configuration);

    var app = builder.Build();

    if (!app.Environment.IsEnvironment("Testing"))
    {
        using IServiceScope scope = app.Services.CreateScope();
        FileServiceDbContext dbContext = scope.ServiceProvider.GetRequiredService<FileServiceDbContext>();
        await dbContext.Database.MigrateAsync().ConfigureAwait(false);
    }

    app.UseSharedSerilogRequestLogging();
    app.UseExceptionMiddleware();
    app.MapControllers();
    app.MapMediaAssetsEndpoints();
    app.MapSharedHealthChecks();
    app.MapSharedApiDocs();

    await app.RunAsync().ConfigureAwait(false);
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync().ConfigureAwait(false);
}

#pragma warning disable S1118 // The partial declaration makes Program visible to WebApplicationFactory.
public partial class Program { }
#pragma warning restore S1118
