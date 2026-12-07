using System.Text;
using GamingTournament.Models;
using static GamingTournament.Services.ReportFormatting;

namespace GamingTournament.Services;

// Третата стратегия - доказателство, че шаблонът работи:
// за CSV е добавен само този клас и един ред в Program.cs.
// ReportsController не е променян
public class CsvReportExporter : IReportExporter
{
    public string Format => "csv";

    public string DisplayName => "CSV";

    public string ContentType => "text/csv";

    public string FileExtension => ".csv";

    public byte[] Export(ReportData data)
    {
        StringBuilder csv = new StringBuilder();

        // ";" - така българският Excel отваря файла в колони
        csv.AppendLine("#;Отбор;Мачове;Победи;Равенства;Загуби;Вкарани;Получени;Точки");

        int place = 1;

        foreach (StandingRow row in data.Standings)
        {
            csv.AppendLine(string.Join(";",
                place,
                Escape(row.TeamName),
                row.Played,
                row.Wins,
                row.Draws,
                row.Losses,
                row.GoalsFor,
                row.GoalsAgainst,
                row.Points));

            place++;
        }

        csv.AppendLine();
        csv.AppendLine("Дата;Домакин;Резултат;Гост;Статус");

        foreach (Match match in data.Matches)
        {
            csv.AppendLine(string.Join(";",
                match.ScheduledOn.ToString("dd.MM.yyyy HH:mm"),
                Escape(match.HomeTeam?.Name),
                ScoreText(match),
                Escape(match.AwayTeam?.Name),
                StatusText(match)));
        }

        // UTF-8 с BOM - иначе Excel показва кирилицата като "Ð¾Ñ‚..."
        return Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
            .ToArray();
    }

    // име с ";" или кавички би разместило колоните - слагаме го в кавички
    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        if (value.Contains(';') || value.Contains('"'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
