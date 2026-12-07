using GamingTournament.Data;
using GamingTournament.Models.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GamingTournament.Controllers.Api;

// Web API (задание 9-бис): JSON вместо HTML страница.
// ControllerBase, а не Controller - API няма View().
// [ApiController]: автоматична проверка на модела и 404 с JSON тяло
// Адреси: http://localhost:5222/api/tournaments
//         http://localhost:5222/api/tournaments/1
[ApiController]
[Route("api/tournaments")]
public class TournamentsApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public TournamentsApiController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<List<TournamentDto>>> GetAll()
    {
        // Select: базата връща само нужните колони, направо в DTO.
        // Matches.Count става COUNT(*) в SQL - мачовете не се зареждат
        List<TournamentDto> tournaments = await _context.Tournaments
            .OrderByDescending(tournament => tournament.StartDate)
            .Select(tournament => new TournamentDto(
                tournament.Id,
                tournament.Name,
                tournament.Game,
                tournament.StartDate,
                tournament.EndDate,
                tournament.Matches.Count))
            .ToListAsync();

        return tournaments;
    }

    // {id:int} - /api/tournaments/abc не стига до тук (404)
    [HttpGet("{id:int}")]
    public async Task<ActionResult<TournamentDto>> GetOne(int id)
    {
        TournamentDto? tournament = await _context.Tournaments
            .Where(item => item.Id == id)
            .Select(item => new TournamentDto(
                item.Id,
                item.Name,
                item.Game,
                item.StartDate,
                item.EndDate,
                item.Matches.Count))
            .FirstOrDefaultAsync();

        if (tournament == null)
        {
            return NotFound();
        }

        return tournament;
    }
}
