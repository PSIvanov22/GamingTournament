using GamingTournament.Models;

namespace GamingTournament.Services;

// Шаблон Strategy (Задание 10): една "стратегия" за всеки формат.
// Контролерът знае само този интерфейс - не знае дали отдолу е
// QuestPDF, ClosedXML или обикновен текст.
// Нов формат = нов клас + един ред в Program.cs, контролерът не се пипа
public interface IReportExporter
{
    // ключ в адреса: /Reports/Export?format=pdf
    string Format { get; }

    // текст на бутона
    string DisplayName { get; }

    // MIME тип - браузърът по него разбира какъв е файлът
    string ContentType { get; }

    // ".pdf", ".xlsx", ".csv"
    string FileExtension { get; }

    byte[] Export(ReportData data);
}
