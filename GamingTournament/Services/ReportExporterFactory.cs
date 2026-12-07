namespace GamingTournament.Services;

// Шаблон Factory (Задание 10): по текст "pdf" / "excel" / "csv"
// връща правилната стратегия. Контролерът не пише if/switch по формати.
// Списъкът с експортери идва от DI: в Program.cs са регистрирани
// всички IReportExporter, и DI ги подава тук като IEnumerable
public class ReportExporterFactory
{
    private readonly List<IReportExporter> _exporters;

    public ReportExporterFactory(IEnumerable<IReportExporter> exporters)
    {
        _exporters = exporters.ToList();
    }

    // за бутоните в страницата "Справки"
    public IReadOnlyList<IReportExporter> All => _exporters;

    // null - няма такъв формат (контролерът връща 404)
    public IReportExporter? Get(string? format)
    {
        return _exporters.FirstOrDefault(exporter =>
            string.Equals(
                exporter.Format,
                format,
                StringComparison.OrdinalIgnoreCase));
    }
}
