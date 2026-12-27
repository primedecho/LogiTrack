using LogiTrack.Api.Models;

namespace LogiTrack.Api.Services;

/// <summary>
/// Creates orders and attaches catalog inventory items through OrderItem records.
/// </summary>
public class OrderService
{
    private readonly InventoryService _inventoryService;
    private readonly Dictionary<int, Order> _orders = [];

    public OrderService(InventoryService inventoryService)
    {
        ArgumentNullException.ThrowIfNull(inventoryService);
        _inventoryService = inventoryService;
    }

    public IReadOnlyCollection<Order> GetAll()
    {
        return _orders.Values.ToList();
    }

    public Order GetById(int orderId)
    {
        if (orderId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(orderId), "OrderId must be greater than 0.");
        }

        if (!_orders.TryGetValue(orderId, out Order? order))
        {
            throw new InvalidOperationException($"Order {orderId} was not found.");
        }

        return order;
    }

    public Order CreateOrder(int orderId, string customerName, DateTime datePlaced)
    {
        if (_orders.ContainsKey(orderId))
        {
            throw new InvalidOperationException($"Order {orderId} already exists.");
        }

        var order = new Order(orderId, customerName, datePlaced);
        _orders[order.OrderId] = order;
        return order;
    }

    public void AddItem(int orderId, int itemId, int quantity = 1)
    {
        Order order = GetById(orderId);
        InventoryItem item = _inventoryService.GetById(itemId);
        order.AddItem(item, quantity);
    }

    public void RemoveItem(int orderId, int itemId)
    {
        GetById(orderId).RemoveItem(itemId);
    }

    public string GetOrderSummary(int orderId)
    {
        return GetById(orderId).GetOrderSummary();
    }
}
