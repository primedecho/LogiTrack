namespace LogiTrack.Api.Configuration;

public class InventoryCacheOptions
{
    public const string SectionName = "InventoryCache";

    public const string CacheKey = "inventory:all";

    public int DurationSeconds { get; set; } = 30;
}
