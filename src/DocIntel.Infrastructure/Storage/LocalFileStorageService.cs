using DocIntel.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace DocIntel.Infrastructure.Storage;

public sealed class LocalFileStorageService(
    ILogger<LocalFileStorageService> logger) : IFileStorageService
{
    private readonly string _basePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DocIntel", "uploads");

    public async Task<string> SaveAsync(Stream fileStream, string fileName, CancellationToken ct = default)
    {
        Directory.CreateDirectory(_basePath);

        var safeName = $"{Guid.NewGuid():N}_{Path.GetFileName(fileName)}";
        var fullPath = Path.Combine(_basePath, safeName);

        await using var fileOut = File.Create(fullPath);
        fileStream.Position = 0;
        await fileStream.CopyToAsync(fileOut, ct);

        logger.LogInformation("Stored file at {Path} ({Bytes} bytes)", fullPath, fileOut.Length);
        return fullPath;
    }

    public Task<Stream> LoadAsync(string storagePath, CancellationToken ct = default)
    {
        if (!File.Exists(storagePath))
            throw new FileNotFoundException($"File not found: {storagePath}");

        Stream stream = File.OpenRead(storagePath);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
    {
        if (File.Exists(storagePath))
        {
            File.Delete(storagePath);
            logger.LogInformation("Deleted file {Path}", storagePath);
        }
        return Task.CompletedTask;
    }
}
