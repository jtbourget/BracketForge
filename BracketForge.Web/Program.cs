using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Identity;
using BracketForge.Web.Data;
using BracketForge.Web.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var providerOverride = builder.Configuration["Database:Provider"];
var pgHost = builder.Configuration["PGHOST"];

var useSqlite = string.Equals(providerOverride, "Sqlite", StringComparison.OrdinalIgnoreCase)
    || (string.IsNullOrWhiteSpace(pgHost)
        && !string.IsNullOrWhiteSpace(connectionString)
        && (connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains(":memory:", StringComparison.OrdinalIgnoreCase)));

if (useSqlite)
{
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Sqlite provider selected without ConnectionStrings:DefaultConnection.");
    }

    builder.Services.AddDbContext<TournamentDbContext>(options =>
        options.UseSqlite(connectionString));
}
else
{
    NpgsqlDataSource dataSource = BuildPostgresDataSource(builder.Configuration);
    builder.Services.AddSingleton(dataSource);
    builder.Services.AddDbContext<TournamentDbContext>(options =>
        options.UseNpgsql(dataSource, npgsql =>
        {
            npgsql.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorCodesToAdd: null);
            npgsql.MigrationsHistoryTable("__bf_ef_migrations_history");
        }));
}

builder.Services.AddScoped<IBracketSeedingService, BracketSeedingService>();
builder.Services.AddScoped<ITournamentService, TournamentService>();

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
{
    await DatabaseInitializer.InitializeAsync(app.Services, app.Logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseRouting();
app.UseAuthorization();

app.MapGet("/health", async (TournamentDbContext db, ILogger<Program> logger, CancellationToken ct) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync(ct);
        if (!canConnect)
        {
            logger.LogError("Health check failed: database unreachable");
            return Results.Json(new { status = "Unhealthy", database = "Disconnected" }, statusCode: 503);
        }

        return Results.Ok(new
        {
            status = "Healthy",
            database = "Connected",
            provider = db.Database.ProviderName,
            timestampUtc = DateTimeOffset.UtcNow
        });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Health check threw an exception while probing database");
        return Results.Json(new { status = "Unhealthy", error = "Database check failed" }, statusCode: 503);
    }
});

app.MapStaticAssets();
app.MapControllers();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();

static NpgsqlDataSource BuildPostgresDataSource(IConfiguration config)
{
    var connStr = config.GetConnectionString("DefaultConnection");
    var pgHost = config["PGHOST"];

    if (!string.IsNullOrWhiteSpace(pgHost))
    {
        var pgPort = int.TryParse(config["PGPORT"], out var port) ? port : 5432;
        var pgDb = config["PGDATABASE"] ?? "wp1_f26_s01";
        var pgUser = config["PGUSER"] ?? "id-wp1-f26-s01-runtime";
        var sslMode = Enum.TryParse<SslMode>(config["PGSSLMODE"], ignoreCase: true, out var parsedSsl)
            ? parsedSsl
            : SslMode.Require;

        var csb = new NpgsqlConnectionStringBuilder
        {
            Host = pgHost,
            Port = pgPort,
            Database = pgDb,
            Username = pgUser,
            SslMode = sslMode
        };

        var dsBuilder = new NpgsqlDataSourceBuilder(csb.ConnectionString);
        var azureClientId = config["AZURE_CLIENT_ID"];
        if (!string.IsNullOrWhiteSpace(azureClientId) &&
            pgHost.Contains("postgres.database.azure.com", StringComparison.OrdinalIgnoreCase))
        {
            var credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ManagedIdentityClientId = azureClientId
            });

            dsBuilder.UsePeriodicPasswordProvider(async (_, ct) =>
            {
                var token = await credential.GetTokenAsync(
                    new TokenRequestContext(["https://ossrdbms-aad.database.windows.net/.default"]),
                    ct);
                return token.Token;
            }, TimeSpan.FromHours(4), TimeSpan.FromSeconds(10));
        }

        return dsBuilder.Build();
    }

    if (string.IsNullOrWhiteSpace(connStr))
    {
        throw new InvalidOperationException(
            "PostgreSQL is not configured. Provide PGHOST/PGDATABASE/PGUSER + AZURE_CLIENT_ID (Azure Managed Identity) " +
            "or ConnectionStrings:DefaultConnection.");
    }

    return new NpgsqlDataSourceBuilder(connStr).Build();
}

public partial class Program { }
