using GamingTournament.Services;
using Microsoft.AspNetCore.Http;

namespace GamingTournament.Tests;

// Задание 5: проверката на каченото лого
public class LogoValidatorTests
{
    // "качен файл" в паметта - същото, което ASP.NET подава от формата
    private static IFormFile MakeFile(string fileName, byte[] content)
    {
        MemoryStream stream = new MemoryStream(content);

        return new FormFile(stream, 0, content.Length, "logo", fileName);
    }

    // истинско начало на PNG + малко "тяло"
    private static byte[] PngBytes(int size = 100)
    {
        byte[] bytes = new byte[size];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        return bytes;
    }

    [Fact]
    public void RealPng_IsAccepted()
    {
        string? error = LogoValidator.Validate(MakeFile("wolves.png", PngBytes()));

        Assert.Null(error);
    }

    [Fact]
    public void RealJpeg_IsAccepted()
    {
        byte[] jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };

        Assert.Null(LogoValidator.Validate(MakeFile("wolves.JPG", jpeg)));
    }

    [Fact]
    public void TextFileRenamedToPng_IsRejected()
    {
        byte[] text = System.Text.Encoding.UTF8.GetBytes("hello, I am not a picture");

        string? error = LogoValidator.Validate(MakeFile("logo.png", text));

        Assert.NotNull(error);
    }

    [Fact]
    public void FileOver2Mb_IsRejected()
    {
        // 3 MB, но с правилно начало - спира само заради размера
        string? error = LogoValidator.Validate(
            MakeFile("big.png", PngBytes(3 * 1024 * 1024)));

        Assert.Equal("Логото трябва да е до 2 MB.", error);
    }

    [Fact]
    public void GifExtension_IsRejected()
    {
        byte[] gif = System.Text.Encoding.ASCII.GetBytes("GIF89a......");

        Assert.NotNull(LogoValidator.Validate(MakeFile("logo.gif", gif)));
    }

    [Fact]
    public void JpegNamedAsPng_IsRejected()
    {
        byte[] jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10 };

        Assert.NotNull(LogoValidator.Validate(MakeFile("logo.png", jpeg)));
    }
}
