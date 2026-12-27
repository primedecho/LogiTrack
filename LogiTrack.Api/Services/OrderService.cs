using System.Globalization;
using LogiTrack.Api.Data;
using LogiTrack.Api.Dtos;
using LogiTrack.Api.Exceptions;
using LogiTrack.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LogiTrack.Api.Services;

/// <summary>
/// Creates orders and attaches catalog inventory items through persisted OrderItem records.
/// Orders record requested inventory and do not reserve or deduct available stock.
/// </summary>
public class OrderService
{
    private readonly LogiTrackContext _context;

    public OrderService(LogiTrackContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<IReadOnlyCollection<Order>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await QueryOrders()
            .AsNoTracking()
            .OrderBy(order => order.OrderId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OrderResponse>> GetAccessibleOrdersAsync(
        string userId,
        bool isManager,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Order> query = _context.Orders.AsNoTracking();
        if (!isManager)
        {
            query = query.Where(order => order.UserId == userId);
        }

        return await ProjectOrders(query.OrderBy(order => order.OrderId), cancellationToken);
    }

    public async Task<Order> GetByIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        if (orderId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(orderId), "OrderId must be greater than 0.");
        }

        Order? order = await QueryOrders()
            .FirstOrDefaultAsync(existing => existing.OrderId == orderId, cancellationToken);

        if (order is null)
        {
            throw new NotFoundException($"Order {orderId} was not found.");
        }

        return order;
    }

    public async Task<OrderResponse> GetAccessibleOrderAsync(
        int orderId,
        string userId,
        bool isManager,
        CancellationToken cancellationToken = default)
    {
        if (orderId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(orderId), "OrderId must be greater than 0.");
        }

        var order = await _context.Orders
            .AsNoTracking()
            .Where(existing => existing.OrderId == orderId)
            .Select(existing => new
            {
                existing.OrderId,
                existing.CustomerName,
                existing.DatePlaced,
                existing.UserId,
                Items = existing.OrderItems
                    .OrderBy(orderItem => orderItem.ItemId)
                    .Select(orderItem => new OrderItemResponse
                    {
                        ItemId = orderItem.ItemId,
                        Name = orderItem.InventoryItem!.Name,
                        OrderedQuantity = orderItem.Quantity,
                        AvailableQuantity = orderItem.InventoryItem.Quantity,
                        Location = orderItem.InventoryItem.Location
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            throw new NotFoundException($"Order {orderId} was not found.");
        }

        EnsureCanAccess(order.UserId, userId, isManager);
        return ToResponse(order.OrderId, order.CustomerName, order.DatePlaced, order.Items);
    }

    public async Task<Order> CreateOrderAsync(
        int orderId,
        string customerName,
        DateTime datePlaced,
        CancellationToken cancellationToken = default)
    {
        if (await _context.Orders.AnyAsync(existing => existing.OrderId == orderId, cancellationToken))
        {
            throw new ConflictException($"Order {orderId} already exists.");
        }

        var order = new Order(orderId, customerName, datePlaced);
        _context.Orders.Add(order);
        await _context.SaveChangesAsync(cancellationToken);
        return order;
    }

    public async Task<OrderResponse> CreateOrderAsync(
        CreateOrderRequest request,
        string userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Items);

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("An authenticated user is required to create an order.", nameof(userId));
        }

        if (request.Items.Count == 0)
        {
            throw new ArgumentException("An order must contain at least one inventory item.", nameof(request));
        }

        if (request.Items.Select(item => item.ItemId).Distinct().Count() != request.Items.Count)
        {
            throw new ArgumentException("An order cannot contain the same inventory item more than once.", nameof(request));
        }

        int orderId = request.OrderId ?? await NextOrderIdAsync(cancellationToken);
        if (await _context.Orders.AnyAsync(existing => existing.OrderId == orderId, cancellationToken))
        {
            throw new ConflictException($"Order {orderId} already exists.");
        }

        DateTime datePlaced = request.DatePlaced ?? DateTime.UtcNow;
        var order = new Order(orderId, request.CustomerName, datePlaced, userId);
        Dictionary<int, InventoryItem> inventoryItems = await LoadInventoryItemsAsync(
            request.Items.Select(item => item.ItemId),
            cancellationToken);

        foreach (CreateOrderItemRequest line in request.Items)
        {
            if (!inventoryItems.TryGetValue(line.ItemId, out InventoryItem? item))
            {
                throw new NotFoundException($"Inventory item {line.ItemId} was not found.");
            }

            order.AddItem(item, line.Quantity);
        }

        _context.Orders.Add(order);
        await _context.SaveChangesAsync(cancellationToken);
        return DtoMapper.ToResponse(order);
    }

