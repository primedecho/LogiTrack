using System.Globalization;

namespace LogiTrack.Api.Models;

/// <summary>
/// Customer order. Inventory items are referenced through <see cref="OrderItem"/> records
/// so the same stock record can appear on more than one order.
/// </summary>
public class Order
{
    private int _orderId;
    private string _customerName = string.Empty;
    private DateTime _datePlaced;
    private string? _userId;
    private readonly List<OrderItem> _orderItems = [];

    public Order()
    {
    }

    public Order(int orderId, string customerName, DateTime datePlaced, string? userId = null)
    {
        OrderId = orderId;
        CustomerName = customerName;
        DatePlaced = datePlaced;
        UserId = userId;
    }

    public int OrderId
    {
        get => _orderId;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(OrderId), "OrderId must be greater than 0.");
            }

            _orderId = value;
        }
    }

    public string CustomerName
    {
        get => _customerName;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("CustomerName is required.", nameof(CustomerName));
            }

            _customerName = value.Trim();
        }
    }

    public DateTime DatePlaced
    {
        get => _datePlaced;
        set
        {
            if (value == default)
            {
                throw new ArgumentException("DatePlaced is required.", nameof(DatePlaced));
            }

            _datePlaced = value;
        }
    }

    /// <summary>
    /// Identity user that owns this order. Seeded sample orders may be unowned.
    /// </summary>
    public string? UserId
    {
        get => _userId;
        set => _userId = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// Relationship records that store ordered quantities.
    /// </summary>
    public IReadOnlyList<OrderItem> OrderItems => _orderItems;

    /// <summary>
    /// Inventory records referenced by this order. The same instance can be shared across orders.
    /// </summary>
    public IReadOnlyList<InventoryItem> Items =>
        _orderItems
            .Where(orderItem => orderItem.InventoryItem is not null)
            .Select(orderItem => orderItem.InventoryItem!)
            .ToList();

    public void AddItem(InventoryItem item)
    {
        AddItem(item, 1);
    }

    public void AddItem(InventoryItem item, int quantity)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Ordered quantity must be greater than 0.");
        }

        OrderItem? existing = _orderItems.FirstOrDefault(orderItem => orderItem.ItemId == item.ItemId);
        int requestedTotal = quantity + (existing?.Quantity ?? 0);

        if (requestedTotal > item.Quantity)
        {
            throw new InvalidOperationException(
                $"Cannot order {requestedTotal} of item {item.ItemId}. Available stock is {item.Quantity}.");
        }

        if (existing is not null)
        {
            existing.Quantity = requestedTotal;
            return;
        }

        _orderItems.Add(new OrderItem(this, item, quantity));
    }

    public void RemoveItem(int itemId)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), "ItemId must be greater than 0.");
        }

        OrderItem? existing = _orderItems.FirstOrDefault(orderItem => orderItem.ItemId == itemId);
        if (existing is null)
        {
            throw new InvalidOperationException($"Item {itemId} is not on order {OrderId}.");
        }

        _orderItems.Remove(existing);
    }

    public string GetOrderSummary()
    {
        return FormatSummary(OrderId, CustomerName, DatePlaced, OrderItems.Count);
    }

    public static string FormatSummary(int orderId, string customerName, DateTime datePlaced, int itemCount)
    {
        string placed = datePlaced.ToString("M/d/yyyy", CultureInfo.InvariantCulture);
        return $"Order #{orderId} for {customerName} | Items: {itemCount} | Placed: {placed}";
    }
}
