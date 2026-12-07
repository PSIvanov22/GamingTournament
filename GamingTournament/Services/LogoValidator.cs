namespace GamingTournament.Services;

// Проверка на качено лого (Задание 5).
// Файлът идва от потребителя - не вярваме нито на името, нито на
// разширението, нито на типа, който браузърът казва. Гледаме размера
// и първите байтове ("магическото число") на самото съдържание
public static class LogoValidator
{
    public const long MaxBytes = 2 * 1024 * 1024; // 2 MB

    private static readonly string[] AllowedExtensions =
    {
        ".png", ".jpg", ".jpeg"
    };

    // PNG винаги започва с 89 50 4E 47 (".PNG"), JPEG - с FF D8 FF
    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47 };

    private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };

    // null - файлът е наред, иначе - текст на грешката за формата
    public static string? Validate(IFormFile file)
    {
        if (file.Length == 0)
        {
            return "Файлът е празен.";
        }

        if (file.Length > MaxBytes)
        {
            return "Логото трябва да е до 2 MB.";
        }

        string extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (!AllowedExtensions.Contains(extension))
        {
            return "Неподдържан формат. Разрешени са PNG и JPG.";
        }

        // текстов файл, преименуван на logo.png, спира тук
        byte[] header = new byte[4];

        using (Stream stream = file.OpenReadStream())
        {
            int read = stream.Read(header, 0, header.Length);

            if (read < 3)
            {
                return "Неподдържан формат. Разрешени са PNG и JPG.";
            }
        }

        bool isPng = header.Take(4).SequenceEqual(PngSignature);
        bool isJpeg = header.Take(3).SequenceEqual(JpegSignature);

        // и съдържанието да отговаря на разширението:
        // JPEG с име .png също е отказан
        bool matches = extension == ".png" ? isPng : isJpeg;

        if (!matches)
        {
            return "Неподдържан формат. Разрешени са PNG и JPG.";
        }

        return null;
    }
}
