using GamingTournament.Data;
using GamingTournament.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GamingTournament.Controllers;

// everyone can view matches, only Admin manages them
// (same split as team requests in TeamsController)
public class MatchesController : Controller
{
    private readonly ApplicationDbContext _context;

    public MatchesController(ApplicationDbContext context)
    {
        _context = context;
    }

    private const int PageSize = 5;

    // Филтри, търсене, сортиране и страници (Задание 4).
    // Пример: /Matches?tournamentId=1&status=Finished&sort=date_desc&page=2
    // Всеки параметър е по избор: int? / MatchStatus? = null значи "не е избран"
    [AllowAnonymous]
    public async Task<IActionResult> Index(
        int? tournamentId,
        MatchStatus? status,
        string? search,
        string? sort,
        int page = 1)
    {
        // IQueryable е "рецепта" за заявка, а не данни.
        // Всеки Where добавя условие към SQL-а; базата се вика чак
        // при CountAsync и ToListAsync
        IQueryable<Match> query = _context.Matches
            .Include(match => match.Tournament)
            .Include(match => match.HomeTeam)
            .Include(match => match.AwayTeam);

        if (tournamentId != null)
        {
            // "query = " е задължително: Where връща НОВА заявка,
            // старата не се променя
            query = query.Where(match =>
                match.TournamentId == tournamentId);
        }

        if (status != null)
        {
            query = query.Where(match => match.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(match =>
                match.HomeTeam!.Name.Contains(search) ||
                match.AwayTeam!.Name.Contains(search));
        }

        query = sort switch
        {
            "date" => query.OrderBy(match => match.ScheduledOn),
            "date_desc" => query.OrderByDescending(match => match.ScheduledOn),
            // по подразбиране: първо предстоящите, после по дата
            _ => query
                .OrderBy(match =>
                    match.Status == MatchStatus.Scheduled ? 0 : 1)
                .ThenBy(match => match.ScheduledOn)
        };

        // заявка 1: SELECT COUNT(*) ... с всички филтри
        int totalMatches = await query.CountAsync();

        int totalPages = (totalMatches + PageSize - 1) / PageSize;

        if (page < 1)
        {
            page = 1;
        }

        if (page > totalPages && totalPages > 0)
        {
            page = totalPages;
        }

        // заявка 2: само редовете на текущата страница
        List<Match> matches = await query
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        // текущите филтри - за формата и за линковете на страниците
        ViewBag.TournamentId = tournamentId;
        ViewBag.Status = status;
        ViewBag.Search = search;
        ViewBag.Sort = sort;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalMatches = totalMatches;

        ViewBag.Tournaments = new SelectList(
            await _context.Tournaments
                .OrderByDescending(tournament => tournament.StartDate)
                .ToListAsync(),
            nameof(Tournament.Id),
            nameof(Tournament.Name),
            tournamentId);

        return View(matches);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await FillTeamsAsync();

        return View(new MatchCreateViewModel());
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        MatchCreateViewModel model)
    {
        // null: нов мач, няма "себе си", което да се изключи
        await ValidateMatchAsync(model, null);

        if (!ModelState.IsValid)
        {
            // the dropdowns are not posted back, refill them
            await FillTeamsAsync();

            return View(model);
        }

        // past dates are allowed on purpose:
        // lets the admin record a match that was already played
        Match match = new Match
        {
            TournamentId = model.TournamentId!.Value,
            HomeTeamId = model.HomeTeamId!.Value,
            AwayTeamId = model.AwayTeamId!.Value,
            ScheduledOn = model.ScheduledOn!.Value
        };

        _context.Matches.Add(match);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Мачът беше създаден успешно.";

        return RedirectToAction(nameof(Index));
    }

    // Редактира се само предстоящ мач: сменят се отборите, турнирът
    // или датата. Изигран мач е история, отменен - вече не е в програмата
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        Match? match = await _context.Matches.FindAsync(id);

        if (match == null)
        {
            return NotFound();
        }

        if (match.Status != MatchStatus.Scheduled)
        {
            TempData["ErrorMessage"] =
                "Редактира се само предстоящ мач.";

            return RedirectToAction(nameof(Index));
        }

        // същият модел като в Create - същата форма и проверки
        MatchCreateViewModel model = new MatchCreateViewModel
        {
            TournamentId = match.TournamentId,
            HomeTeamId = match.HomeTeamId,
            AwayTeamId = match.AwayTeamId,
            ScheduledOn = match.ScheduledOn
        };

        ViewBag.MatchId = id;

        await FillTeamsAsync();

        return View(model);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        MatchCreateViewModel model)
    {
        Match? match = await _context.Matches.FindAsync(id);

        if (match == null)
        {
            return NotFound();
        }

        // отново на POST: страницата може да е била отворена,
        // докато някой е въвел резултат
        if (match.Status != MatchStatus.Scheduled)
        {
            TempData["ErrorMessage"] =
                "Мачът вече е приключен или отменен.";

            return RedirectToAction(nameof(Index));
        }

        // id: при проверката "час зает" този мач не се брои -
        // иначе той би "заемал" собствения си час
        await ValidateMatchAsync(model, id);

        if (!ModelState.IsValid)
        {
            ViewBag.MatchId = id;

            await FillTeamsAsync();

            return View(model);
        }

        match.TournamentId = model.TournamentId!.Value;
        match.HomeTeamId = model.HomeTeamId!.Value;
        match.AwayTeamId = model.AwayTeamId!.Value;
        match.ScheduledOn = model.ScheduledOn!.Value;

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Мачът беше редактиран успешно.";

        return RedirectToAction(nameof(Index));
    }

    // Изтрива се предстоящ или отменен мач.
    // Изигран мач остава - от него зависят класиране и справки
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        Match? match = await _context.Matches.FindAsync(id);

