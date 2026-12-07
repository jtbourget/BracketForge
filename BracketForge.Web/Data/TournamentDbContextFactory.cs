using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BracketForge.Web.Data;

/// <summary>
/// Design-time factory for generating Azure SQL / SQL Server EF Core migrations and bundles.
/// </summary>
public class TournamentDbContextFactory : IDesignTimeDbContextFactory<TournamentDbContext>
{
    public TournamentDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TournamentDbContext>();
        optionsBuilder.UseSqlServer(
            "Server=(localdb)\\mssqllocaldb;Database=BracketForgeDesign;Trusted_Connection=True;");
        return new TournamentDbContext(optionsBuilder.Options);
    }
}
