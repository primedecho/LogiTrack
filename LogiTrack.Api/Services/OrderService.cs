using LogiTrack.Api.Data;
using LogiTrack.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LogiTrack.Api.Services;

/// <summary>
/// Creates orders and attaches catalog inventory items through persisted OrderItem records.
/// </summary>
public class OrderService
{
    private readonly LogiTrackContext _context;

    public OrderService(LogiTrackContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public IReadOnlyCollection<Order> GetAll()
    {
        return QueryOrders()
            .OrderBy(order => order.OrderId)
            .ToList();
    }

    public Order GetById(int orderId)
    {
        if (orderId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(orderId), "OrderId must be greater than 0.");
        }

        Order? order = QueryOrders().FirstOrDefault(existing => existing.OrderId == orderId);
        if (order is null)
        {
            throw new InvalidOperationException($"Order {orderId} was not found.");
        }

        return order;
    }

    public Order CreateOrder(int orderId, string customerName, DateTime datePlaced)
    {
        if (_context.Orders.Any(existing => existing.OrderId == orderId))
        {
            throw new InvalidOperationException($"Order {orderId} already exists.");
        }

        var order = new Order(orderId, customerName, datePlaced);
        _context.Orders.Add(order);
        _context.SaveChanges();
        return order;
    }

    public void AddItem(int orderId, int itemId, int quantity = 1)
    {
        Order order = GetById(orderId);
        InventoryItem item = GetInventoryItem(itemId);
        order.AddItem(item, quantity);
        _context.SaveChanges();
    }

    public void RemoveItem(int orderId, int itemId)
    {
        Order order = GetById(orderId);
        OrderItem? orderItem = order.OrderItems.FirstOrDefault(existing => existing.ItemId == itemId);
        order.RemoveItem(itemId);

        if (orderItem is not null)
        {
            _context.OrderItems.Remove(orderItem);
        }

        _context.SaveChanges();
    }

    public string GetOrderSummary(int orderId)
    {
        return GetById(orderId).GetOrderSummary();
    }

    private IQueryable<Order> QueryOrders()
    {
        return _context.Orders
            .Include(order => order.OrderItems)
            .ThenInclude(orderItem => orderItem.InventoryItem);
    }

    private InventoryItem GetInventoryItem(int itemId)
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
}
