namespace NovaMart.SharedKernel;

// GENERIC TYPE: one paging wrapper for products, orders, users...
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    // TYPE CASTING: cast int to double BEFORE dividing, otherwise 11 / 5 = 2 instead of 2.2.
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
