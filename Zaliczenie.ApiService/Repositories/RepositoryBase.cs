using Microsoft.EntityFrameworkCore;
using Zaliczenie.ApiService.Data;

namespace Zaliczenie.ApiService.Repositories;

public class RepositoryBase<T>(AppDbContext ctx)
    where T : class
{
    protected DbSet<T> Table => ctx.Set<T>();

    protected AppDbContext Context => ctx;

    protected async Task Add(T data, CancellationToken cancellationToken)
    {
        await Table.AddAsync(data, cancellationToken);
        await ctx.SaveChangesAsync(cancellationToken);
    }

    protected async Task Add(IEnumerable<T> data)
    {
        await Table.AddRangeAsync(data);
        await ctx.SaveChangesAsync();
    }
}
