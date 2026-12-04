namespace Hookd.Application.DTOs.Responses;

public class PagedResponse<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }

    public int TotalPages => (int)((TotalCount + (long)PageSize - 1) / PageSize);
}
