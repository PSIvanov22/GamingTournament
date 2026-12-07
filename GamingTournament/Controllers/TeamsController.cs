using GamingTournament.Data;
using GamingTournament.Models;
using GamingTournament.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GamingTournament.Controllers;

public class TeamsController : Controller
{
    private readonly ApplicationDbContext _context;

    private readonly UserManager<ApplicationUser>
        _userManager;

    private readonly ILogger<TeamsController> _logger;

    private readonly TeamLogoStorage _logos;

    public TeamsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        ILogger<TeamsController> logger,
        TeamLogoStorage logos)
    {
        _context = context;
        _userManager = userManager;
        _logger = logger;
        _logos = logos;
    }

    [AllowAnonymous]
    // Пример: /Teams?search=a&sort=year_desc&page=1
    public async Task<IActionResult> Index(
        string? search,
        string? sort,
        int page = 1)
    {
        const int pageSize = 5;

        // заявката се сглобява на части (виж MatchesController.Index)
        IQueryable<Team> query = _context.Teams;

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();

            query = query.Where(team =>
                team.Name.Contains(search) ||
                (team.Country != null && team.Country.Contains(search)));
        }

        // ThenBy(Name): при еднаква година редът е стабилен,
        // иначе страниците могат да се застъпват
        query = sort switch
        {
            "name_desc" => query.OrderByDescending(team => team.Name),
            "year" => query
                .OrderBy(team => team.FoundedYear)
                .ThenBy(team => team.Name),
            "year_desc" => query
                .OrderByDescending(team => team.FoundedYear)
                .ThenBy(team => team.Name),
            _ => query.OrderBy(team => team.Name)
        };

        int totalTeams = await query.CountAsync();

        // round up: 6 teams / 5 per page -> 2 pages, not 1
        int totalPages = (totalTeams + pageSize - 1) / pageSize;

        // ?page=0 or ?page=99 from the address bar -> clamp to a real page.
        // totalPages > 0 check: with no teams page would become 0 -> Skip(-5)
        if (page < 1)
        {
            page = 1;
        }

        if (page > totalPages && totalPages > 0)
        {
            page = totalPages;
        }

        // OrderBy before Skip/Take, otherwise the DB may return
        // rows in any order and pages would overlap
        List<Team> teams = await query
            .Include(team => team.Members)
            .Include(team => team.Coach)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        HashSet<int> requestedTeamIds =
            new HashSet<int>();

        HashSet<int> requestedCoachTeamIds =
            new HashSet<int>();

        if (User.Identity != null &&
            User.Identity.IsAuthenticated)
        {
            string? playerId =
                _userManager.GetUserId(User);

            if (playerId != null)
            {
                requestedTeamIds =
                    (await _context.TeamJoinRequests
                        .Where(request =>
                            request.PlayerId == playerId &&
                            request.Status == RequestStatus.Pending)
                        .Select(request => request.TeamId)
                        .ToListAsync())
                    .ToHashSet();

                requestedCoachTeamIds =
                    (await _context.CoachRequests
                        .Where(request =>
                            request.PlayerId == playerId &&
                            request.Status == RequestStatus.Pending)
                        .Select(request => request.TeamId)
                        .ToListAsync())
                    .ToHashSet();

                ApplicationUser? currentUser =
                    await _userManager.GetUserAsync(User);

                ViewBag.CurrentTeamId =
                    currentUser?.TeamId;

                ViewBag.CurrentUserId = playerId;

                // ask the DB, not the current page: the user's
                // team may be on another page
                ViewBag.CoachTeamId =
                    await _context.Teams
                        .Where(team => team.CoachId == playerId)
                        .Select(team => (int?)team.Id)
                        .FirstOrDefaultAsync();
            }
        }

        ViewBag.RequestedTeamIds =
            requestedTeamIds;

        ViewBag.RequestedCoachTeamIds =
            requestedCoachTeamIds;

        ViewBag.Search = search;
        ViewBag.Sort = sort;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;

        return View(teams);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public IActionResult Create()
    {
        return View();
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        // Bind: без CoachId - треньор се назначава само чрез заявка
        [Bind("Name,Country,FoundedYear")] Team team,
        // <input type="file" name="logo"> - по избор
        IFormFile? logo)
    {
        // Name is UNIQUE in the database - without this check
        // a duplicate would crash on SaveChanges
        bool nameTaken = await _context.Teams
            .AnyAsync(item => item.Name == team.Name);

        if (nameTaken)
        {
            ModelState.AddModelError(
                nameof(team.Name),
                "Вече има отбор с това име.");
        }

        if (logo != null)
        {
            string? logoError = LogoValidator.Validate(logo);

            if (logoError != null)
            {
                ModelState.AddModelError("logo", logoError);
            }
        }

        if (!ModelState.IsValid)
        {
            return View(team);
        }

        // файлът се записва чак когато всичко е проверено -
        // иначе при грешка в името на диска остава "сираче"
        if (logo != null)
        {
            team.LogoPath = await _logos.SaveAsync(logo);
        }

        _context.Teams.Add(team);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Отборът беше създаден успешно.";

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        Team? team = await _context.Teams.FindAsync(id);

        if (team == null)
        {
            return NotFound();
        }

        return View(team);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        // без CoachId - треньорът се сменя само чрез заявки
        [Bind("Id,Name,Country,FoundedYear")] Team team,
        IFormFile? logo)
    {
        if (id != team.Id)
        {
            return NotFound();
        }

        // зареждаме записа от базата и копираме само 3-те полета.
        // _context.Update(team) би записал CoachId = null,
        // защото формата не изпраща CoachId -> треньорът ще изчезне
        Team? existing = await _context.Teams.FindAsync(id);

        if (existing == null)
        {
            return NotFound();
        }

        bool nameTaken = await _context.Teams
            .AnyAsync(item =>
                item.Name == team.Name &&
                item.Id != id);

        if (nameTaken)
        {
            ModelState.AddModelError(
                nameof(team.Name),
                "Вече има отбор с това име.");
        }

        if (logo != null)
        {
            string? logoError = LogoValidator.Validate(logo);

            if (logoError != null)
            {
                ModelState.AddModelError("logo", logoError);
            }
        }

        if (!ModelState.IsValid)
        {
            // формата не изпраща LogoPath - за да се вижда
            // текущото лого, го взимаме от базата
            team.LogoPath = existing.LogoPath;

            return View(team);
        }

        existing.Name = team.Name;
        existing.Country = team.Country;
        existing.FoundedYear = team.FoundedYear;

        // ново лого: записваме новия файл, а старият се трие
        // след успешния запис в базата
        string? oldLogo = null;

        if (logo != null)
        {
            oldLogo = existing.LogoPath;
            existing.LogoPath = await _logos.SaveAsync(logo);
        }

        // existing се следи от EF: SaveChanges намира промените сам
        await _context.SaveChangesAsync();

        _logos.Delete(oldLogo);

        TempData["SuccessMessage"] =
            "Отборът беше редактиран успешно.";

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        Team? team = await _context.Teams.FindAsync(id);

        if (team == null)
        {
            return NotFound();
        }

        // мачовете пазят историята: FK Matches -> Teams е NO ACTION
        bool hasMatches = await _context.Matches
            .AnyAsync(match =>
                match.HomeTeamId == id ||
                match.AwayTeamId == id);

        if (hasMatches)
        {
            TempData["ErrorMessage"] =
                $"Отборът \"{team.Name}\" има мачове и не може " +
                "да бъде изтрит.";

            return RedirectToAction(nameof(Index));
        }

        // базата довършва сама:
        // играчите -> TeamId = NULL (SET NULL),
        // заявките към отбора се изтриват (CASCADE)
        _context.Teams.Remove(team);

        await _context.SaveChangesAsync();

        // и файлът с логото - иначе остава на диска завинаги
        _logos.Delete(team.LogoPath);

        TempData["SuccessMessage"] =
            "Отборът беше изтрит.";

        return RedirectToAction(nameof(Index));
    }

    // само играч: админът получава 403 (страницата Forbidden)
    [Authorize(Roles = "Player")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Apply(
        int teamId)
    {
        ApplicationUser? player =
            await _userManager.GetUserAsync(User);

        if (player == null)
        {
            return Challenge();
        }

        if (player.TeamId != null)
        {
            TempData["ErrorMessage"] =
                "Вече участваш в отбор.";

            return RedirectToAction(nameof(Index));
        }

        bool isCoach =
            await _context.Teams
                .AnyAsync(team =>
                    team.CoachId == player.Id);

        if (isCoach)
        {
            TempData["ErrorMessage"] =
                "Треньор не може да бъде играч.";

            return RedirectToAction(nameof(Index));
        }

        Team? team =
            await _context.Teams.FindAsync(teamId);

        if (team == null)
        {
            return NotFound();
        }

        bool requestExists =
            await _context.TeamJoinRequests
                .AnyAsync(request =>
                    request.PlayerId == player.Id &&
                    request.TeamId == teamId &&
                    request.Status == RequestStatus.Pending);

        if (requestExists)
        {
            TempData["ErrorMessage"] =
                "Вече имаш чакаща заявка към този отбор.";

            return RedirectToAction(nameof(Index));
        }

        TeamJoinRequest joinRequest =
            new TeamJoinRequest
            {
                PlayerId = player.Id,
                TeamId = teamId,
                Status = RequestStatus.Pending,
                CreatedOn = DateTime.Now
            };

        _context.TeamJoinRequests.Add(joinRequest);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Заявката беше изпратена успешно.";

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> Requests()
    {
        List<TeamJoinRequest> requests =
            await _context.TeamJoinRequests
                .Include(request => request.Player)
                .Include(request => request.Team)
                .Where(request =>
                    request.Status == RequestStatus.Pending)
                .OrderBy(request =>
                    request.CreatedOn)
                .ToListAsync();

        return View(requests);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(
        int id)
    {
        TeamJoinRequest? request =
            await _context.TeamJoinRequests
                .Include(item => item.Player)
                .FirstOrDefaultAsync(item =>
                    item.Id == id);

        if (request == null)
        {
            return NotFound();
        }

        if (request.Status != RequestStatus.Pending)
        {
            TempData["ErrorMessage"] =
                "Тази заявка вече е обработена.";

            return RedirectToAction(
                nameof(Requests)
            );
        }

        if (request.Player == null)
        {
            return NotFound();
        }

        if (request.Player.TeamId != null)
        {
            request.Status = RequestStatus.Rejected;

            await _context.SaveChangesAsync();

            TempData["ErrorMessage"] =
                "Играчът вече е в друг отбор.";

            return RedirectToAction(
                nameof(Requests)
            );
        }

        // Транзакция: двата записа вървят заедно - или играчът е в
        // отбора И другите му заявки са отхвърлени, или нищо не се
        // променя. Без нея срив между тях оставя играч в отбора
        // с все още "чакащи" заявки към други отбори
        await using IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            request.Player.TeamId = request.TeamId;
            request.Status = RequestStatus.Approved;

            await _context.SaveChangesAsync();

            List<TeamJoinRequest> otherRequests =
                await _context.TeamJoinRequests
                    .Where(item =>
                        item.PlayerId ==
                        request.PlayerId &&
                        item.Id != request.Id &&
                        item.Status == RequestStatus.Pending)
                    .ToListAsync();

            foreach (TeamJoinRequest otherRequest
                     in otherRequests)
            {
                otherRequest.Status = RequestStatus.Rejected;
            }

            // Играч от отбор не може да бъде треньор - чакащите му
            // заявки за треньор също отпадат (огледално на ApproveCoach)
            List<CoachRequest> coachRequests =
                await _context.CoachRequests
                    .Where(item =>
                        item.PlayerId == request.PlayerId &&
                        item.Status == RequestStatus.Pending)
                    .ToListAsync();

            foreach (CoachRequest coachRequest in coachRequests)
            {
                coachRequest.Status = RequestStatus.Rejected;
            }

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            // връща и първия запис; грешката отива към
            // ExceptionHandlingMiddleware (лог + страница 500)
            await transaction.RollbackAsync();

            throw;
        }

        _logger.LogInformation(
            "Заявка {RequestId} одобрена: играч {PlayerId} е в отбор {TeamId}",
            request.Id,
            request.PlayerId,
            request.TeamId);

        TempData["SuccessMessage"] =
            "Играчът беше добавен към отбора.";

        return RedirectToAction(nameof(Requests));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(
        int id)
    {
        TeamJoinRequest? request =
            await _context.TeamJoinRequests
                .FindAsync(id);

        if (request == null)
        {
            return NotFound();
        }

        // страницата може да е стара: заявката вече е одобрена или
        // отказана в друг раздел - не пишем "отказана", щом не е
        if (request.Status != RequestStatus.Pending)
        {
            TempData["ErrorMessage"] =
                "Тази заявка вече е обработена.";

            return RedirectToAction(nameof(Requests));
        }

        request.Status = RequestStatus.Rejected;

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Заявката беше отказана.";

        return RedirectToAction(nameof(Requests));
    }

    [Authorize(Roles = "Player")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyCoach(
        int teamId)
    {
        ApplicationUser? player =
            await _userManager.GetUserAsync(User);

        if (player == null)
        {
            return Challenge();
        }

        if (player.TeamId != null)
        {
            TempData["ErrorMessage"] =
                "Играч от отбор не може да бъде треньор.";

            return RedirectToAction(nameof(Index));
        }

        bool isCoach =
            await _context.Teams
                .AnyAsync(team =>
                    team.CoachId == player.Id);

        if (isCoach)
        {
            TempData["ErrorMessage"] =
                "Вече си треньор на отбор.";

            return RedirectToAction(nameof(Index));
        }

        Team? team =
            await _context.Teams.FindAsync(teamId);

        if (team == null)
        {
            return NotFound();
        }

        if (team.CoachId != null)
        {
            TempData["ErrorMessage"] =
                "Отборът вече има треньор.";

            return RedirectToAction(nameof(Index));
        }

        bool requestExists =
            await _context.CoachRequests
                .AnyAsync(request =>
                    request.PlayerId == player.Id &&
                    request.TeamId == teamId &&
                    request.Status == RequestStatus.Pending);

        if (requestExists)
        {
            TempData["ErrorMessage"] =
                "Вече имаш чакаща заявка за треньор към този отбор.";

            return RedirectToAction(nameof(Index));
        }

        CoachRequest coachRequest =
            new CoachRequest
            {
                PlayerId = player.Id,
                TeamId = teamId
            };

        _context.CoachRequests.Add(coachRequest);

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Заявката за треньор беше изпратена успешно.";

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> CoachRequests()
    {
        List<CoachRequest> requests =
            await _context.CoachRequests
                .Include(request => request.Player)
                .Include(request => request.Team)
                .Where(request =>
                    request.Status == RequestStatus.Pending)
                .OrderBy(request =>
                    request.CreatedOn)
                .ToListAsync();

        return View(requests);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveCoach(
        int id)
    {
        CoachRequest? request =
            await _context.CoachRequests
                .Include(item => item.Player)
                .Include(item => item.Team)
                .FirstOrDefaultAsync(item =>
                    item.Id == id);

        if (request == null ||
            request.Player == null ||
            request.Team == null)
        {
            return NotFound();
        }

        if (request.Status != RequestStatus.Pending)
        {
            TempData["ErrorMessage"] =
                "Тази заявка вече е обработена.";

            return RedirectToAction(
                nameof(CoachRequests)
            );
        }

        bool isCoachElsewhere =
            await _context.Teams
                .AnyAsync(team =>
                    team.CoachId == request.PlayerId);

        if (request.Team.CoachId != null ||
            request.Player.TeamId != null ||
            isCoachElsewhere)
        {
            request.Status = RequestStatus.Rejected;

            await _context.SaveChangesAsync();

            TempData["ErrorMessage"] =
                "Отборът вече има треньор или " +
                "потребителят вече е в отбор.";

            return RedirectToAction(
                nameof(CoachRequests)
            );
        }

        // Транзакция: назначаването на треньора и отхвърлянето на
        // всички останали заявки са една операция - всичко или нищо
        await using IDbContextTransaction transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            request.Team.CoachId = request.PlayerId;
            request.Status = RequestStatus.Approved;

            await _context.SaveChangesAsync();

            // Другите чакащи заявки за треньор на този
            // потребител и към този отбор вече са невалидни
            List<CoachRequest> otherCoachRequests =
                await _context.CoachRequests
                    .Where(item =>
                        item.Id != request.Id &&
                        item.Status == RequestStatus.Pending &&
                        (item.PlayerId == request.PlayerId ||
                         item.TeamId == request.TeamId))
                    .ToListAsync();

            foreach (CoachRequest otherRequest
                     in otherCoachRequests)
            {
                otherRequest.Status = RequestStatus.Rejected;
            }

            // Треньорът не може да стане играч
            List<TeamJoinRequest> joinRequests =
                await _context.TeamJoinRequests
                    .Where(item =>
                        item.PlayerId == request.PlayerId &&
                        item.Status == RequestStatus.Pending)
                    .ToListAsync();

            foreach (TeamJoinRequest joinRequest
                     in joinRequests)
            {
                joinRequest.Status = RequestStatus.Rejected;
            }

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();

            throw;
        }

        _logger.LogInformation(
            "Заявка за треньор {RequestId} одобрена: {PlayerId} води отбор {TeamId}",
            request.Id,
            request.PlayerId,
            request.TeamId);

        TempData["SuccessMessage"] =
            "Треньорът беше одобрен.";

        return RedirectToAction(nameof(CoachRequests));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectCoach(
        int id)
    {
        CoachRequest? request =
            await _context.CoachRequests
                .FindAsync(id);

        if (request == null)
        {
            return NotFound();
        }

        // същото като в Reject
        if (request.Status != RequestStatus.Pending)
        {
            TempData["ErrorMessage"] =
                "Тази заявка вече е обработена.";

            return RedirectToAction(nameof(CoachRequests));
        }

        request.Status = RequestStatus.Rejected;

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            "Заявката за треньор беше отказана.";

        return RedirectToAction(nameof(CoachRequests));
    }
}