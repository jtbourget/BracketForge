using BracketForge.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace BracketForge.Web.Data;

/// <summary>
/// EF Core database context for tournaments, seeded participants, and bracket matches.
/// </summary>
public class TournamentDbContext : DbContext
{
    public TournamentDbContext(DbContextOptions<TournamentDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<BracketMatch> Matches => Set<BracketMatch>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Tournament>(entity =>
        {
            entity.ToTable("bf_tournaments");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Name).IsRequired().HasMaxLength(120);
            entity.Property(t => t.GameOrSport).IsRequired().HasMaxLength(60);
            entity.Property(t => t.Status).HasConversion<string>().HasMaxLength(24);
            entity.HasIndex(t => t.CreatedAtUtc);

            entity.HasOne(t => t.ChampionParticipant)
                .WithMany()
                .HasForeignKey(t => t.ChampionParticipantId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Participant>(entity =>
        {
            entity.ToTable("bf_participants");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(80);
            entity.Property(p => p.Tag).HasMaxLength(16);

            entity.HasIndex(p => new { p.TournamentId, p.Seed }).IsUnique();

            entity.HasOne(p => p.Tournament)
                .WithMany(t => t.Participants)
                .HasForeignKey(p => p.TournamentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BracketMatch>(entity =>
        {
            entity.ToTable("bf_matches");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Label).IsRequired().HasMaxLength(64);
            entity.Property(m => m.Status).HasConversion<string>().HasMaxLength(24);

            entity.HasIndex(m => new { m.TournamentId, m.Round, m.MatchNumber }).IsUnique();

            entity.HasOne(m => m.Tournament)
                .WithMany(t => t.Matches)
                .HasForeignKey(m => m.TournamentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.ParticipantA)
                .WithMany()
                .HasForeignKey(m => m.ParticipantAId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(m => m.ParticipantB)
                .WithMany()
                .HasForeignKey(m => m.ParticipantBId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(m => m.Winner)
                .WithMany()
                .HasForeignKey(m => m.WinnerId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(m => m.NextMatch)
                .WithMany()
                .HasForeignKey(m => m.NextMatchId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }
}
