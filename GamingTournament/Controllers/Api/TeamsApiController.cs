using GamingTournament.Data;
using GamingTournament.Models.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GamingTournament.Controllers.Api;

// Адреси: http://localhost:5222/api/teams
//         http://localhost:5222/api/teams/1
[ApiController]
[Route("api/teams")]
public class TeamsApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public TeamsApiController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<List<TeamDto>>> GetAll()
    {
        // играчите се броят (COUNT), а не се връщат - навън не излиза
        // нито един имейл; за треньора - само има ли такъв
        List<TeamDto> teams = await _context.Teams
            .OrderBy(team => team.Name)
            .Select(team => new TeamDto(
                team.Id,
                team.Name,
                team.Country,
                team.FoundedYear,
                team.Members.Count,
                team.CoachId != null,
                team.LogoPath))
            .ToListAsync();

        return teams;
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TeamDto>> GetOne(int id)
    {
        TeamDto? team = await _context.Teams
            .Where(item => item.Id == id)
            .Select(item => new TeamDto(
                item.Id,
                item.Name,
                item.Country,
                item.FoundedYear,
                item.Members.Count,
                item.CoachId != null,
                item.LogoPath))
            .FirstOrDefaultAsync();

        if (team == null)
        {
            return NotFound();
        }

        return team;
    }
}
