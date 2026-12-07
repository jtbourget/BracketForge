using BracketForge.Web.Data;
using BracketForge.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace BracketForge.Web.Services;

public interface ITournamentService
{
    Task<IReadOnlyList<TournamentSummaryDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<TournamentDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TournamentDetailDto> CreateTournamentAsync(CreateTournamentRequest request, CancellationToken cancellationToken = default);
    Task<TournamentDetailDto> SubmitMatchScoreAsync(Guid matchId, SubmitMatchScoreRequest request, CancellationToken cancellationToken = default);
    Task<TournamentDetailDto> ResetTournamentAsync(Guid tournamentId, CancellationToken cancellationToken = default);
    Task<bool> DeleteTournamentAsync(Guid tournamentId, CancellationToken cancellationToken = default);
}

public sealed class TournamentService : ITournamentService
{
    private readonly TournamentDbContext _db;
    private readonly IBracketSeedingService _seedingService;
    private readonly ILogger<TournamentService> _logger;

    public TournamentService(
        TournamentDbContext db,
        IBracketSeedingService seedingService,
        ILogger<TournamentService> logger)
    {
        _db = db;
        _seedingService = seedingService;
        _logger = logger;
    }

    public async Task<IReadOnlyList<TournamentSummaryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var tournaments = await _db.Tournaments
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.ChampionParticipant)
            .Include(t => t.Matches)
            .ToListAsync(cancellationToken);

        return tournaments
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(MapSummary)
            .ToList();
    }

    public async Task<TournamentDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tournament = await LoadTournamentGraphAsync(id, asNoTracking: true, cancellationToken);
        return tournament is null ? null : MapDetail(tournament);
    }

    public async Task<TournamentDetailDto> CreateTournamentAsync(
        CreateTournamentRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var name = request.Name.Trim();
        var game = request.GameOrSport.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(game))
        {
            _logger.LogWarning("Rejected tournament creation due to empty name or game/sport");
            throw new ArgumentException("Tournament name and game/sport are required.");
        }

        if (request.Participants is null ||
            request.Participants.Count < BracketSeedingService.MinParticipants ||
            request.Participants.Count > BracketSeedingService.MaxParticipants)
        {
            var count = request.Participants?.Count ?? 0;
            _logger.LogWarning("Rejected tournament {TournamentName}: invalid participant count {Count}", name, count);
            throw new ArgumentException(
                $"Tournaments must have between {BracketSeedingService.MinParticipants} and {BracketSeedingService.MaxParticipants} participants.");
        }

        var normalizedInputs = NormalizeAndValidateParticipants(request.Participants, name);

        var tournamentId = Guid.NewGuid();
        var slots = _seedingService.ComputeBracketSlots(normalizedInputs.Count);
        var totalRounds = _seedingService.ComputeTotalRounds(slots);

        var tournament = new Tournament
        {
            Id = tournamentId,
            Name = name,
            GameOrSport = game,
            ParticipantCount = normalizedInputs.Count,
            BracketSlots = slots,
            TotalRounds = totalRounds,
            Status = TournamentStatus.InProgress,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        var participants = normalizedInputs
            .Select(p => new Participant
            {
                Id = Guid.NewGuid(),
                TournamentId = tournamentId,
                Seed = p.Seed,
                Name = p.Name,
                Tag = p.Tag
            })
            .ToList();

        var matches = _seedingService.BuildBracketMatches(tournamentId, participants);
        var byeCount = matches.Count(m => m.Status == MatchStatus.Bye);

        var strategy = _db.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

                _db.Tournaments.Add(tournament);
                _db.Participants.AddRange(participants);
                await _db.SaveChangesAsync(cancellationToken);

                // Insert matches without circular NextMatchId first if needed, or insert ordered from Final -> R1
                // Inserting from highest round to Round 1 ensures every NextMatchId target already exists in the DB.
                foreach (var match in matches.OrderByDescending(m => m.Round).ThenBy(m => m.MatchNumber))
                {
                    _db.Matches.Add(match);
                }

                await _db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist new tournament {TournamentName} ({TournamentId})", name, tournamentId);
            throw;
        }

        _logger.LogInformation(
            "Created tournament {TournamentId} ({TournamentName}) for {GameOrSport} with {ParticipantCount} seeds ({BracketSlots}-slot bracket, {ByeCount} R1 byes)",
            tournamentId,
            name,
            game,
            participants.Count,
            slots,
            byeCount);

        return (await GetByIdAsync(tournamentId, cancellationToken))!;
    }

    public async Task<TournamentDetailDto> SubmitMatchScoreAsync(
        Guid matchId,
        SubmitMatchScoreRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.ScoreA < 0 || request.ScoreB < 0)
        {
            _logger.LogWarning("Rejected negative score submission for Match {MatchId}: {ScoreA}-{ScoreB}",
                matchId, request.ScoreA, request.ScoreB);
            throw new ArgumentException("Scores must be zero or positive integers.");
        }

        if (request.ScoreA == request.ScoreB)
        {
            _logger.LogWarning("Rejected tied score submission for Match {MatchId}: {ScoreA}-{ScoreB}",
                matchId, request.ScoreA, request.ScoreB);
            throw new InvalidOperationException("Single-elimination matches cannot end in a tie.");
        }

        Guid tournamentId = Guid.Empty;
        var strategy = _db.Database.CreateExecutionStrategy();

        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

                var match = await _db.Matches
                    .Include(m => m.Tournament)
                    .Include(m => m.ParticipantA)
                    .Include(m => m.ParticipantB)
                    .FirstOrDefaultAsync(m => m.Id == matchId, cancellationToken);

                if (match is null)
                {
                    _logger.LogWarning("Match score submission failed: Match {MatchId} was not found", matchId);
                    throw new KeyNotFoundException($"Match '{matchId}' was not found.");
                }

                tournamentId = match.TournamentId;

                if (match.Status != MatchStatus.Ready)
                {
                    _logger.LogWarning(
                        "Rejected score submission for Match {MatchId} ({Label}) in Tournament {TournamentId}: current status is {Status}",
                        matchId, match.Label, match.TournamentId, match.Status);
                    throw new InvalidOperationException(
                        $"Match '{match.Label}' cannot be scored because its status is '{match.Status}'.");
                }

                if (!match.ParticipantAId.HasValue || !match.ParticipantBId.HasValue)
                {
                    _logger.LogWarning(
                        "Rejected score submission for Match {MatchId}: missing participant slot(s)", matchId);
                    throw new InvalidOperationException("Match does not have both competitors assigned yet.");
                }

                var winnerId = request.ScoreA > request.ScoreB
                    ? match.ParticipantAId.Value
                    : match.ParticipantBId.Value;

                var winnerName = request.ScoreA > request.ScoreB
                    ? match.ParticipantA?.Name ?? "Participant A"
                    : match.ParticipantB?.Name ?? "Participant B";

                var now = DateTimeOffset.UtcNow;
                match.ScoreA = request.ScoreA;
                match.ScoreB = request.ScoreB;
                match.WinnerId = winnerId;
                match.Status = MatchStatus.Completed;
                match.CompletedAtUtc = now;
                match.Version++;

                _logger.LogInformation(
                    "Recorded score for Match {MatchId} ({Label}) in Tournament {TournamentId}: {ScoreA}-{ScoreB}, Winner {WinnerName} ({WinnerId})",
                    match.Id, match.Label, match.TournamentId, request.ScoreA, request.ScoreB, winnerName, winnerId);

                if (match.NextMatchId.HasValue)
                {
                    var nextMatch = await _db.Matches
                        .FirstAsync(m => m.Id == match.NextMatchId.Value, cancellationToken);

                    if (match.NextMatchSlot == 1)
                    {
                        nextMatch.ParticipantAId = winnerId;
                    }
                    else
                    {
                        nextMatch.ParticipantBId = winnerId;
                    }

                    nextMatch.Version++;

                    if (nextMatch.ParticipantAId.HasValue && nextMatch.ParticipantBId.HasValue)
                    {
                        nextMatch.Status = MatchStatus.Ready;
                        _logger.LogInformation(
                            "Advanced {WinnerName} to {NextLabel} ({NextMatchId}); match is now Ready",
                            winnerName, nextMatch.Label, nextMatch.Id);
                    }
                    else
                    {
                        _logger.LogInformation(
                            "Advanced {WinnerName} to {NextLabel} ({NextMatchId}) awaiting opponent",
                            winnerName, nextMatch.Label, nextMatch.Id);
                    }
                }
                else if (match.Tournament is not null)
                {
                    match.Tournament.Status = TournamentStatus.Completed;
                    match.Tournament.ChampionParticipantId = winnerId;
                    match.Tournament.CompletedAtUtc = now;
                    match.Tournament.Version++;

                    _logger.LogInformation(
                        "Tournament {TournamentId} ({TournamentName}) completed! Champion crowned: {WinnerName} ({WinnerId})",
                        match.Tournament.Id, match.Tournament.Name, winnerName, winnerId);
                }

                await _db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);
            });
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogError(ex, "Concurrency conflict updating Match {MatchId}", matchId);
            throw new InvalidOperationException("Match was updated concurrently. Refresh and try again.", ex);
        }
        catch (Exception ex) when (ex is not KeyNotFoundException && ex is not InvalidOperationException && ex is not ArgumentException)
        {
            _logger.LogError(ex, "Unexpected database error recording score for Match {MatchId}", matchId);
            throw;
        }

        return (await GetByIdAsync(tournamentId, cancellationToken))!;
    }

    public async Task<TournamentDetailDto> ResetTournamentAsync(Guid tournamentId, CancellationToken cancellationToken = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();

        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

                var tournament = await _db.Tournaments
                    .Include(t => t.Participants)
                    .Include(t => t.Matches)
                    .FirstOrDefaultAsync(t => t.Id == tournamentId, cancellationToken);

                if (tournament is null)
                {
                    _logger.LogWarning("Cannot reset Tournament {TournamentId}: not found", tournamentId);
                    throw new KeyNotFoundException($"Tournament '{tournamentId}' was not found.");
                }

                var orderedParticipants = tournament.Participants.OrderBy(p => p.Seed).ToList();
                var freshTree = _seedingService.BuildBracketMatches(tournamentId, orderedParticipants);
                var freshByRoundAndNumber = freshTree.ToDictionary(m => (m.Round, m.MatchNumber));

                foreach (var existing in tournament.Matches)
                {
                    var template = freshByRoundAndNumber[(existing.Round, existing.MatchNumber)];
                    existing.ParticipantAId = template.ParticipantAId;
                    existing.ParticipantBId = template.ParticipantBId;
                    existing.ScoreA = null;
                    existing.ScoreB = null;
                    existing.WinnerId = template.WinnerId;
                    existing.Status = template.Status;
                    existing.CompletedAtUtc = template.CompletedAtUtc;
                    existing.Version++;
                }

                tournament.Status = TournamentStatus.InProgress;
                tournament.ChampionParticipantId = null;
                tournament.CompletedAtUtc = null;
                tournament.Version++;

                await _db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                _logger.LogInformation("Reset bracket state for Tournament {TournamentId} ({TournamentName})",
                    tournament.Id, tournament.Name);
            });
        }
        catch (Exception ex) when (ex is not KeyNotFoundException)
        {
            _logger.LogError(ex, "Failed to reset Tournament {TournamentId}", tournamentId);
            throw;
        }

        return (await GetByIdAsync(tournamentId, cancellationToken))!;
    }

    public async Task<bool> DeleteTournamentAsync(Guid tournamentId, CancellationToken cancellationToken = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        var deleted = false;

        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

                var tournament = await _db.Tournaments
                    .Include(t => t.Matches)
                    .Include(t => t.Participants)
                    .FirstOrDefaultAsync(t => t.Id == tournamentId, cancellationToken);

                if (tournament is null)
                {
                    _logger.LogWarning("Delete requested for non-existent Tournament {TournamentId}", tournamentId);
                    return;
                }

                // Clear NoAction FKs before deleting so SQL Server and SQLite delete cleanly.
                tournament.ChampionParticipantId = null;
                foreach (var match in tournament.Matches)
                {
                    match.ParticipantAId = null;
                    match.ParticipantBId = null;
                    match.WinnerId = null;
                    match.NextMatchId = null;
                }

                await _db.SaveChangesAsync(cancellationToken);

                _db.Matches.RemoveRange(tournament.Matches);
                _db.Participants.RemoveRange(tournament.Participants);
                _db.Tournaments.Remove(tournament);

                await _db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                deleted = true;
                _logger.LogInformation("Deleted Tournament {TournamentId} ({TournamentName})",
                    tournament.Id, tournament.Name);
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete Tournament {TournamentId}", tournamentId);
            throw;
        }

        return deleted;
    }

    private List<(int Seed, string Name, string? Tag)> NormalizeAndValidateParticipants(
        IReadOnlyList<SeededParticipantInput> inputs,
        string tournamentName)
    {
        var seenSeeds = new HashSet<int>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalized = new List<(int Seed, string Name, string? Tag)>(inputs.Count);

        foreach (var item in inputs.OrderBy(i => i.Seed))
        {
            var participantName = item.Name.Trim();
            if (string.IsNullOrWhiteSpace(participantName))
            {
                _logger.LogWarning("Rejected tournament {TournamentName}: blank participant name at seed {Seed}",
                    tournamentName, item.Seed);
                throw new ArgumentException("All participants must have a non-empty name.");
            }

            if (item.Seed < 1 || item.Seed > inputs.Count)
            {
                _logger.LogWarning("Rejected tournament {TournamentName}: seed {Seed} out of range 1..{Max}",
                    tournamentName, item.Seed, inputs.Count);
                throw new ArgumentException($"Seed numbers must be contiguous between 1 and {inputs.Count}.");
            }

            if (!seenSeeds.Add(item.Seed))
            {
                _logger.LogWarning("Rejected tournament {TournamentName}: duplicate seed {Seed}", tournamentName, item.Seed);
                throw new ArgumentException($"Duplicate seed '{item.Seed}' is not allowed.");
            }

            if (!seenNames.Add(participantName))
            {
                _logger.LogWarning("Rejected tournament {TournamentName}: duplicate participant name {Name}",
                    tournamentName, participantName);
                throw new ArgumentException($"Duplicate participant name '{participantName}' is not allowed.");
            }

            var tag = string.IsNullOrWhiteSpace(item.Tag) ? null : item.Tag.Trim().ToUpperInvariant();
            normalized.Add((item.Seed, participantName, tag));
        }

        return normalized;
    }

    private async Task<Tournament?> LoadTournamentGraphAsync(
        Guid id,
        bool asNoTracking,
        CancellationToken cancellationToken)
    {
        IQueryable<Tournament> query = _db.Tournaments
            .AsSplitQuery()
            .Include(t => t.ChampionParticipant)
            .Include(t => t.Participants)
            .Include(t => t.Matches)
                .ThenInclude(m => m.ParticipantA)
            .Include(t => t.Matches)
                .ThenInclude(m => m.ParticipantB)
            .Include(t => t.Matches)
                .ThenInclude(m => m.Winner);

        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    private static TournamentSummaryDto MapSummary(Tournament t) =>
        new(
            t.Id,
            t.Name,
            t.GameOrSport,
            t.ParticipantCount,
            t.BracketSlots,
            t.TotalRounds,
            t.Status,
            t.ChampionParticipant?.Name,
            t.CreatedAtUtc,
            t.CompletedAtUtc,
            t.Matches.Count(m => m.Status == MatchStatus.Completed),
            t.Matches.Count(m => m.Status != MatchStatus.Bye));

    private static TournamentDetailDto MapDetail(Tournament t) =>
        new(
            t.Id,
            t.Name,
            t.GameOrSport,
            t.ParticipantCount,
            t.BracketSlots,
            t.TotalRounds,
            t.Status,
            t.ChampionParticipantId,
            t.ChampionParticipant?.Name,
            t.CreatedAtUtc,
            t.CompletedAtUtc,
            t.Participants
                .OrderBy(p => p.Seed)
                .Select(p => new ParticipantDto(p.Id, p.Seed, p.Name, p.Tag))
                .ToList(),
            t.Matches
                .OrderBy(m => m.Round)
                .ThenBy(m => m.MatchNumber)
                .Select(m => new BracketMatchDto(
                    m.Id,
                    m.Round,
                    m.MatchNumber,
                    m.Label,
                    m.ParticipantAId,
                    m.ParticipantA?.Name,
                    m.ParticipantA?.Seed,
                    m.ParticipantBId,
                    m.ParticipantB?.Name,
                    m.ParticipantB?.Seed,
                    m.ScoreA,
                    m.ScoreB,
                    m.WinnerId,
                    m.Winner?.Name,
                    m.Status,
                    m.NextMatchId,
                    m.NextMatchSlot,
                    m.CompletedAtUtc))
                .ToList());
}
