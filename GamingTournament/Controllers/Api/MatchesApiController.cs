using GamingTournament.Data;
using GamingTournament.Models;
using GamingTournament.Models.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GamingTournament.Controllers.Api;

// Адреси:
//   http://localhost:5222/api/matches
//   http://localhost:5222/api/matches?tournamentId=1
//   http://localhost:5222/api/matches?tournamentId=1&status=Finished
// Филтрите са същите като в MatchesController.Index (сайта)
[ApiController]
[Route("api/matches")]
public class MatchesApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public MatchesApiController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<List<MatchDto>>> GetAll(
        int? tournamentId,
        MatchStatus? status)
    {
        IQueryable<Match> query = _context.Matches;

        if (tournamentId != null)
        {
            query = query.Where(match => match.TournamentId == tournamentId);
        }

        if (status != null)
        {
            query = query.Where(match => match.Status == status);
        }

        // Include не е нужен: в Select обръщението към
        // match.HomeTeam.Name става JOIN в SQL
        List<MatchDto> matches = await query
            .OrderBy(match => match.ScheduledOn)
            .Select(match => new MatchDto(
                match.Id,
                match.TournamentId,
                match.Tournament!.Name,
                match.HomeTeam!.Name,
                match.AwayTeam!.Name,
                match.ScheduledOn,
                match.Status.ToString(),
                match.HomeScore,
                match.AwayScore))
            .ToListAsync();

        return matches;
    }
}
