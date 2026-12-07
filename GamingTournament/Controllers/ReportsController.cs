using GamingTournament.Models;
using GamingTournament.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GamingTournament.Controllers;

// statistics and exports - only for the administrator
[Authorize(Roles = "Admin")]
public class ReportsController : Controller
{
    private readonly IReportService _reports;

    private readonly ReportExporterFactory _exporters;

    private readonly ILogger<ReportsController> _logger;

    public ReportsController(
        IReportService reports,
        ReportExporterFactory exporters,
        ILogger<ReportsController> logger)
    {
        _reports = reports;
        _exporters = exporters;
        _logger = logger;
    }

    // tournamentId: which tournament the table and the match list
    // are about; without it the newest tournament is used
    public async Task<IActionResult> Index(int? tournamentId)
    {
        ReportData data = await _reports.BuildAsync(tournamentId);

        if (tournamentId != null && data.SelectedTournament == null)
        {
            return NotFound();
        }

        // бутоните за изтегляне се правят от списъка на фабриката
        ViewBag.Exporters = _exporters.All;

        return View(data);
    }

    // Едно действие за всички формати:
    // /Reports/Export?format=pdf&tournamentId=1
    // Кой клас прави файла, решава фабриката, не контролерът
    public async Task<IActionResult> Export(string format, int? tournamentId)
    {
        IReportExporter? exporter = _exporters.Get(format);

        if (exporter == null)
        {
            return NotFound();
        }

        ReportData data = await _reports.BuildAsync(tournamentId);

        if (tournamentId != null && data.SelectedTournament == null)
        {
            return NotFound();
        }

        // тук е цялата "магия" на Strategy: един и същ ред
        // работи за PDF, Excel и CSV
        byte[] file = exporter.Export(data);

        _logger.LogInformation(
            "Експорт {Format}: {User}, турнир {TournamentId}, {Bytes} байта",
            exporter.Format,
            User.Identity?.Name,
            data.SelectedTournament?.Id,
            file.Length);

        return File(
            file,
            exporter.ContentType,
            $"report-{DateTime.Now:yyyyMMdd-HHmm}{exporter.FileExtension}");
    }
}
