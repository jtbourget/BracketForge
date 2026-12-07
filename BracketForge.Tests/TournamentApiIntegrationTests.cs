using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BracketForge.Web.Models;

namespace BracketForge.Tests;

public sealed class TournamentApiIntegrationTests : IClassFixture<TestWebAppFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client;

    public TournamentApiIntegrationTests(TestWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task HealthAndHomePage_ReturnOk()
    {
        var healthResponse = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
        var healthBody = await healthResponse.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", healthBody);

        var homeResponse = await _client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, homeResponse.StatusCode);
        var html = await homeResponse.Content.ReadAsStringAsync();
        Assert.Contains("BracketForge", html);
    }

    [Fact]
    public async Task FullTournamentCrudAndMatchProgressionApi_WorksEndToEnd()
    {
        var createRequest = new CreateTournamentRequest(
            "API Bags Championship",
            "Bags",
            Enumerable.Range(1, 16)
                .Select(i => new SeededParticipantInput(i, $"Team {i:00}", $"T{i:00}"))
                .ToList());

        var createResponse = await _client.PostAsJsonAsync("/api/tournaments", createRequest);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<TournamentDetailDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(15, created.Matches.Count);
        Assert.Equal(4, created.TotalRounds);

        // Verify list endpoint returns the created tournament
        var listResponse = await _client.GetAsync("/api/tournaments");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<List<TournamentSummaryDto>>(JsonOptions);
        Assert.NotNull(list);
        Assert.Contains(list, t => t.Id == created.Id);

        // Reject tie with 409 Conflict
        var firstMatch = created.Matches.First(m => m.Round == 1 && m.MatchNumber == 1);
        var tieResponse = await _client.PostAsJsonAsync(
            $"/api/matches/{firstMatch.Id}/score",
            new SubmitMatchScoreRequest(21, 21));
        Assert.Equal(HttpStatusCode.Conflict, tieResponse.StatusCode);

        // Play all 15 matches round by round
        var current = created;
        for (var round = 1; round <= current.TotalRounds; round++)
        {
            var roundMatches = current.Matches.Where(m => m.Round == round && m.Status == MatchStatus.Ready).ToList();
            foreach (var match in roundMatches)
            {
                var scoreResp = await _client.PostAsJsonAsync(
                    $"/api/matches/{match.Id}/score",
                    new SubmitMatchScoreRequest(21, 14));
                Assert.Equal(HttpStatusCode.OK, scoreResp.StatusCode);
                current = await scoreResp.Content.ReadFromJsonAsync<TournamentDetailDto>(JsonOptions);
                Assert.NotNull(current);
            }
        }

        Assert.Equal(TournamentStatus.Completed, current.Status);
        Assert.Equal("Team 01", current.ChampionName);

        // Delete tournament and verify 404 on subsequent lookup
        var deleteResp = await _client.DeleteAsync($"/api/tournaments/{current.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var missingResp = await _client.GetAsync($"/api/tournaments/{current.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missingResp.StatusCode);
    }
}
