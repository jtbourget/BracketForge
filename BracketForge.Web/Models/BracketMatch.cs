using System.ComponentModel.DataAnnotations;

namespace BracketForge.Web.Models;

/// <summary>
/// Node in a single-elimination bracket tree linking two participants to a downstream match.
/// </summary>
public class BracketMatch
{
    public Guid Id { get; set; }

    public Guid TournamentId { get; set; }
    public Tournament? Tournament { get; set; }

    public int Round { get; set; }
    public int MatchNumber { get; set; }

    [Required]
    [MaxLength(64)]
    public string Label { get; set; } = string.Empty;

    public Guid? ParticipantAId { get; set; }
    public Participant? ParticipantA { get; set; }

    public Guid? ParticipantBId { get; set; }
    public Participant? ParticipantB { get; set; }

    public int? ScoreA { get; set; }
    public int? ScoreB { get; set; }

    public Guid? WinnerId { get; set; }
    public Participant? Winner { get; set; }

    public MatchStatus Status { get; set; } = MatchStatus.Pending;

    public Guid? NextMatchId { get; set; }
    public BracketMatch? NextMatch { get; set; }

    /// <summary>
    /// Target slot in <see cref="NextMatch"/> (1 = ParticipantA, 2 = ParticipantB).
    /// </summary>
    public int? NextMatchSlot { get; set; }

    public DateTimeOffset? CompletedAtUtc { get; set; }

    [ConcurrencyCheck]
    public int Version { get; set; } = 1;
}
