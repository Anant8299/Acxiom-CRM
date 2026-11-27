using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Common;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string SalesExecutive = "SalesExecutive";
    public const string AdminOrManager = "Admin,Manager";
    public const string All = "Admin,Manager,SalesExecutive";
    public static readonly string[] AllRoles = { Admin, Manager, SalesExecutive };
}

public static class DateHelper
{
    /// <summary>Server local date used for every "today" rule.</summary>
    public static DateTime Today => DateTime.Today;
    public static DateTime Now => DateTime.Now;
}

public class ListQuery
{
    private int _page = 1;
    private int _pageSize = 10;
    public string? Search { get; set; }
    public int Page { get => _page; set => _page = value < 1 ? 1 : value; }
    public int PageSize { get => _pageSize; set => _pageSize = value < 1 ? 10 : (value > 50 ? 50 : value); }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; } = "asc";
    public bool Desc => string.Equals(SortDir, "desc", StringComparison.OrdinalIgnoreCase);
}

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public PagedResult<TOut> Map<TOut>(Func<T, TOut> map) => new()
    {
        Items = Items.Select(map).ToList(), Page = Page, PageSize = PageSize, TotalCount = TotalCount
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public PagerModel Pager => new(Page, PageSize, TotalCount, TotalPages);
}

public static class PagingExtensions
{
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, int page, int pageSize)
    {
        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<T> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public static PagedResult<T> ToPagedResult<T>(this IEnumerable<T> source, int page, int pageSize)
    {
        var list = source.ToList();
        return new PagedResult<T>
        {
            Items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            Page = page, PageSize = pageSize, TotalCount = list.Count
        };
    }
}

public record UserOption(string Id, string Name);

/// <summary>Pager info handed to the shared _Pagination partial.</summary>
public record PagerModel(int Page, int PageSize, int TotalCount, int TotalPages);
