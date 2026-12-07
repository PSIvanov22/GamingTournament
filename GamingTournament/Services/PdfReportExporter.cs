using GamingTournament.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static GamingTournament.Services.ReportFormatting;

namespace GamingTournament.Services;

// Стратегия "PDF" (QuestPDF). Кодът е на Петко от ReportExporter.ToPdf -
// само е преместен в отделен клас, който изпълнява IReportExporter
public class PdfReportExporter : IReportExporter
{
    static PdfReportExporter()
    {
        // QuestPDF is free for non-commercial / small projects, but the
        // license has to be chosen once before the first document
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public string Format => "pdf";

    public string DisplayName => "PDF";

    public string ContentType => "application/pdf";

    public string FileExtension => ".pdf";

    public byte[] Export(ReportData data)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);

                // Arial has Cyrillic; the default QuestPDF font may not
                page.DefaultTextStyle(style =>
                    style.FontSize(10).FontFamily("Arial"));

                page.Header().Column(column =>
                {
                    column.Item()
                        .Text("GamingTournament - справка")
                        .FontSize(18)
                        .Bold();

                    column.Item()
                        .Text($"Генерирана на {data.GeneratedOn:dd.MM.yyyy HH:mm}")
                        .FontSize(9)
                        .FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(10).Column(column =>
                {
                    column.Spacing(14);

                    AddTable(
                        column,
                        "Обобщение",
                        new[] { "Показател", "Стойност" },
                        new float[] { 3, 1 },
                        SummaryRows(data)
                            .Select(row => new[]
                            {
                                row[0]!.ToString()!,
                                row[1]!.ToString()!
                            })
                            .ToList());

                    AddTable(
                        column,
                        "Изиграни мачове по месеци",
                        new[] { "Месец", "Мачове" },
                        new float[] { 2, 1 },
                        data.MatchesByMonth
                            .Select(item => new[]
                            {
                                item.Label,
                                item.Count.ToString()
                            })
                            .ToList());

                    AddTable(
                        column,
                        "Най-играни игри",
                        new[] { "Игра", "Турнири", "Мачове" },
                        new float[] { 3, 1, 1 },
                        data.Games
                            .Select(item => new[]
                            {
                                item.Game,
                                item.Tournaments.ToString(),
                                item.Matches.ToString()
                            })
                            .ToList());

                    AddTable(
                        column,
                        "Заявки по месеци (играчи и треньори)",
                        new[] { "Месец", "Одобрени", "Отхвърлени", "Чакащи" },
                        new float[] { 2, 1, 1, 1 },
                        data.RequestsByMonth
                            .Select(item => new[]
                            {
                                item.Label,
                                item.Approved.ToString(),
                                item.Rejected.ToString(),
                                item.Pending.ToString()
                            })
                            .ToList());

                    string tournamentName =
                        data.SelectedTournament?.Name ?? "-";

                    AddTable(
                        column,
                        $"Класиране - {tournamentName}",
                        new[] { "#", "Отбор", "М", "П", "Р", "З", "Голове", "Точки" },
                        new float[] { 0.5f, 3, 0.7f, 0.7f, 0.7f, 0.7f, 1.2f, 1 },
                        data.Standings
                            .Select((row, index) => new[]
                            {
                                (index + 1).ToString(),
                                row.TeamName,
                                row.Played.ToString(),
                                row.Wins.ToString(),
                                row.Draws.ToString(),
                                row.Losses.ToString(),
                                $"{row.GoalsFor}:{row.GoalsAgainst}",
                                row.Points.ToString()
                            })
                            .ToList());

                    AddTable(
                        column,
                        $"Мачове - {tournamentName}",
                        new[] { "Дата", "Домакин", "Резултат", "Гост", "Статус" },
                        new float[] { 1.6f, 2.2f, 1, 2.2f, 1.4f },
                        data.Matches
                            .Select(match => new[]
                            {
                                match.ScheduledOn.ToString("dd.MM.yyyy HH:mm"),
                                match.HomeTeam?.Name ?? "-",
                                ScoreText(match),
                                match.AwayTeam?.Name ?? "-",
                                StatusText(match)
                            })
                            .ToList());
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Страница ");
                    text.CurrentPageNumber();
                    text.Span(" от ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void AddTable(
        ColumnDescriptor column,
        string title,
        string[] headers,
        float[] widths,
        List<string[]> rows)
    {
        column.Item().Text(title).FontSize(13).Bold();

        if (rows.Count == 0)
        {
            column.Item()
                .Text("Няма данни.")
                .FontColor(Colors.Grey.Darken1);

            return;
        }

        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                foreach (float width in widths)
                {
                    columns.RelativeColumn(width);
                }
            });

            table.Header(header =>
            {
                foreach (string text in headers)
                {
                    header.Cell()
                        .Background(Colors.Grey.Lighten2)
                        .Padding(4)
                        .Text(text)
                        .Bold();
                }
            });

            foreach (string[] row in rows)
            {
                foreach (string value in row)
                {
                    table.Cell()
                        .BorderBottom(0.5f)
                        .BorderColor(Colors.Grey.Lighten2)
                        .Padding(4)
                        .Text(value);
                }
            }
        });
    }
}
