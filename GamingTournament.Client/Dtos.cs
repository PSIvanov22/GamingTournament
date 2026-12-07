namespace GamingTournament.Client;

// Свои копия на DTO-тата от сайта (Models/Api/ApiDtos.cs).
// Клиентът е отделна програма - не вижда класовете на сайта,
// знае само формата на JSON-а. Имената на свойствата съвпадат
// с полетата в JSON ("name" -> Name), регистърът не е важен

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
    string Status,
    int? HomeScore,
    int? AwayScore);

public record TeamDto(
    int Id,
    string Name,
    string? Country,
    int? FoundedYear,
    int PlayerCount,
    bool HasCoach,
    string? LogoPath);
