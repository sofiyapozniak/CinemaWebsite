using System.Text;
using CinemaWebsite.BLL.Services.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace CinemaWebsite.Tests.Users;

public class AvatarFileValidatorTests
{
    private const string JpegHeader = "\u00FF\u00D8\u00FF\u00E0";

    private const string PngHeader = "\u0089PNG\r\n\u001A\n";

    private static IFormFile CreateFile(
        string fileName,
        string contentType,
        byte[] content)
    {
        return new FormFile(
            new MemoryStream(content),
            0,
            content.Length,
            "file",
            fileName)
        {
            Headers = new HeaderDictionary
            {
                ["Content-Type"] = new StringValues(contentType)
            }
        };
    }

    private static byte[] Bytes(string prefix, int totalLength, byte fill = 0x37)
    {
        var bytes = new byte[totalLength];
        var prefixBytes = Encoding.Latin1.GetBytes(prefix);

        prefixBytes.AsSpan(0, Math.Min(prefixBytes.Length, totalLength)).CopyTo(bytes);

        for (var index = Math.Min(prefixBytes.Length, totalLength); index < totalLength; index++)
        {
            bytes[index] = fill;
        }

        return bytes;
    }

    [Fact]
    public void GetError_ShouldAcceptJpeg()
    {
        var file = CreateFile("photo.jpg", "image/jpeg", Bytes(JpegHeader, 2048));

        var error = AvatarFileValidator.GetError(file, out var extension);

        Assert.Null(error);
        Assert.Equal(".jpg", extension);
    }

    [Fact]
    public void GetError_ShouldAcceptPng()
    {
        var file = CreateFile("photo.png", "image/png", Bytes(PngHeader, 2048));

        var error = AvatarFileValidator.GetError(file, out var extension);

        Assert.Null(error);
        Assert.Equal(".png", extension);
    }

    [Fact]
    public void GetError_ShouldAcceptWebp()
    {
        var content = Bytes("RIFF\0\0\0\0WEBPVP8 ", 2048);

        var file = CreateFile("photo.webp", "image/webp", content);

        var error = AvatarFileValidator.GetError(file, out var extension);

        Assert.Null(error);
        Assert.Equal(".webp", extension);
    }

    [Fact]
    public void GetError_ShouldReturnNotSelectedMessage_WhenFileIsNull()
    {
        var error = AvatarFileValidator.GetError(null, out var extension);

        Assert.Equal(AvatarFileValidator.NotSelectedMessage, error);
        Assert.Equal(string.Empty, extension);
    }

    [Fact]
    public void GetError_ShouldReturnNotSelectedMessage_WhenFileIsEmpty()
    {
        var file = CreateFile("photo.jpg", "image/jpeg", Array.Empty<byte>());

        var error = AvatarFileValidator.GetError(file, out _);

        Assert.Equal(AvatarFileValidator.NotSelectedMessage, error);
    }

    // Файл ровно лимита проходит, на байт больше — нет.
    [Fact]
    public void GetError_ShouldRejectFilesOverSizeLimit()
    {
        var limitContent = Bytes(JpegHeader, (int)AvatarFileValidator.MaxBytes);

        var oversized = new byte[AvatarFileValidator.MaxBytes + 1];

        limitContent.CopyTo(oversized, 0);

        var limitError = AvatarFileValidator.GetError(
            CreateFile("photo.jpg", "image/jpeg", limitContent),
            out _);

        var oversizedError = AvatarFileValidator.GetError(
            CreateFile("photo.jpg", "image/jpeg", oversized),
            out _);

        Assert.Null(limitError);
        Assert.Equal(AvatarFileValidator.TooLargeMessage, oversizedError);
    }

    // Тип проверяется по содержимому: расширение и заявленный тип не помогают.
    [Theory]
    [InlineData("photo.jpg", "image/jpeg")]
    [InlineData("photo.png", "image/png")]
    [InlineData("photo.webp", "image/webp")]
    public void GetError_ShouldRejectExecutable_RenamedAsImage(
        string fileName,
        string contentType)
    {
        var file = CreateFile(
            fileName,
            contentType,
            Bytes("MZ\u0090\0\u0003\0\0\0\u0004", 4096));

        var error = AvatarFileValidator.GetError(file, out var extension);

        Assert.Equal(AvatarFileValidator.WrongFormatMessage, error);
        Assert.Equal(string.Empty, extension);
    }

    [Theory]
    // HTML- или SVG-файл с расширением картинки не проходит.
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script/></svg>")]
    [InlineData("<html><body><script>alert(1)</script></body></html>")]
    [InlineData("%PDF-1.7 sample pdf content")]
    [InlineData("GIF89a\u0001\0\u0001\0\0\0\0")]
    [InlineData("BM\u00B8\0\0\0\0\0\0\0")]
    public void GetError_ShouldRejectOtherFormats_EvenWithImageExtension(string prefix)
    {
        var file = CreateFile(
            "photo.jpg",
            "image/jpeg",
            Bytes(prefix, 2048));

        var error = AvatarFileValidator.GetError(file, out _);

        Assert.Equal(AvatarFileValidator.WrongFormatMessage, error);
    }

    [Fact]
    public void GetError_ShouldRejectTruncatedImage()
    {
        // Два байта от сигнатуры JPEG: для распознавания нужно три.
        var file = CreateFile(
            "photo.jpg",
            "image/jpeg",
            Bytes(JpegHeader, 2));

        var error = AvatarFileValidator.GetError(file, out _);

        Assert.Equal(AvatarFileValidator.WrongFormatMessage, error);
    }

    // Имя и заявленный тип говорят одно, содержимое — другое: расширение
    // для сохранения выбирается по содержимому файла.
    [Fact]
    public void GetError_ShouldIgnoreContentTypeAndFileName()
    {
        var file = CreateFile(
            "avatar.JPG",
            "image/png",
            Bytes(PngHeader, 2048));

        var error = AvatarFileValidator.GetError(file, out var extension);

        Assert.Null(error);
        Assert.Equal(".png", extension);
    }
}
