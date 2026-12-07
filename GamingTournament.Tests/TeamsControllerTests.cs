using GamingTournament.Controllers;
using GamingTournament.Models;
using GamingTournament.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GamingTournament.Tests;

// Requests to join a team (Approve / Reject) and editing a team.
// These actions use only the database, so UserManager is not needed
public class TeamsControllerTests
{
    private static TeamsController CreateController(TestDb db)
    {
        TeamsController controller = new TeamsController(
            db.Context,
            // UserManager: only Apply/ApplyCoach use it, not tested here
            null!,
            NullLogger<TeamsController>.Instance,
            // logo storage: no logo is uploaded in these tests,
            // and Delete(null) returns before touching the disk
            new TeamLogoStorage(null!));

        // FakeTempDataProvider lives in MatchesControllerTests.cs
        controller.TempData = new TempDataDictionary(
            new DefaultHttpContext(), new FakeTempDataProvider());

        return controller;
    }

    // one player without a team and two teams
    private static (ApplicationUser, Team, Team) SeedBasics(TestDb db)
    {
        ApplicationUser player = new ApplicationUser { UserName = "player1" };
        Team alpha = new Team { Name = "Alpha" };
        Team beta = new Team { Name = "Beta" };

        db.Context.AddRange(player, alpha, beta);
        db.Context.SaveChanges();

        return (player, alpha, beta);
    }

    [Fact]
    public async Task Approve_PendingRequest_AddsPlayerAndRejectsOtherRequests()
    {
        using TestDb db = new TestDb();
        var (player, alpha, beta) = SeedBasics(db);

        // the player asked to join both teams and to coach Beta
        TeamJoinRequest toAlpha = new TeamJoinRequest
            { PlayerId = player.Id, TeamId = alpha.Id };
        TeamJoinRequest toBeta = new TeamJoinRequest
            { PlayerId = player.Id, TeamId = beta.Id };
        CoachRequest coachBeta = new CoachRequest
            { PlayerId = player.Id, TeamId = beta.Id };

        db.Context.AddRange(toAlpha, toBeta, coachBeta);
        db.Context.SaveChanges();

        IActionResult result =
            await CreateController(db).Approve(toAlpha.Id);

        Assert.IsType<RedirectToActionResult>(result);

        // read again from the database, not from the tracked objects
        db.Context.ChangeTracker.Clear();

        Assert.Equal(alpha.Id,
            (await db.Context.Users.FindAsync(player.Id))!.TeamId);
        Assert.Equal(RequestStatus.Approved,
            (await db.Context.TeamJoinRequests.FindAsync(toAlpha.Id))!.Status);
        Assert.Equal(RequestStatus.Rejected,
            (await db.Context.TeamJoinRequests.FindAsync(toBeta.Id))!.Status);
        Assert.Equal(RequestStatus.Rejected,
            (await db.Context.CoachRequests.FindAsync(coachBeta.Id))!.Status);
    }

    [Fact]
    public async Task Reject_PendingRequest_SetsRejected()
    {
        using TestDb db = new TestDb();
        var (player, alpha, _) = SeedBasics(db);

        TeamJoinRequest request = new TeamJoinRequest
            { PlayerId = player.Id, TeamId = alpha.Id };
        db.Context.TeamJoinRequests.Add(request);
        db.Context.SaveChanges();

        TeamsController controller = CreateController(db);
        await controller.Reject(request.Id);

        db.Context.ChangeTracker.Clear();

        Assert.Equal(RequestStatus.Rejected,
            (await db.Context.TeamJoinRequests.FindAsync(request.Id))!.Status);
        Assert.NotNull(controller.TempData["SuccessMessage"]);
    }

    [Fact]
    public async Task Reject_AlreadyApprovedRequest_ShowsErrorAndKeepsStatus()
    {
        using TestDb db = new TestDb();
        var (player, alpha, _) = SeedBasics(db);

        // approved earlier (for example in another browser tab)
        TeamJoinRequest request = new TeamJoinRequest
        {
            PlayerId = player.Id, TeamId = alpha.Id,
            Status = RequestStatus.Approved
        };
        db.Context.TeamJoinRequests.Add(request);
        db.Context.SaveChanges();

        TeamsController controller = CreateController(db);
        await controller.Reject(request.Id);

        db.Context.ChangeTracker.Clear();

        Assert.Equal(RequestStatus.Approved,
            (await db.Context.TeamJoinRequests.FindAsync(request.Id))!.Status);
        Assert.NotNull(controller.TempData["ErrorMessage"]);
        Assert.Null(controller.TempData["SuccessMessage"]);
    }

    [Fact]
    public async Task Edit_ChangesTheNameButKeepsTheCoach()
    {
        using TestDb db = new TestDb();
        var (coach, alpha, _) = SeedBasics(db);

        alpha.CoachId = coach.Id;
        db.Context.SaveChanges();

        // what the edit form sends: no CoachId field at all
        Team fromForm = new Team
        {
            Id = alpha.Id,
            Name = "Alpha Renamed",
            Country = "BG",
            FoundedYear = 2020
        };

        IActionResult result =
            await CreateController(db).Edit(alpha.Id, fromForm, null);

        Assert.IsType<RedirectToActionResult>(result);

        db.Context.ChangeTracker.Clear();
        Team saved = (await db.Context.Teams.FindAsync(alpha.Id))!;

        Assert.Equal("Alpha Renamed", saved.Name);
        Assert.Equal(coach.Id, saved.CoachId);
    }
}
