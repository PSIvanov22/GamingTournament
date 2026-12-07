namespace GamingTournament.Services;

// Записва и трие файловете с логата в wwwroot/uploads/teams.
// Отделен клас, за да не е контролерът зает с пътища и папки
public class TeamLogoStorage
{
    private const string Folder = "uploads/teams";

    private readonly IWebHostEnvironment _environment;

    public TeamLogoStorage(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    // Името се генерира от нас (Guid), а не се взема от потребителя:
    // име като "../../Program.cs" не може да излезе от папката,
    // а два различни "logo.png" не се презаписват един друг.
    // Връща адреса за <img src="...">, напр. "/uploads/teams/3f2a....png"
    public async Task<string> SaveAsync(IFormFile file)
    {
        string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        string fileName = Guid.NewGuid().ToString("N") + extension;

        string directory = Path.Combine(_environment.WebRootPath, Folder);

        Directory.CreateDirectory(directory); // нищо не прави, ако я има

        string fullPath = Path.Combine(directory, fileName);

        await using (FileStream stream = new FileStream(fullPath, FileMode.CreateNew))
        {
            await file.CopyToAsync(stream);
        }

        return "/" + Folder + "/" + fileName;
    }

    // при смяна на логото и при изтриване на отбора
    public void Delete(string? logoPath)
    {
        if (string.IsNullOrEmpty(logoPath))
        {
            return;
        }

        // от базата взимаме само името на файла - дори пътят там да е
        // подправен, не можем да изтрием нищо извън папката
        string fileName = Path.GetFileName(logoPath);
        string fullPath = Path.Combine(_environment.WebRootPath, Folder, fileName);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }
}
