using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Zaliczenie.Mobile.Storage.Interfaces;

namespace Zaliczenie.ApiService.Storage;

public class LocalMediaStorage(IConfiguration configuration, IHostEnvironment environment)
    : IMediaStorage
{
    private const string UriPrefix = "local://";

    private string Root =>
        Path.GetFullPath(
            configuration["MediaStorage:RootPath"]
                ?? Path.Combine(environment.ContentRootPath, "App_Data", "media")
        );

    public async Task<StoredMediaDto> SaveAsync(
        Stream content,
        string extension,
        CancellationToken cancellationToken
    )
    {
        var now = DateTime.UtcNow;
        var relativePath = Path.Combine(
            now.ToString("yyyy"),
            now.ToString("MM"),
            now.ToString("dd"),
            $"{Guid.NewGuid():N}{extension}"
        );
        var fullPath = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long total = 0;

        await using (var target = File.Create(fullPath))
        {
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                sha256.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                total += read;
            }
        }

        return new StoredMediaDto(
            UriPrefix + relativePath.Replace('\\', '/'),
            total,
            Convert.ToHexStringLower(sha256.GetHashAndReset())
        );
    }

    public Task<Stream> OpenReadAsync(string storageUri, CancellationToken cancellationToken)
    {
        return Task.FromResult<Stream>(File.OpenRead(ToFullPath(storageUri)));
    }

    public Task DeleteAsync(string storageUri, CancellationToken cancellationToken)
    {
        var path = ToFullPath(storageUri);

        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string ToFullPath(string storageUri)
    {
        if (!storageUri.StartsWith(UriPrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Nieobsługiwany adres pliku: {storageUri}");
        }

        var fullPath = Path.GetFullPath(Path.Combine(Root, storageUri[UriPrefix.Length..]));

        if (!fullPath.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Ścieżka poza katalogiem magazynu.");
        }

        return fullPath;
    }
}
