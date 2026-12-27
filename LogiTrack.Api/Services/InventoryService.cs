using LogiTrack.Api.Models;

namespace LogiTrack.Api.Services;

/// <summary>
/// In-memory inventory catalog. Each item is stored once and reused by orders.
/// </summary>
public class InventoryService
{
    private readonly Dictionary<int, InventoryItem> _items = [];

    public IReadOnlyCollection<InventoryItem> GetAll()
    {
        return _items.Values.ToList();
    }

    public InventoryItem GetById(int itemId)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), "ItemId must be greater than 0.");
        }

        if (!_items.TryGetValue(itemId, out InventoryItem? item))
        {
            throw new InvalidOperationException($"Inventory item {itemId} was not found.");
        }

        return item;
    }

    public InventoryItem AddItem(InventoryItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (_items.ContainsKey(item.ItemId))
        {
            throw new InvalidOperationException($"Inventory item {item.ItemId} already exists.");
        }

        _items[item.ItemId] = item;
        return item;
    }

    public InventoryItem CreateItem(int itemId, string name, int quantity, string location)
    {
        return AddItem(new InventoryItem(itemId, name, quantity, location));
    }

    public string DisplayInfo(int itemId)
    {
        return GetById(itemId).DisplayInfo();
    }
}
