using System.ComponentModel.DataAnnotations;
using BracketForge.Web.Models;

namespace BracketForge.Web.Models;

public sealed record SeededParticipantInput(
    [Range(1, 16)] int Seed,
    [Required, StringLength(80, MinimumLength = 1)] string Name,
    [StringLength(16)] string? Tag = null);

public sealed record CreateTournamentRequest(
    [Required, StringLength(120, MinimumLength = 2)] string Name,
    [Required, StringLength(60, MinimumLength = 2)] string GameOrSport,
    [Required] IReadOnlyList<SeededParticipantInput> Participants);

public sealed record SubmitMatchScoreRequest(
    [Range(0, 9999)] int ScoreA,
    [Range(0, 9999)] int ScoreB);

public sealed record ParticipantDto(
    Guid Id,
    int Seed,
    string Name,
    string? Tag);

public sealed record BracketMatchDto(
    Guid Id,
    int Round,
    int MatchNumber,
    string Label,
    Guid? ParticipantAId,
    string? ParticipantAName,
    int? ParticipantASeed,
    Guid? ParticipantBId,
    string? ParticipantBName,
    int? ParticipantBSeed,
    int? ScoreA,
    int? ScoreB,
    Guid? WinnerId,
    string? WinnerName,
    MatchStatus Status,
    Guid? NextMatchId,
    int? NextMatchSlot,
    DateTimeOffset? CompletedAtUtc);

public sealed record TournamentSummaryDto(
    Guid Id,
    string Name,
    string GameOrSport,
    int ParticipantCount,
    int BracketSlots,
    int TotalRounds,
    TournamentStatus Status,
    string? ChampionName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    int CompletedMatches,
    int TotalPlayableMatches);

public sealed record TournamentDetailDto(
    Guid Id,
    string Name,
    string GameOrSport,
    int ParticipantCount,
    int BracketSlots,
    int TotalRounds,
    TournamentStatus Status,
    Guid? ChampionParticipantId,
    string? ChampionName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<ParticipantDto> Participants,
    IReadOnlyList<BracketMatchDto> Matches);
