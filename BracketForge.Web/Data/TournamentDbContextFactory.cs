using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BracketForge.Web.Data;

/// <summary>
/// Design-time factory for generating PostgreSQL EF Core migrations for Azure Database for PostgreSQL.
/// </summary>
public class TournamentDbContextFactory : IDesignTimeDbContextFactory<TournamentDbContext>
{
    public TournamentDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TournamentDbContext>();
        optionsBuilder.UseNpgsql(
            "Host=localhost;Database=bracketforge_design;Username=postgres;Password=postgres",
            npgsql => npgsql.MigrationsHistoryTable("__bf_ef_migrations_history"));
        return new TournamentDbContext(optionsBuilder.Options);
    }
}
