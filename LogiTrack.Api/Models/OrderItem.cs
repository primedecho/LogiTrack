namespace LogiTrack.Api.Models;

/// <summary>
/// Join entity between an order and an inventory item.
/// Quantity is the amount ordered, which is independent of available stock.
/// </summary>
public class OrderItem
{
    private int _quantity;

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

    public int OrderId { get; }

    public int ItemId { get; }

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

    public Order Order { get; }

    public InventoryItem InventoryItem { get; }
}
