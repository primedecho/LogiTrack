using LogiTrack.Api.Data;
using LogiTrack.Api.Models;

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

    public IReadOnlyCollection<InventoryItem> GetAll()
    {
        return _context.InventoryItems
            .OrderBy(item => item.ItemId)
            .ToList();
    }

    public InventoryItem GetById(int itemId)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), "ItemId must be greater than 0.");
        }

        InventoryItem? item = _context.InventoryItems.Find(itemId);
        if (item is null)
        {
            throw new InvalidOperationException($"Inventory item {itemId} was not found.");
        }

        return item;
    }

    public InventoryItem AddItem(InventoryItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (_context.InventoryItems.Any(existing => existing.ItemId == item.ItemId))
        {
            throw new InvalidOperationException($"Inventory item {item.ItemId} already exists.");
        }

        _context.InventoryItems.Add(item);
        _context.SaveChanges();
        return item;
    }

    public InventoryItem CreateItem(int itemId, string name, int quantity, string location)
    {
        return AddItem(new InventoryItem(itemId, name, quantity, location));
    }

    public InventoryItem UpdateItem(int itemId, string name, int quantity, string location)
    {
        InventoryItem item = GetById(itemId);
        item.Name = name;
        item.Quantity = quantity;
        item.Location = location;
        _context.SaveChanges();
        return item;
    }

    public string DisplayInfo(int itemId)
    {
        return GetById(itemId).DisplayInfo();
    }
}
