using LogiTrack.Api.Configuration;
using LogiTrack.Api.Data;
using LogiTrack.Api.Dtos;
using LogiTrack.Api.Exceptions;
using LogiTrack.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace LogiTrack.Api.Services;

/// <summary>
/// Persists inventory records through <see cref="LogiTrackContext"/>.
/// Each item is stored once and reused by orders.
/// </summary>
public class InventoryService
{
    private readonly LogiTrackContext _context;
    private readonly IMemoryCache? _cache;
    private readonly InventoryCacheOptions _cacheOptions;
    private readonly ILogger<InventoryService>? _logger;

    public InventoryService(LogiTrackContext context)
        : this(context, cache: null, new InventoryCacheOptions(), logger: null)
    {
    }

    public InventoryService(
        LogiTrackContext context,
        IMemoryCache cache,
        IOptions<InventoryCacheOptions> cacheOptions,
        ILogger<InventoryService> logger)
        : this(context, cache, cacheOptions.Value, logger)
    {
    }

    private InventoryService(
        LogiTrackContext context,
        IMemoryCache? cache,
        InventoryCacheOptions cacheOptions,
        ILogger<InventoryService>? logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(cacheOptions);
        _context = context;
        _cache = cache;
        _cacheOptions = cacheOptions;
        _logger = logger;
    }

    public async Task<IReadOnlyCollection<InventoryItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await QueryInventoryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<InventoryItemResponse>> GetAllResponsesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_cache is not null
            && _cache.TryGetValue(InventoryCacheOptions.CacheKey, out IReadOnlyList<InventoryItemResponse>? cached)
            && cached is not null)
        {
            _logger?.LogInformation("Inventory cache hit.");
            return cached;
        }

        _logger?.LogInformation("Inventory cache miss.");
        List<InventoryItemResponse> responses = await QueryInventoryResponsesAsync(cancellationToken);

        if (_cache is not null)
        {
            var entryOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Math.Max(1, _cacheOptions.DurationSeconds))
            };
            _cache.Set(InventoryCacheOptions.CacheKey, (IReadOnlyList<InventoryItemResponse>)responses, entryOptions);
        }

        return responses;
    }

    public async Task<InventoryItem> GetByIdAsync(int itemId, CancellationToken cancellationToken = default)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), "ItemId must be greater than 0.");
        }

        InventoryItem? item = await _context.InventoryItems.FindAsync([itemId], cancellationToken);
        if (item is null)
        {
            throw new NotFoundException($"Inventory item {itemId} was not found.");
        }

        return item;
    }

    public async Task<InventoryItem> AddItemAsync(InventoryItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (await _context.InventoryItems.AnyAsync(existing => existing.ItemId == item.ItemId, cancellationToken))
        {
            throw new ConflictException($"Inventory item {item.ItemId} already exists.");
        }

        _context.InventoryItems.Add(item);
        await _context.SaveChangesAsync(cancellationToken);
        InvalidateCache();
        return item;
    }

    public async Task<InventoryItem> CreateItemAsync(
        int itemId,
        string name,
        int quantity,
        string location,
        CancellationToken cancellationToken = default)
    {
        return await AddItemAsync(new InventoryItem(itemId, name, quantity, location), cancellationToken);
    }

    public async Task<InventoryItem> CreateItemAsync(
        CreateInventoryItemRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        int itemId = request.ItemId ?? await NextItemIdAsync(cancellationToken);
        return await CreateItemAsync(itemId, request.Name, request.Quantity, request.Location, cancellationToken);
    }

    public async Task<InventoryItem> UpdateItemAsync(
        int itemId,
        string name,
        int quantity,
        string location,
        CancellationToken cancellationToken = default)
    {
        InventoryItem item = await GetByIdAsync(itemId, cancellationToken);
        item.Name = name;
        item.Quantity = quantity;
        item.Location = location;
        await _context.SaveChangesAsync(cancellationToken);
        InvalidateCache();
        return item;
    }

    public async Task DeleteItemAsync(int itemId, CancellationToken cancellationToken = default)
    {
        InventoryItem item = await GetByIdAsync(itemId, cancellationToken);

        bool isReferenced = await _context.OrderItems.AnyAsync(
            orderItem => orderItem.ItemId == itemId,
            cancellationToken);

        if (isReferenced)
        {
            throw new ConflictException(
                $"Inventory item {itemId} cannot be deleted because existing orders still reference it.");
        }

        _context.InventoryItems.Remove(item);
        await _context.SaveChangesAsync(cancellationToken);
        InvalidateCache();
    }

    public async Task<string> DisplayInfoAsync(int itemId, CancellationToken cancellationToken = default)
    {
        InventoryItem item = await GetByIdAsync(itemId, cancellationToken);
        return item.DisplayInfo();
    }

    public void InvalidateCache()
    {
        if (_cache is null)
        {
            return;
        }

        _cache.Remove(InventoryCacheOptions.CacheKey);
        _logger?.LogInformation("Inventory cache invalidated.");
    }

    private async Task<IReadOnlyCollection<InventoryItem>> QueryInventoryAsync(CancellationToken cancellationToken)
    {
        _logger?.LogInformation("Inventory database query executed.");
        return await _context.InventoryItems
            .AsNoTracking()
            .OrderBy(item => item.ItemId)
            .ToListAsync(cancellationToken);
    }

    private async Task<List<InventoryItemResponse>> QueryInventoryResponsesAsync(CancellationToken cancellationToken)
    {
        _logger?.LogInformation("Inventory database query executed.");
        var items = await _context.InventoryItems
            .AsNoTracking()
            .OrderBy(item => item.ItemId)
            .Select(item => new
            {
                item.ItemId,
                item.Name,
                item.Quantity,
                item.Location
            })
            .ToListAsync(cancellationToken);

        return items
            .Select(item => new InventoryItemResponse
            {
                ItemId = item.ItemId,
                Name = item.Name,
                Quantity = item.Quantity,
                Location = item.Location,
                DisplayInfo = InventoryItem.FormatDisplayInfo(item.Name, item.Quantity, item.Location)
            })
            .ToList();
    }

    private async Task<int> NextItemIdAsync(CancellationToken cancellationToken)
    {
        int maxId = await _context.InventoryItems
            .Select(item => (int?)item.ItemId)
            .MaxAsync(cancellationToken) ?? 0;

        return maxId + 1;
    }
}