    public async Task AddItemAsync(
        int orderId,
        int itemId,
        int quantity = 1,
        CancellationToken cancellationToken = default)
    {
        Order order = await GetByIdAsync(orderId, cancellationToken);
        InventoryItem item = await GetInventoryItemAsync(itemId, cancellationToken);
        order.AddItem(item, quantity);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveItemAsync(int orderId, int itemId, CancellationToken cancellationToken = default)
    {
        Order order = await GetByIdAsync(orderId, cancellationToken);
        OrderItem? orderItem = order.OrderItems.FirstOrDefault(existing => existing.ItemId == itemId);
        order.RemoveItem(itemId);

        if (orderItem is not null)
        {
            _context.OrderItems.Remove(orderItem);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        Order order = await GetTrackedOrderAsync(orderId, cancellationToken);
        _context.Orders.Remove(order);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAccessibleOrderAsync(
        int orderId,
        string userId,
        bool isManager,
        CancellationToken cancellationToken = default)
    {
        Order order = await GetTrackedOrderAsync(orderId, cancellationToken);
        EnsureCanAccess(order.UserId, userId, isManager);
        _context.Orders.Remove(order);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> GetOrderSummaryAsync(int orderId, CancellationToken cancellationToken = default)
    {
        Order order = await GetByIdAsync(orderId, cancellationToken);
        return order.GetOrderSummary();
    }

    private static void EnsureCanAccess(string? orderUserId, string userId, bool isManager)
    {
        if (isManager)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(orderUserId) ||
            !string.Equals(orderUserId, userId, StringComparison.Ordinal))
        {
            throw new ForbiddenException("You do not have access to this order.");
        }
    }

    private IQueryable<Order> QueryOrders()
    {
        return _context.Orders
            .Include(order => order.OrderItems)
            .ThenInclude(orderItem => orderItem.InventoryItem);
    }

    private async Task<IReadOnlyList<OrderResponse>> ProjectOrders(
        IQueryable<Order> query,
        CancellationToken cancellationToken)
    {
        var orders = await query
            .Select(order => new
            {
                order.OrderId,
                order.CustomerName,
                order.DatePlaced,
                Items = order.OrderItems
                    .OrderBy(orderItem => orderItem.ItemId)
                    .Select(orderItem => new OrderItemResponse
                    {
                        ItemId = orderItem.ItemId,
                        Name = orderItem.InventoryItem!.Name,
                        OrderedQuantity = orderItem.Quantity,
                        AvailableQuantity = orderItem.InventoryItem.Quantity,
                        Location = orderItem.InventoryItem.Location
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return orders
            .Select(order => ToResponse(order.OrderId, order.CustomerName, order.DatePlaced, order.Items))
            .ToList();
    }

    private static OrderResponse ToResponse(
        int orderId,
        string customerName,
        DateTime datePlaced,
        List<OrderItemResponse> items)
    {
        string placed = datePlaced.ToString("M/d/yyyy", CultureInfo.InvariantCulture);
        return new OrderResponse
        {
            OrderId = orderId,
            CustomerName = customerName,
            DatePlaced = datePlaced,
            Summary = $"Order #{orderId} for {customerName} | Items: {items.Count} | Placed: {placed}",
            Items = items
        };
    }

    private async Task<Order> GetTrackedOrderAsync(int orderId, CancellationToken cancellationToken)
    {
        if (orderId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(orderId), "OrderId must be greater than 0.");
        }

        Order? order = await _context.Orders
            .FirstOrDefaultAsync(existing => existing.OrderId == orderId, cancellationToken);

        if (order is null)
        {
            throw new NotFoundException($"Order {orderId} was not found.");
        }

        return order;
    }

    private async Task<Dictionary<int, InventoryItem>> LoadInventoryItemsAsync(
        IEnumerable<int> itemIds,
        CancellationToken cancellationToken)
    {
        List<int> ids = itemIds.Distinct().ToList();
        if (ids.Any(itemId => itemId <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(itemIds), "ItemId must be greater than 0.");
        }

        return await _context.InventoryItems
            .Where(item => ids.Contains(item.ItemId))
            .ToDictionaryAsync(item => item.ItemId, cancellationToken);
    }

    private async Task<InventoryItem> GetInventoryItemAsync(int itemId, CancellationToken cancellationToken)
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

    private async Task<int> NextOrderIdAsync(CancellationToken cancellationToken)
    {
        int maxId = await _context.Orders
            .Select(order => (int?)order.OrderId)
            .MaxAsync(cancellationToken) ?? 0;

        return maxId + 1;
    }
}
