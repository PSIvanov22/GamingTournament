using GamingTournament.Services;

namespace GamingTournament.Tests;

// Задание 10: фабриката избира стратегия по името на формата
public class ReportExporterFactoryTests
{
    private static ReportExporterFactory MakeFactory()
    {
        return new ReportExporterFactory(new IReportExporter[]
        {
            new PdfReportExporter(),
            new ExcelReportExporter(),
            new CsvReportExporter()
        });
    }

    [Theory]
    [InlineData("pdf", typeof(PdfReportExporter))]
    [InlineData("excel", typeof(ExcelReportExporter))]
    [InlineData("csv", typeof(CsvReportExporter))]
    [InlineData("PDF", typeof(PdfReportExporter))] // главни букви от адреса
    public void Get_ReturnsTheRightStrategy(string format, Type expected)
    {
        IReportExporter? exporter = MakeFactory().Get(format);

        Assert.IsType(expected, exporter);
    }

    [Theory]
    [InlineData("docx")]
    [InlineData("")]
    [InlineData(null)]
    public void Get_UnknownFormat_ReturnsNull(string? format)
    {
        Assert.Null(MakeFactory().Get(format));
    }

    [Fact]
    public void Csv_HasHeaderAndBom()
    {
        byte[] file = new CsvReportExporter().Export(new GamingTournament.Models.ReportData());

        // EF BB BF - UTF-8 BOM, за да покаже Excel кирилицата правилно
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, file.Take(3).ToArray());

        string text = System.Text.Encoding.UTF8.GetString(file, 3, file.Length - 3);
        Assert.StartsWith("#;Отбор;", text);
    }
}
