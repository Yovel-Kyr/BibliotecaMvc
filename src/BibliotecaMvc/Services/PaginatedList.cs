using Microsoft.EntityFrameworkCore;

namespace BibliotecaMvc.Services;

public class PaginatedList<T>
{
    public IReadOnlyList<T> Items { get; }
    public int TotalCount { get; }
    public int PageIndex { get; }
    public int TotalPages { get; }
    public bool HasPrevious => PageIndex > 1;
    public bool HasNext => PageIndex < TotalPages;

    public PaginatedList(IReadOnlyList<T> items, int totalCount, int pageIndex, int totalPages)
        => (Items, TotalCount, PageIndex, TotalPages) = (items, totalCount, pageIndex, totalPages);

    public static async Task<PaginatedList<T>> CreateAsync(IQueryable<T> source, int page, int pageSize)
    {
        pageSize = Math.Clamp(pageSize, 1, 50);
        var count = await source.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var items = await source.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PaginatedList<T>(items, count, page, totalPages);
    }
}
