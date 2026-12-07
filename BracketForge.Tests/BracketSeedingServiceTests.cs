using BracketForge.Web.Models;
using BracketForge.Web.Services;

namespace BracketForge.Tests;

public class BracketSeedingServiceTests
{
    private readonly BracketSeedingService _sut = new();

    [Theory]
    [InlineData(7)]
    [InlineData(17)]
    [InlineData(0)]
    public void ComputeBracketSlots_RejectsOutOfRangeParticipantCounts(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _sut.ComputeBracketSlots(count));
    }

    [Theory]
    [InlineData(8, 8, 3)]
    [InlineData(9, 16, 4)]
    [InlineData(12, 16, 4)]
    [InlineData(16, 16, 4)]
    public void ComputeBracketSlotsAndRounds_MapsCorrectPowerOfTwo(int participants, int expectedSlots, int expectedRounds)
    {
        var slots = _sut.ComputeBracketSlots(participants);
        var rounds = _sut.ComputeTotalRounds(slots);

        Assert.Equal(expectedSlots, slots);
        Assert.Equal(expectedRounds, rounds);
    }

    [Fact]
    public void GetStandardSeedOrder_ForEightSeeds_FollowsStandardBracketPairings()
    {
        var order = _sut.GetStandardSeedOrder(8);
        Assert.Equal(new[] { 1, 8, 4, 5, 2, 7, 3, 6 }, order);
    }

    [Fact]
    public void BuildBracketMatches_ForEightSeeds_CreatesSevenLinkedMatches()
    {
        var tournamentId = Guid.NewGuid();
        var participants = CreateParticipants(tournamentId, 8);

        var matches = _sut.BuildBracketMatches(tournamentId, participants);

        Assert.Equal(7, matches.Count);
        Assert.Equal(4, matches.Count(m => m.Round == 1 && m.Status == MatchStatus.Ready));
        Assert.Equal(2, matches.Count(m => m.Round == 2 && m.Status == MatchStatus.Pending));
        Assert.Single(matches, m => m.Round == 3 && m.Status == MatchStatus.Pending && m.NextMatchId == null);

        var r1M1 = matches.Single(m => m.Round == 1 && m.MatchNumber == 1);
        var r1M2 = matches.Single(m => m.Round == 1 && m.MatchNumber == 2);
        var sf1 = matches.Single(m => m.Round == 2 && m.MatchNumber == 1);

        Assert.Equal(sf1.Id, r1M1.NextMatchId);
        Assert.Equal(1, r1M1.NextMatchSlot);
        Assert.Equal(sf1.Id, r1M2.NextMatchId);
        Assert.Equal(2, r1M2.NextMatchSlot);
    }

    [Fact]
    public void BuildBracketMatches_ForTenSeeds_ResolvesSixRoundOneByesAndPromotesReadyQuarterfinals()
    {
        var tournamentId = Guid.NewGuid();
        var participants = CreateParticipants(tournamentId, 10);

        var matches = _sut.BuildBracketMatches(tournamentId, participants);

        Assert.Equal(15, matches.Count);
        Assert.Equal(6, matches.Count(m => m.Round == 1 && m.Status == MatchStatus.Bye));
        Assert.Equal(2, matches.Count(m => m.Round == 1 && m.Status == MatchStatus.Ready));

        // Seeds 1..6 get BYEs; in 16-seed order, QF2 pairs Seed 4 vs Seed 5 and QF4 pairs Seed 3 vs Seed 6 -> both Ready immediately!
        var readyQuarterfinals = matches.Where(m => m.Round == 2 && m.Status == MatchStatus.Ready).ToList();
        Assert.Equal(2, readyQuarterfinals.Count);
    }

    private static List<Participant> CreateParticipants(Guid tournamentId, int count) =>
        Enumerable.Range(1, count)
            .Select(seed => new Participant
            {
                Id = Guid.NewGuid(),
                TournamentId = tournamentId,
                Seed = seed,
                Name = $"Player {seed}"
            })
            .ToList();
}
