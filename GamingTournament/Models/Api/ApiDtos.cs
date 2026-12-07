namespace GamingTournament.Models.Api;

// DTO (Data Transfer Object) - само това, което API показва навън.
// Защо не връщаме самите модели (Team, Match...):
//  1) Team.Members е List<ApplicationUser> - с имейли и хеш на паролата;
//  2) Team -> Members -> Team -> Members... е безкраен цикъл за JSON;
//  3) ако преименуваме колона в базата, клиентът не се чупи.
// record: кратък запис на клас само с данни (конструктор + свойства)

public record TournamentDto(
    int Id,
    string Name,
    string Game,
    DateTime StartDate,
    DateTime EndDate,
    int MatchCount);

public record MatchDto(
    int Id,
    int TournamentId,
    string TournamentName,
    string HomeTeam,
    string AwayTeam,
    DateTime ScheduledOn,
    string Status,       // "Scheduled" / "Finished" / "Cancelled"
    int? HomeScore,      // null, докато мачът не е изигран
    int? AwayScore);

public record TeamDto(
    int Id,
    string Name,
    string? Country,
    int? FoundedYear,
    int PlayerCount,
    bool HasCoach,
    string? LogoPath);
