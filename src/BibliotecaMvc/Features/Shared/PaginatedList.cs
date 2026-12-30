namespace BibliotecaMvc.Features.Shared;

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
}
