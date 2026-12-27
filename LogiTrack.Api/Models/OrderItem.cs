namespace LogiTrack.Api.Models;

/// <summary>
/// Join entity between an order and an inventory item.
/// Quantity is the amount ordered, which is independent of available stock.
/// </summary>
public class OrderItem
{
    private int _orderId;
    private int _itemId;
    private int _quantity;

    public OrderItem()
    {
    }

    public OrderItem(Order order, InventoryItem inventoryItem, int quantity)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(inventoryItem);

        Order = order;
        InventoryItem = inventoryItem;
        OrderId = order.OrderId;
        ItemId = inventoryItem.ItemId;
        Quantity = quantity;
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

    public int ItemId
    {
        get => _itemId;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ItemId), "ItemId must be greater than 0.");
            }

            _itemId = value;
        }
    }

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Quantity), "Ordered quantity must be greater than 0.");
            }

            _quantity = value;
        }
    }

    public Order? Order { get; set; }

    public InventoryItem? InventoryItem { get; set; }
}
