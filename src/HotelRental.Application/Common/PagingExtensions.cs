using HotelRental.Contracts.Common;
using Microsoft.EntityFrameworkCore;

namespace HotelRental.Application.Common;

public static class PagingExtensions
{
    public const int MaxPageSize = 200;

    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> source, PageQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var total = await source.CountAsync(cancellationToken);
        var items = await source.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<T>(items, page, pageSize, total);
    }

    public static IOrderedQueryable<T> OrderByKey<T, TKey>(
        this IQueryable<T> source, System.Linq.Expressions.Expression<Func<T, TKey>> key, bool descending) =>
        descending ? source.OrderByDescending(key) : source.OrderBy(key);
}
