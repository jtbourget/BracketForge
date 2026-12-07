namespace BracketForge.Web.Models;

/// <summary>
/// Lifecycle state of a single-elimination tournament.
/// </summary>
public enum TournamentStatus
{
    Draft = 0,
    InProgress = 1,
    Completed = 2
}

/// <summary>
/// Execution state of an individual bracket match.
/// </summary>
public enum MatchStatus
{
    Pending = 0,
    Ready = 1,
    Completed = 2,
    Bye = 3
}
