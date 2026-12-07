using BracketForge.Web.Models;
using BracketForge.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace BracketForge.Web.Data;

/// <summary>
/// Applies schema initialization/migrations on startup and seeds an initial demo tournament if empty.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TournamentDbContext>();
        var tournamentService = scope.ServiceProvider.GetRequiredService<ITournamentService>();

        if (db.Database.IsSqlServer())
        {
            logger.LogInformation("Applying pending EF Core SQL Server migrations");
            await db.Database.MigrateAsync();
        }
        else
        {
            logger.LogInformation("Ensuring relational schema exists for provider {Provider}", db.Database.ProviderName);
            await db.Database.EnsureCreatedAsync();
        }

        if (!await db.Tournaments.AnyAsync())
        {
            logger.LogInformation("Database empty; seeding starter 8-seed demo tournament");
            await tournamentService.CreateTournamentAsync(new CreateTournamentRequest(
                Name: "Campus Winter Ping Pong Open",
                GameOrSport: "Table Tennis",
                Participants:
                [
                    new(1, "Ada Lovelace", "ADA"),
                    new(2, "Alan Turing", "TUR"),
                    new(3, "Grace Hopper", "HOP"),
                    new(4, "Edsger Dijkstra", "DIJ"),
                    new(5, "Margaret Hamilton", "HAM"),
                    new(6, "Donald Knuth", "KNU"),
                    new(7, "Barbara Liskov", "LIS"),
                    new(8, "Tim Berners-Lee", "TBL")
                ]));
        }
    }
}
