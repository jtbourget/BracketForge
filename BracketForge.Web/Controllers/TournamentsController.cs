using BracketForge.Web.Models;
using BracketForge.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace BracketForge.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class TournamentsController : ControllerBase
{
    private readonly ITournamentService _tournamentService;
    private readonly ILogger<TournamentsController> _logger;

    public TournamentsController(ITournamentService tournamentService, ILogger<TournamentsController> logger)
    {
        _tournamentService = tournamentService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TournamentSummaryDto>>> GetAll(CancellationToken cancellationToken)
    {
        var items = await _tournamentService.GetAllAsync(cancellationToken);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TournamentDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var tournament = await _tournamentService.GetByIdAsync(id, cancellationToken);
        if (tournament is null)
        {
            _logger.LogWarning("Tournament lookup missed for {TournamentId}", id);
            return NotFound(new { error = $"Tournament '{id}' was not found." });
        }

        return Ok(tournament);
    }

    [HttpPost]
    public async Task<ActionResult<TournamentDetailDto>> Create(
        [FromBody] CreateTournamentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await _tournamentService.CreateTournamentAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("/api/matches/{matchId:guid}/score")]
    public async Task<ActionResult<TournamentDetailDto>> SubmitMatchScore(
        Guid matchId,
        [FromBody] SubmitMatchScoreRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _tournamentService.SubmitMatchScoreAsync(matchId, request, cancellationToken);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/reset")]
    public async Task<ActionResult<TournamentDetailDto>> Reset(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var reset = await _tournamentService.ResetTournamentAsync(id, cancellationToken);
            return Ok(reset);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await _tournamentService.DeleteTournamentAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound(new { error = $"Tournament '{id}' was not found." });
    }
}
