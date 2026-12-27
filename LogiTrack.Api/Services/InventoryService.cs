using LogiTrack.Api.Data;
using LogiTrack.Api.Dtos;
using LogiTrack.Api.Exceptions;
using LogiTrack.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LogiTrack.Api.Services;

/// <summary>
/// Persists inventory records through <see cref="LogiTrackContext"/>.
/// Each item is stored once and reused by orders.
/// </summary>
public class InventoryService
{
    private readonly LogiTrackContext _context;

    public InventoryService(LogiTrackContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<IReadOnlyCollection<InventoryItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _context.InventoryItems
            .OrderBy(item => item.ItemId)
            .ToListAsync(cancellationToken);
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
    }

    public async Task<string> DisplayInfoAsync(int itemId, CancellationToken cancellationToken = default)
    {
        InventoryItem item = await GetByIdAsync(itemId, cancellationToken);
        return item.DisplayInfo();
    }

    private async Task<int> NextItemIdAsync(CancellationToken cancellationToken)
    {
        int maxId = await _context.InventoryItems
            .Select(item => (int?)item.ItemId)
            .MaxAsync(cancellationToken) ?? 0;

        return maxId + 1;
    }
}
