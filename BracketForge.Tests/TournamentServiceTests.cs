using BracketForge.Web.Data;
using BracketForge.Web.Models;
using BracketForge.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BracketForge.Tests;

public sealed class TournamentServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly TournamentDbContext _db;
    private readonly TournamentService _sut;

    public TournamentServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TournamentDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new TournamentDbContext(options);
        _db.Database.EnsureCreated();

        _sut = new TournamentService(_db, new BracketSeedingService(), NullLogger<TournamentService>.Instance);
    }

    [Fact]
    public async Task SubmitMatchScoreAsync_CascadesWinnersThroughFinalAndCrownsChampion()
    {
        var created = await _sut.CreateTournamentAsync(BuildRequest("Summer Invitational", 8));

        // Play all Round 1 matches: higher seed (ParticipantA) always wins 11-7
        var round1 = created.Matches.Where(m => m.Round == 1).OrderBy(m => m.MatchNumber).ToList();
        TournamentDetailDto latest = created;
        foreach (var match in round1)
        {
            latest = await _sut.SubmitMatchScoreAsync(match.Id, new SubmitMatchScoreRequest(11, 7));
        }

        var semifinals = latest.Matches.Where(m => m.Round == 2).OrderBy(m => m.MatchNumber).ToList();
        Assert.All(semifinals, sf =>
        {
            Assert.Equal(MatchStatus.Ready, sf.Status);
            Assert.NotNull(sf.ParticipantAId);
            Assert.NotNull(sf.ParticipantBId);
        });

        // Upset in Semifinal 1 (ParticipantB = Seed #4 beats Seed #1), Seed #2 wins Semifinal 2
        latest = await _sut.SubmitMatchScoreAsync(semifinals[0].Id, new SubmitMatchScoreRequest(9, 11));
        latest = await _sut.SubmitMatchScoreAsync(semifinals[1].Id, new SubmitMatchScoreRequest(11, 5));

        var final = latest.Matches.Single(m => m.Round == 3);
        Assert.Equal(MatchStatus.Ready, final.Status);
        Assert.Equal("Seed 4", final.ParticipantAName);
        Assert.Equal("Seed 2", final.ParticipantBName);

        // Championship Final
        latest = await _sut.SubmitMatchScoreAsync(final.Id, new SubmitMatchScoreRequest(8, 11));

        Assert.Equal(TournamentStatus.Completed, latest.Status);
        Assert.Equal("Seed 2", latest.ChampionName);
        Assert.NotNull(latest.CompletedAtUtc);
    }

    [Fact]
    public async Task SubmitMatchScoreAsync_RejectsTiesAndPendingMatchesAndCompletedMatches()
    {
        var created = await _sut.CreateTournamentAsync(BuildRequest("Rules Check", 8));
        var r1M1 = created.Matches.First(m => m.Round == 1 && m.MatchNumber == 1);
        var sf1 = created.Matches.First(m => m.Round == 2 && m.MatchNumber == 1);

        // Tie rejected
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.SubmitMatchScoreAsync(r1M1.Id, new SubmitMatchScoreRequest(10, 10)));

        // Pending match rejected
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.SubmitMatchScoreAsync(sf1.Id, new SubmitMatchScoreRequest(10, 5)));

        // Negative score rejected
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.SubmitMatchScoreAsync(r1M1.Id, new SubmitMatchScoreRequest(-1, 5)));

        // Valid score succeeds, then re-scoring the completed match is rejected
        await _sut.SubmitMatchScoreAsync(r1M1.Id, new SubmitMatchScoreRequest(21, 15));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.SubmitMatchScoreAsync(r1M1.Id, new SubmitMatchScoreRequest(15, 21)));
    }

    [Fact]
    public async Task CreateTournamentAsync_RejectsDuplicateSeedsAndDuplicateNames()
    {
        var duplicateSeed = Enumerable.Range(1, 8)
            .Select(i => new SeededParticipantInput(i == 8 ? 1 : i, $"Player {i}"))
            .ToList();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.CreateTournamentAsync(new CreateTournamentRequest("Bad Seeds", "Bags", duplicateSeed)));

        var duplicateName = Enumerable.Range(1, 8)
            .Select(i => new SeededParticipantInput(i, i == 8 ? "Player 1" : $"Player {i}"))
            .ToList();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _sut.CreateTournamentAsync(new CreateTournamentRequest("Bad Names", "Bags", duplicateName)));
    }

    [Fact]
    public async Task ResetAndDeleteTournament_RestoreInitialStateAndRemoveCleanly()
    {
        var created = await _sut.CreateTournamentAsync(BuildRequest("Resettable Cup", 8));
        var r1M1 = created.Matches.First(m => m.Round == 1 && m.MatchNumber == 1);
        await _sut.SubmitMatchScoreAsync(r1M1.Id, new SubmitMatchScoreRequest(15, 10));

        var reset = await _sut.ResetTournamentAsync(created.Id);
        Assert.Equal(TournamentStatus.InProgress, reset.Status);
        Assert.Null(reset.ChampionParticipantId);
        Assert.All(reset.Matches.Where(m => m.Round == 1), m =>
        {
            Assert.Equal(MatchStatus.Ready, m.Status);
            Assert.Null(m.ScoreA);
            Assert.Null(m.WinnerId);
        });
        Assert.All(reset.Matches.Where(m => m.Round > 1), m =>
        {
            Assert.Equal(MatchStatus.Pending, m.Status);
            Assert.Null(m.ParticipantAId);
            Assert.Null(m.ParticipantBId);
        });

        var deleted = await _sut.DeleteTournamentAsync(created.Id);
        Assert.True(deleted);
        Assert.Null(await _sut.GetByIdAsync(created.Id));
    }

    private static CreateTournamentRequest BuildRequest(string name, int count) =>
        new(
            name,
            "Ping Pong",
            Enumerable.Range(1, count)
                .Select(i => new SeededParticipantInput(i, $"Seed {i}", $"S{i}"))
                .ToList());

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
