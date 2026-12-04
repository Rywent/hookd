namespace Hookd.Application.DTOs.Requests;

public class PaginationRequest
{
    public const int MaxPageSize = 100;

    /// <summary>
    /// Page numbers start at one.
    /// </summary>
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
