using GamingTournament.Models;

namespace GamingTournament.Services;

// shared by all exporters: the same texts in PDF, Excel and CSV
public static class ReportFormatting
{
    public static List<object?[]> SummaryRows(ReportData data)
    {
        return new List<object?[]>
        {
            new object?[] { "Отбори", data.TeamCount },
            new object?[] { "Играчи в отбори", data.PlayerCount },
            new object?[] { "Турнири", data.TournamentCount },
            new object?[] { "Изиграни мачове", data.FinishedMatchCount },
            new object?[] { "Предстоящи мачове", data.ScheduledMatchCount }
        };
    }

    public static string ScoreText(Match match)
    {
        return match.Status == MatchStatus.Finished
            ? $"{match.HomeScore}:{match.AwayScore}"
            : "-";
    }

    public static string StatusText(Match match)
    {
        return match.Status switch
        {
            MatchStatus.Scheduled => "Предстоящ",
            MatchStatus.Cancelled => "Отменен",
            _ => match.WinnerTeamId == null ? "Равен" : "Приключил"
        };
    }
}
