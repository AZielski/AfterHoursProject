using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;
using Zaliczenie.ApiService.Data.Entities;
using Zaliczenie.ApiService.Repositories.Interfaces;

namespace Zaliczenie.ApiService.Repositories;

public class UserRepository(AppDbContext ctx) : RepositoryBase<User>(ctx), IUserRepository
{
    public async Task<User?> GetById(Guid id, CancellationToken cancellationToken)
    {
        return await Table.FindAsync([id], cancellationToken);
    }

    public async Task<List<User>> GetUsers(string? search, CancellationToken cancellationToken)
    {
        IQueryable<User> query = Table;

        if (!string.IsNullOrWhiteSpace(search))
        {
            // Escape LIKE metacharacters so a user cannot inject %/_ wildcards into the search.
            var pattern = $"%{Escape(search.Trim())}%";
            query = query.Where(u =>
                EF.Functions.ILike(u.DisplayName ?? "", pattern, @"\")
                || EF.Functions.ILike(u.Email ?? "", pattern, @"\")
            );
        }

        return await query.OrderBy(x => x.DisplayName).Take(500).ToListAsync(cancellationToken);
    }

    private static string Escape(string input) =>
        input.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
}
