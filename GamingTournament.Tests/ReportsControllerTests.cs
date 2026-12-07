using GamingTournament.Controllers;
using GamingTournament.Models;
using GamingTournament.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GamingTournament.Tests;

// Задание 9: тестове с Moq.
// Mock = "дубльор" на интерфейс. Контролерът не знае, че говори с
// фалшив IReportService - базата изобщо не участва в тези тестове.
// Проверяваме какво контролерът прави с данните и колко пъти вика сервиса
public class ReportsControllerTests
{
    private readonly Mock<IReportService> _reports = new Mock<IReportService>();

    private readonly Mock<IReportExporter> _pdf = new Mock<IReportExporter>();

    // готови "данни от базата" за турнир 1
    private readonly ReportData _data = new ReportData
    {
        TeamCount = 6,
        SelectedTournament = new Tournament { Id = 1, Name = "Autumn Cup", Game = "CS2" }
    };

    public ReportsControllerTests()
    {
        // фалшивата стратегия: представя се като "pdf" и връща 3 байта
        _pdf.Setup(exporter => exporter.Format).Returns("pdf");
        _pdf.Setup(exporter => exporter.ContentType).Returns("application/pdf");
        _pdf.Setup(exporter => exporter.FileExtension).Returns(".pdf");
        _pdf.Setup(exporter => exporter.Export(It.IsAny<ReportData>()))
            .Returns(new byte[] { 1, 2, 3 });
    }

    private ReportsController CreateController()
    {
        ReportExporterFactory factory =
            new ReportExporterFactory(new[] { _pdf.Object });

        ReportsController controller = new ReportsController(
            _reports.Object,
            factory,
            NullLogger<ReportsController>.Instance);

        // Export чете User.Identity - в тест няма HTTP заявка, даваме празна
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        return controller;
    }

    [Fact]
    public async Task Index_ReturnsViewWithTheReport()
    {
        // Setup: когато контролерът поиска турнир 1, върни _data
        _reports.Setup(service => service.BuildAsync(1)).ReturnsAsync(_data);

        IActionResult result = await CreateController().Index(1);

        ViewResult view = Assert.IsType<ViewResult>(result);
        Assert.Same(_data, view.Model);

        // Verify: сервисът е извикан точно веднъж и точно с 1
        _reports.Verify(service => service.BuildAsync(1), Times.Once);
    }

    [Fact]
    public async Task Index_UnknownTournament_ReturnsNotFound()
    {
        // турнир 99 няма: сервисът връща данни без избран турнир
        _reports.Setup(service => service.BuildAsync(99))
            .ReturnsAsync(new ReportData());

        IActionResult result = await CreateController().Index(99);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Export_Pdf_ReturnsTheFileFromTheStrategy()
    {
        _reports.Setup(service => service.BuildAsync(1)).ReturnsAsync(_data);

        IActionResult result = await CreateController().Export("pdf", 1);

        FileContentResult file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal(new byte[] { 1, 2, 3 }, file.FileContents);
        Assert.EndsWith(".pdf", file.FileDownloadName);

        // стратегията е получила точно данните от сервиса
        _pdf.Verify(exporter => exporter.Export(_data), Times.Once);
    }

    [Fact]
    public async Task Export_UnknownFormat_ReturnsNotFound_WithoutQueryingTheService()
    {
        IActionResult result = await CreateController().Export("docx", 1);

        Assert.IsType<NotFoundResult>(result);

        // непознат формат -> базата изобщо не се пита
        _reports.Verify(
            service => service.BuildAsync(It.IsAny<int?>()),
            Times.Never);
    }
}
