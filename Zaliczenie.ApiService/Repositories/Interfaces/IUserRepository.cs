using Zaliczenie.ApiService.Data.Entities;

namespace Zaliczenie.ApiService.Repositories.Interfaces;

public interface IUserRepository
{
    Task<User?> GetById(Guid id, CancellationToken cancellationToken);
    Task<List<User>> GetUsers(string? search, CancellationToken cancellationToken);
}
