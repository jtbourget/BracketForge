using System.ComponentModel.DataAnnotations;

namespace BracketForge.Web.Models;

/// <summary>
/// Seeded competitor or team enrolled in a tournament.
/// </summary>
public class Participant
{
    public Guid Id { get; set; }

    public Guid TournamentId { get; set; }
    public Tournament? Tournament { get; set; }

    /// <summary>
    /// Tournament seed rank (1 is highest seed).
    /// </summary>
    public int Seed { get; set; }

    [Required]
    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(16)]
    public string? Tag { get; set; }
}
