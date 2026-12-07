using System.ComponentModel.DataAnnotations;

namespace BracketForge.Web.Models;

/// <summary>
/// Represents a single-elimination tournament with 8 to 16 seeded participants.
/// </summary>
public class Tournament
{
    public Guid Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(60)]
    public string GameOrSport { get; set; } = string.Empty;

    /// <summary>
    /// Number of seeded participants (between 8 and 16).
    /// </summary>
    public int ParticipantCount { get; set; }

    /// <summary>
    /// Bracket capacity (8 or 16) determining total rounds.
    /// </summary>
    public int BracketSlots { get; set; }

    public int TotalRounds { get; set; }

    public TournamentStatus Status { get; set; } = TournamentStatus.InProgress;

    public Guid? ChampionParticipantId { get; set; }
    public Participant? ChampionParticipant { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }

    [ConcurrencyCheck]
    public int Version { get; set; } = 1;

    public ICollection<Participant> Participants { get; set; } = new List<Participant>();
    public ICollection<BracketMatch> Matches { get; set; } = new List<BracketMatch>();
}
