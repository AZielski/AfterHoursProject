using Zaliczenie.ApiService.Dto;

namespace Zaliczenie.ApiService.Storage.Interfaces;

public interface IMediaStorage
{
    Task<StoredMediaDto> SaveAsync(
        Stream content,
        string extension,
        CancellationToken cancellationToken
    );
    Task<Stream> OpenReadAsync(string storageUri, CancellationToken cancellationToken);
    Task DeleteAsync(string storageUri, CancellationToken cancellationToken);
}
