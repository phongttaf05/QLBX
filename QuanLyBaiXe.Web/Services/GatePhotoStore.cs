using System.Text.RegularExpressions;

namespace QuanLyBaiXe.Web.Services;

public sealed class GatePhotoStore(IWebHostEnvironment environment)
{
    public const int MaxPhotoBytes = 10 * 1024 * 1024;

    private const string PhotoUrlPrefix = "/BaoVe/GiamSat/AnhXe/";
    private readonly string _directory = Path.Combine(environment.ContentRootPath, "App_Data", "GatePhotos");

    public async Task<string?> SaveAsync(Stream image, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        if (await image.ReadAtLeastAsync(header, header.Length, false, cancellationToken) != header.Length)
            return null;

        string? extension = DetectExtension(header);
        if (extension == null)
            return null;

        Directory.CreateDirectory(_directory);
        string name = $"{Guid.NewGuid():N}.{extension}";
        string path = Path.Combine(_directory, name);
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await output.WriteAsync(header, cancellationToken);
            var buffer = new byte[64 * 1024];
            int bytesRead;
            while ((bytesRead = await image.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (output.Length + bytesRead > MaxPhotoBytes)
                    throw new InvalidDataException("Ảnh vượt quá 10 MB.");
                await output.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            }
        }
        catch
        {
            File.Delete(path);
            throw;
        }

        return PhotoUrlPrefix + name;
    }

    public (string Path, string ContentType)? FindByUrl(string url) =>
        url.StartsWith(PhotoUrlPrefix, StringComparison.Ordinal) ? Find(url[PhotoUrlPrefix.Length..]) : null;

    public (string Path, string ContentType)? Find(string name)
    {
        if (!Regex.IsMatch(name, @"\A[0-9a-f]{32}\.(jpg|png|webp)\z", RegexOptions.CultureInvariant))
            return null;

        string path = Path.Combine(_directory, name);
        if (!File.Exists(path))
            return null;

        string extension = Path.GetExtension(name)[1..];
        return (path, extension == "jpg" ? "image/jpeg" : $"image/{extension}");
    }

    private static string? DetectExtension(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
            return "jpg";
        if (header.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "png";
        return header.StartsWith("RIFF"u8) && header[8..].StartsWith("WEBP"u8) ? "webp" : null;
    }
}
