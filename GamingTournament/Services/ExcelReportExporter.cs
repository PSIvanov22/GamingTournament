using ClosedXML.Excel;
using GamingTournament.Models;
using static GamingTournament.Services.ReportFormatting;

namespace GamingTournament.Services;

// Стратегия "Excel" (ClosedXML). Кодът е на Петко (беше метод ToExcel),
// само е преместен в отделен клас, който изпълнява IReportExporter
public class ExcelReportExporter : IReportExporter
{
    public string Format => "excel";

    public string DisplayName => "Excel";

    public string ContentType =>
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public string FileExtension => ".xlsx";

    public byte[] Export(ReportData data)
    {
        using XLWorkbook workbook = new XLWorkbook();

        WriteSheet(
            workbook,
            "Обобщение",
            new[] { "Показател", "Стойност" },
            SummaryRows(data));

        WriteSheet(
            workbook,
            "Класиране",
            new[] { "#", "Отбор", "Мачове", "Победи", "Равенства",
                    "Загуби", "Вкарани", "Получени", "Разлика", "Точки" },
            data.Standings.Select((row, index) => new object?[]
            {
                index + 1,
                row.TeamName,
                row.Played,
                row.Wins,
                row.Draws,
                row.Losses,
                row.GoalsFor,
                row.GoalsAgainst,
                row.GoalDifference,
                row.Points
            }));

        WriteSheet(
            workbook,
            "Мачове",
            new[] { "Дата", "Турнир", "Домакин", "Резултат",
                    "Гост", "Статус" },
            data.Matches.Select(match => new object?[]
            {
                match.ScheduledOn,
                data.SelectedTournament?.Name,
                match.HomeTeam?.Name,
                ScoreText(match),
                match.AwayTeam?.Name,
                StatusText(match)
            }));

        WriteSheet(
            workbook,
            "По месеци",
            new[] { "Месец", "Изиграни мачове" },
            data.MatchesByMonth.Select(item => new object?[]
            {
                item.Label,
                item.Count
            }));

        WriteSheet(
            workbook,
            "Игри",
            new[] { "Игра", "Турнири", "Мачове" },
            data.Games.Select(item => new object?[]
            {
                item.Game,
                item.Tournaments,
                item.Matches
            }));

        WriteSheet(
            workbook,
            "Заявки",
            new[] { "Месец", "Одобрени", "Отхвърлени", "Чакащи" },
            data.RequestsByMonth.Select(item => new object?[]
            {
                item.Label,
                item.Approved,
                item.Rejected,
                item.Pending
            }));

        WriteSheet(
            workbook,
            "Отбори",
            new[] { "Отбор", "Държава", "Основан", "Треньор", "Играчи" },
            data.Teams.Select(team => new object?[]
            {
                team.Name,
                team.Country,
                team.FoundedYear,
                team.Coach?.UserName,
                string.Join(", ", team.Members
                    .Select(member => member.UserName))
            }));

        using MemoryStream stream = new MemoryStream();

        workbook.SaveAs(stream);

        return stream.ToArray();
    }

    private static void WriteSheet(
        XLWorkbook workbook,
        string name,
        string[] headers,
        IEnumerable<object?[]> rows)
    {
        IXLWorksheet sheet = workbook.Worksheets.Add(name);

        for (int column = 0; column < headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = headers[column];
        }

        IXLRange headerRow = sheet.Range(1, 1, 1, headers.Length);

        headerRow.Style.Font.Bold = true;
        headerRow.Style.Font.FontColor = XLColor.White;
        headerRow.Style.Fill.BackgroundColor = XLColor.FromHtml("#7c5cff");

        int rowNumber = 2;

        foreach (object?[] row in rows)
        {
            for (int column = 0; column < row.Length; column++)
            {
                SetCell(sheet.Cell(rowNumber, column + 1), row[column]);
            }

            rowNumber++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
    }

    // numbers stay numbers and dates stay dates, so Excel can
    // sort and sum them - not everything as text
    private static void SetCell(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                break;

            case int number:
                cell.Value = number;
                break;

            case DateTime date:
                cell.Value = date;
                cell.Style.DateFormat.Format = "dd.MM.yyyy HH:mm";
                break;

            default:
                cell.Value = value.ToString() ?? "";
                break;
        }
    }
}