        if (match == null)
        {
            return NotFound();
        }

        if (match.Status == MatchStatus.Finished)
        {
            TempData["ErrorMessage"] =
                "Изигран мач не може да бъде изтрит.";

            return RedirectToAction(nameof(Index));
        }

        _context.Matches.Remove(match);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Мачът беше изтрит.";

        return RedirectToAction(nameof(Index));
    }

    // Общите проверки за Create и Edit. Грешките отиват в ModelState.
    // excludeMatchId: при Edit - Id на самия мач, при Create - null
    private async Task ValidateMatchAsync(
        MatchCreateViewModel model,
        int? excludeMatchId)
    {
        // null == null would be true too - skip that case,
        // [Required] already reports it
        if (model.HomeTeamId != null &&
            model.HomeTeamId == model.AwayTeamId)
        {
            ModelState.AddModelError(
                nameof(model.AwayTeamId),
                "Отборът не може да играе срещу себе си.");
        }

        // [Required] не мина - останалите проверки нямат смисъл
        if (!ModelState.IsValid)
        {
            return;
        }

        int tournamentId = model.TournamentId!.Value;
        int homeTeamId = model.HomeTeamId!.Value;
        int awayTeamId = model.AwayTeamId!.Value;
        DateTime scheduledOn = model.ScheduledOn!.Value;

        // ids come from a <select>, but a POST can be forged -
        // check they really exist
        Tournament? tournament = await _context.Tournaments
            .FindAsync(tournamentId);

        if (tournament == null)
        {
            ModelState.AddModelError(
                nameof(model.TournamentId),
                "Няма такъв турнир.");

            return;
        }

        int existingTeams = await _context.Teams
            .CountAsync(team =>
                team.Id == homeTeamId ||
                team.Id == awayTeamId);

        if (existingTeams != 2)
        {
            ModelState.AddModelError(
                nameof(model.HomeTeamId),
                "Няма такъв отбор.");

            return;
        }

        // compare dates only: EndDate is the whole last day
        if (scheduledOn.Date < tournament.StartDate ||
            scheduledOn.Date > tournament.EndDate)
        {
            ModelState.AddModelError(
                nameof(model.ScheduledOn),
                $"Турнирът е от {tournament.StartDate:dd.MM.yyyy} " +
                $"до {tournament.EndDate:dd.MM.yyyy}.");

            return;
        }

        // one team can't be in two matches at the same moment
        bool timeTaken = await _context.Matches
            .AnyAsync(match =>
                match.Id != excludeMatchId &&
                match.Status == MatchStatus.Scheduled &&
                match.ScheduledOn == scheduledOn &&
                (match.HomeTeamId == homeTeamId ||
                 match.AwayTeamId == homeTeamId ||
                 match.HomeTeamId == awayTeamId ||
                 match.AwayTeamId == awayTeamId));

        if (timeTaken)
        {
            ModelState.AddModelError(
                nameof(model.ScheduledOn),
                "Някой от отборите вече има мач в този час.");
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Result(int id)
    {
        Match? match = await _context.Matches
            .Include(item => item.HomeTeam)
            .Include(item => item.AwayTeam)
            .FirstOrDefaultAsync(item => item.Id == id);

        if (match == null)
        {
            return NotFound();
        }

        if (match.Status != MatchStatus.Scheduled)
        {
            TempData["ErrorMessage"] =
                "Резултат се въвежда само за предстоящ мач.";

            return RedirectToAction(nameof(Index));
        }

        MatchResultViewModel model = new MatchResultViewModel
        {
            Id = match.Id,
            HomeTeamName = match.HomeTeam?.Name ?? "",
            AwayTeamName = match.AwayTeam?.Name ?? ""
        };

        return View(model);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Result(
        MatchResultViewModel model)
    {
        Match? match = await _context.Matches
            .Include(item => item.HomeTeam)
            .Include(item => item.AwayTeam)
            .FirstOrDefaultAsync(item => item.Id == model.Id);

        if (match == null)
        {
            return NotFound();
        }

        // re-check on POST: the page could have been open
        // while someone else finished or cancelled the match
        if (match.Status != MatchStatus.Scheduled)
        {
            TempData["ErrorMessage"] =
                "Мачът вече е приключен или отменен.";

            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            // names come from the DB, not from hidden inputs
            model.HomeTeamName = match.HomeTeam?.Name ?? "";
            model.AwayTeamName = match.AwayTeam?.Name ?? "";

            return View(model);
        }

        match.HomeScore = model.HomeScore;
        match.AwayScore = model.AwayScore;
        match.Status = MatchStatus.Finished;

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Резултатът беше записан.";

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        Match? match = await _context.Matches.FindAsync(id);

        if (match == null)
        {
            return NotFound();
        }

        if (match.Status != MatchStatus.Scheduled)
        {
            TempData["ErrorMessage"] =
                "Само предстоящ мач може да бъде отменен.";

            return RedirectToAction(nameof(Index));
        }

        match.Status = MatchStatus.Cancelled;

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Мачът беше отменен.";

        return RedirectToAction(nameof(Index));
    }

    // dropdown data for Create and Edit (GET and failed POST)
    private async Task FillTeamsAsync()
    {
        List<Team> teams = await _context.Teams
            .OrderBy(team => team.Name)
            .ToListAsync();

        ViewBag.Teams = new SelectList(
            teams,
            nameof(Team.Id),
            nameof(Team.Name));

        // newest tournament first - that's usually the one needed
        List<Tournament> tournaments = await _context.Tournaments
            .OrderByDescending(tournament => tournament.StartDate)
            .ToListAsync();

        ViewBag.Tournaments = new SelectList(
            tournaments,
            nameof(Tournament.Id),
            nameof(Tournament.Name));
    }
}
