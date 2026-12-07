using GamingTournament.Controllers.Api;
using GamingTournament.Models;
using GamingTournament.Models.Api;
using Microsoft.AspNetCore.Mvc;

namespace GamingTournament.Tests;

// Задание 9-бис: API контролерите връщат DTO, филтрират и дават 404
public class ApiControllersTests : IDisposable
{
    private readonly TestDb _db = new TestDb();

    private readonly Tournament _cup;

    private readonly Team _alpha;

    private readonly Team _beta;

    public ApiControllersTests()
    {
        _cup = new Tournament
        {
            Name = "Winter Cup", Game = "CS2",
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 10)
        };
        _alpha = new Team { Name = "Alpha", Country = "България" };
        _beta = new Team { Name = "Beta" };

        _db.Context.AddRange(_cup, _alpha, _beta);
        _db.Context.SaveChanges();

        // един изигран и един предстоящ мач
        _db.Context.Matches.AddRange(
            new Match
            {
                TournamentId = _cup.Id, HomeTeamId = _alpha.Id, AwayTeamId = _beta.Id,
                ScheduledOn = new DateTime(2026, 1, 2, 18, 0, 0),
                HomeScore = 2, AwayScore = 1, Status = MatchStatus.Finished
            },
            new Match
            {
                TournamentId = _cup.Id, HomeTeamId = _beta.Id, AwayTeamId = _alpha.Id,
                ScheduledOn = new DateTime(2026, 1, 5, 18, 0, 0)
            });
        _db.Context.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Tournaments_GetAll_CountsMatches()
    {
        var controller = new TournamentsApiController(_db.Context);

        List<TournamentDto> result = (await controller.GetAll()).Value!;

        TournamentDto cup = Assert.Single(result);
        Assert.Equal("Winter Cup", cup.Name);
        Assert.Equal(2, cup.MatchCount);
    }

    [Fact]
    public async Task Tournaments_GetOne_Unknown_Returns404()
    {
        var controller = new TournamentsApiController(_db.Context);

        ActionResult<TournamentDto> result = await controller.GetOne(999);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Matches_FilterByStatus_ReturnsOnlyFinished()
    {
        var controller = new MatchesApiController(_db.Context);

        List<MatchDto> result =
            (await controller.GetAll(_cup.Id, MatchStatus.Finished)).Value!;

        MatchDto match = Assert.Single(result);
        Assert.Equal("Alpha", match.HomeTeam);
        Assert.Equal("Finished", match.Status);
        Assert.Equal(2, match.HomeScore);
    }

    [Fact]
    public async Task Matches_NoFilter_ReturnsAllByDate()
    {
        var controller = new MatchesApiController(_db.Context);

        List<MatchDto> result = (await controller.GetAll(null, null)).Value!;

        Assert.Equal(2, result.Count);
        Assert.True(result[0].ScheduledOn < result[1].ScheduledOn);
    }

    [Fact]
    public async Task Teams_GetAll_ReturnsDtosSortedByName()
    {
        var controller = new TeamsApiController(_db.Context);

        List<TeamDto> result = (await controller.GetAll()).Value!;

        Assert.Equal(new[] { "Alpha", "Beta" }, result.Select(team => team.Name));
        Assert.Equal("България", result[0].Country);
        Assert.False(result[0].HasCoach);
    }
}
