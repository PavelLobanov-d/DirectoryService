using DirectoryService.Core.Database;
using DirectoryService.Domain.shared;
using DirectoryService.FileServiceAdapter;
using DirectoryService.Infrastructure.PostgreSQL;
using DirectoryService.Infrastructure.PostgreSQL.Database;
using DirectoryService.Web;
using dotenv.net;
using FileService.Contracts;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = SharedHosting.CreateBootstrapLogger();
SharedHosting.EnableSerilogSelfLog();

try
{
    Log.Information("Starting web application");

    var builder = WebApplication.CreateBuilder(args);
    builder.Configuration
        .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
        .AddEnvironmentVariables();

    string? urls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
    if (!string.IsNullOrWhiteSpace(urls))
        builder.WebHost.UseUrls(urls);

    DotEnv.Load();
    string? connectionString = Environment.GetEnvironmentVariable("DIRECTORY_SERVICE_CONNECTIONSTRING");

    if (connectionString == null)
        throw new DSException("Не указана строка подключения");

    builder.Services.AddProgramDependencies(builder.Configuration);

    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.WithOrigins("http://localhost:3000")
                .AllowAnyHeader()
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE");
        });
    });

    builder.Services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>(_ => new NpgsqlConnectionFactory(connectionString));
    builder.Services.AddDbContext<DirectoryServiceDbContext>(options =>
        options.UseNpgsql(connectionString));
    builder.Services.AddScoped<IDirectoryServiceDbContext>(provider =>
        provider.GetRequiredService<DirectoryServiceDbContext>());
    builder.Services.AddScoped<IReadDbContext>(provider =>
        provider.GetRequiredService<DirectoryServiceDbContext>());

    WebApplication app = builder.Build();

    app.UseSharedSerilogRequestLogging();

    app.UseCors();

    app.UseExceptionMiddleware();

    app.MapGet("/", () => "Yellow Submarine");

    app.MapControllers();

    app.MapSharedHealthChecks();

    app.MapSharedApiDocs();

    app.MapGet("/guid", () => $"{Guid.CreateVersion7()}");

    app.MapGet("/api/integration/files/{fileId:guid}", async (
        Guid fileId,
        FileServiceConsumer consumer,
        CancellationToken cancellationToken) =>
    {
        FileServiceResult<FileMetadata> result = await consumer
            .GetMetadataAsync(fileId, cancellationToken)
            .ConfigureAwait(false);

        return result.Match(
            metadata => Results.Ok(metadata),
            error => Results.Problem(
                title: error.Code,
                detail: error.Message,
                statusCode: error.Kind switch
                {
                    FileServiceErrorKind.Network or FileServiceErrorKind.Timeout or FileServiceErrorKind.CircuitOpen =>
                        StatusCodes.Status503ServiceUnavailable,
                    FileServiceErrorKind.NotFound => StatusCodes.Status404NotFound,
                    FileServiceErrorKind.Validation => StatusCodes.Status400BadRequest,
                    _ => error.HttpStatusCode ?? StatusCodes.Status502BadGateway,
                }));
    });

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


public partial class Program { }
