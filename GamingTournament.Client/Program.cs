using System.Net;
using System.Net.Http.Json;
using System.Text;
using GamingTournament.Client;

// Конзолен клиент за Web API на GamingTournament (задание 9-бис).
// Първо се стартира сайтът (▶ GamingTournament), после този проект.
// Адресът може да се подаде като аргумент:
//   dotnet run -- http://localhost:5299

Console.OutputEncoding = Encoding.UTF8; // кирилицата в конзолата
Console.InputEncoding = Encoding.UTF8;

string baseAddress = args.Length > 0 ? args[0] : "http://localhost:5222/";

if (!baseAddress.EndsWith('/'))
{
    baseAddress += "/";
}

// един HttpClient за цялата програма; относителните адреси
// ("api/teams") се лепят към BaseAddress
using HttpClient http = new HttpClient
{
    BaseAddress = new Uri(baseAddress)
};

Console.WriteLine($"GamingTournament клиент -> {baseAddress}");

while (true)
{
    Console.WriteLine();
    Console.WriteLine("1 - Турнири");
    Console.WriteLine("2 - Мачове на турнир");
    Console.WriteLine("3 - Отбори");
    Console.WriteLine("0 - Изход");
    Console.Write("Избор: ");

    string? choice = Console.ReadLine();

    // Ctrl+Z / край на входа
    if (choice == null || choice.Trim() == "0")
    {
        break;
    }

    try
    {
        switch (choice.Trim())
        {
            case "1":
                await ShowTournamentsAsync(http);
                break;

            case "2":
                await ShowMatchesAsync(http);
                break;

            case "3":
                await ShowTeamsAsync(http);
                break;

            default:
                Console.WriteLine("Няма такъв избор.");
                break;
        }
    }
    catch (HttpRequestException exception)
    {
        // сайтът не е пуснат или е на друг порт
        Console.WriteLine($"Няма връзка със сървъра ({exception.Message}).");
        Console.WriteLine("Стартирай първо сайта (▶ GamingTournament).");
    }
}

Console.WriteLine("Довиждане!");

// GET api/tournaments -> List<TournamentDto>
static async Task ShowTournamentsAsync(HttpClient http)
{
    // GetFromJsonAsync: изпраща GET, чете JSON-а и го превръща в обекти
    List<TournamentDto>? tournaments =
        await http.GetFromJsonAsync<List<TournamentDto>>("api/tournaments");

    if (tournaments == null || tournaments.Count == 0)
    {
        Console.WriteLine("Няма турнири.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"{"Id",-4}{"Име",-24}{"Игра",-20}{"Период",-25}{"Мачове"}");

    foreach (TournamentDto tournament in tournaments)
    {
        string period = $"{tournament.StartDate:dd.MM.yyyy} - {tournament.EndDate:dd.MM.yyyy}";

        Console.WriteLine(
            $"{tournament.Id,-4}{tournament.Name,-24}{tournament.Game,-20}{period,-25}{tournament.MatchCount}");
    }
}

// GET api/tournaments/{id} (проверка, че го има) + GET api/matches?tournamentId={id}
static async Task ShowMatchesAsync(HttpClient http)
{
    Console.Write("Id на турнира: ");

    if (!int.TryParse(Console.ReadLine(), out int tournamentId))
    {
        Console.WriteLine("Трябва да е число.");
        return;
    }

    // GetAsync вместо GetFromJsonAsync - за да видим кода 404,
    // а не да хванем изключение
    HttpResponseMessage response = await http.GetAsync($"api/tournaments/{tournamentId}");

    if (response.StatusCode == HttpStatusCode.NotFound)
    {
        Console.WriteLine($"Няма турнир с Id {tournamentId}.");
        return;
    }

    response.EnsureSuccessStatusCode();

    TournamentDto? tournament = await response.Content.ReadFromJsonAsync<TournamentDto>();

    List<MatchDto>? matches =
        await http.GetFromJsonAsync<List<MatchDto>>($"api/matches?tournamentId={tournamentId}");

    Console.WriteLine();
    Console.WriteLine($"{tournament?.Name} ({tournament?.Game})");

    if (matches == null || matches.Count == 0)
    {
        Console.WriteLine("Няма мачове.");
        return;
    }

    foreach (MatchDto match in matches)
    {
        string score = match.Status == "Finished"
            ? $"{match.HomeScore}:{match.AwayScore}"
            : "-:-";

        string status = match.Status switch
        {
            "Scheduled" => "предстоящ",
            "Finished" => "изигран",
            "Cancelled" => "отменен",
            _ => match.Status
        };

        Console.WriteLine(
            $"{match.ScheduledOn:dd.MM.yyyy HH:mm}  {match.HomeTeam,18} {score,5}  {match.AwayTeam,-18} {status}");
    }
}

// GET api/teams -> List<TeamDto>
static async Task ShowTeamsAsync(HttpClient http)
{
    List<TeamDto>? teams = await http.GetFromJsonAsync<List<TeamDto>>("api/teams");

    if (teams == null || teams.Count == 0)
    {
        Console.WriteLine("Няма отбори.");
        return;
    }

    Console.WriteLine();
    Console.WriteLine($"{"Id",-4}{"Отбор",-20}{"Държава",-14}{"Година",-8}{"Играчи",-8}{"Треньор"}");

    foreach (TeamDto team in teams)
    {
        Console.WriteLine(
            $"{team.Id,-4}{team.Name,-20}{team.Country ?? "-",-14}{team.FoundedYear?.ToString() ?? "-",-8}" +
            $"{team.PlayerCount,-8}{(team.HasCoach ? "да" : "не")}");
    }
}
