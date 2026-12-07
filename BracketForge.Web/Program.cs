using System.Text.Json.Serialization;
using BracketForge.Web.Data;
using BracketForge.Web.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var providerOverride = builder.Configuration["Database:Provider"];

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string 'ConnectionStrings:DefaultConnection' is not configured. " +
        "Set it via Azure App Service Configuration / Key Vault or appsettings.Development.json.");
}

var useSqlite = string.Equals(providerOverride, "Sqlite", StringComparison.OrdinalIgnoreCase)
    || (string.IsNullOrWhiteSpace(providerOverride)
        && connectionString.Contains(".db", StringComparison.OrdinalIgnoreCase));

builder.Services.AddDbContext<TournamentDbContext>(options =>
{
    if (useSqlite)
    {
        options.UseSqlite(connectionString);
    }
    else
    {
        options.UseSqlServer(connectionString, sql =>
            sql.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorNumbersToAdd: null));
    }
});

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
    app.UseHsts();
}

app.UseHttpsRedirection();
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

public partial class Program { }
