namespace FixFlow.Application.Common;

public static class CacheKeys
{
    public const string CategoriesActive = "categories:active";
    public const string CategoriesAll = "categories:all";
    public const string DashboardStatsPrefix = "dashboard:stats:";

    public static string DashboardStats(string scope) => $"{DashboardStatsPrefix}{scope}";

    public static readonly TimeSpan CategoryTtl = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan DashboardStatsTtl = TimeSpan.FromMinutes(2);
}
