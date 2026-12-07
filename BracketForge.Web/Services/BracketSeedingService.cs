using BracketForge.Web.Models;

namespace BracketForge.Web.Services;

/// <summary>
/// Generates deterministic single-elimination bracket trees for 8 to 16 seeded participants.
/// </summary>
public interface IBracketSeedingService
{
    int ComputeBracketSlots(int participantCount);
    int ComputeTotalRounds(int bracketSlots);
    IReadOnlyList<int> GetStandardSeedOrder(int bracketSlots);
    IReadOnlyList<BracketMatch> BuildBracketMatches(Guid tournamentId, IReadOnlyList<Participant> orderedParticipants);
    string FormatRoundLabel(int round, int totalRounds, int matchNumber);
}

public sealed class BracketSeedingService : IBracketSeedingService
{
    public const int MinParticipants = 8;
    public const int MaxParticipants = 16;

    public int ComputeBracketSlots(int participantCount)
    {
        if (participantCount < MinParticipants || participantCount > MaxParticipants)
        {
            throw new ArgumentOutOfRangeException(
                nameof(participantCount),
                participantCount,
                $"Single-elimination tournaments require between {MinParticipants} and {MaxParticipants} participants.");
        }

        return participantCount <= 8 ? 8 : 16;
    }

    public int ComputeTotalRounds(int bracketSlots) =>
        bracketSlots switch
        {
            8 => 3,
            16 => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(bracketSlots), bracketSlots, "Bracket slots must be 8 or 16.")
        };

    public IReadOnlyList<int> GetStandardSeedOrder(int bracketSlots)
    {
        if (bracketSlots != 8 && bracketSlots != 16)
        {
            throw new ArgumentOutOfRangeException(nameof(bracketSlots), bracketSlots, "Bracket slots must be 8 or 16.");
        }

        var order = new List<int> { 1, 2 };
        while (order.Count < bracketSlots)
        {
            var nextSize = order.Count * 2;
            var expanded = new List<int>(nextSize);
            foreach (var seed in order)
            {
                expanded.Add(seed);
                expanded.Add(nextSize + 1 - seed);
            }
            order = expanded;
        }

        return order;
    }

    public IReadOnlyList<BracketMatch> BuildBracketMatches(Guid tournamentId, IReadOnlyList<Participant> orderedParticipants)
    {
        var slots = ComputeBracketSlots(orderedParticipants.Count);
        var totalRounds = ComputeTotalRounds(slots);
        var seedMap = orderedParticipants.ToDictionary(p => p.Seed);
        var seedOrder = GetStandardSeedOrder(slots);

        var matchesByRoundAndNumber = new Dictionary<(int Round, int MatchNumber), BracketMatch>();
        var allMatches = new List<BracketMatch>(slots - 1);

        // Create nodes from final backward or round 1 forward so NextMatchId links exist immediately.
        for (var round = 1; round <= totalRounds; round++)
        {
            var matchesInRound = slots >> round;
            for (var matchNum = 1; matchNum <= matchesInRound; matchNum++)
            {
                var match = new BracketMatch
                {
                    Id = Guid.NewGuid(),
                    TournamentId = tournamentId,
                    Round = round,
                    MatchNumber = matchNum,
                    Label = FormatRoundLabel(round, totalRounds, matchNum),
                    Status = MatchStatus.Pending
                };
                matchesByRoundAndNumber[(round, matchNum)] = match;
                allMatches.Add(match);
            }
        }

        // Link downstream NextMatchId & NextMatchSlot
        for (var round = 1; round < totalRounds; round++)
        {
            var matchesInRound = slots >> round;
            for (var matchNum = 1; matchNum <= matchesInRound; matchNum++)
            {
                var current = matchesByRoundAndNumber[(round, matchNum)];
                var nextMatchNum = (matchNum + 1) / 2;
                var nextSlot = matchNum % 2 == 1 ? 1 : 2;
                var nextMatch = matchesByRoundAndNumber[(round + 1, nextMatchNum)];

                current.NextMatchId = nextMatch.Id;
                current.NextMatchSlot = nextSlot;
            }
        }

        // Populate Round 1 participants and auto-resolve BYE slots
        var round1Count = slots / 2;
        for (var matchNum = 1; matchNum <= round1Count; matchNum++)
        {
            var seedA = seedOrder[(matchNum - 1) * 2];
            var seedB = seedOrder[(matchNum - 1) * 2 + 1];

            seedMap.TryGetValue(seedA, out var participantA);
            seedMap.TryGetValue(seedB, out var participantB);

            var match = matchesByRoundAndNumber[(1, matchNum)];
            match.ParticipantAId = participantA?.Id;
            match.ParticipantBId = participantB?.Id;

            if (participantA is not null && participantB is not null)
            {
                match.Status = MatchStatus.Ready;
            }
            else if (participantA is not null || participantB is not null)
            {
                var advancing = participantA ?? participantB!;
                match.Status = MatchStatus.Bye;
                match.WinnerId = advancing.Id;
                match.CompletedAtUtc = DateTimeOffset.UtcNow;

                if (match.NextMatchId.HasValue)
                {
                    var nextMatchNum = (matchNum + 1) / 2;
                    var nextMatch = matchesByRoundAndNumber[(2, nextMatchNum)];
                    if (match.NextMatchSlot == 1)
                    {
                        nextMatch.ParticipantAId = advancing.Id;
                    }
                    else
                    {
                        nextMatch.ParticipantBId = advancing.Id;
                    }

                    if (nextMatch.ParticipantAId.HasValue && nextMatch.ParticipantBId.HasValue)
                    {
                        nextMatch.Status = MatchStatus.Ready;
                    }
                }
            }
        }

        return allMatches;
    }

    public string FormatRoundLabel(int round, int totalRounds, int matchNumber)
    {
        var roundsFromEnd = totalRounds - round;
        return roundsFromEnd switch
        {
            0 => "Championship Final",
            1 => $"Semifinal {matchNumber}",
            2 => $"Quarterfinal {matchNumber}",
            _ => $"Round {round} · Match {matchNumber}"
        };
    }
}
