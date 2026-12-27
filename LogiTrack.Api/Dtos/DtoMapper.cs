using LogiTrack.Api.Models;

namespace LogiTrack.Api.Dtos;

public static class DtoMapper
{
    public static InventoryItemResponse ToResponse(InventoryItem item)
    {
        return new InventoryItemResponse
        {
            ItemId = item.ItemId,
            Name = item.Name,
            Quantity = item.Quantity,
            Location = item.Location,
            DisplayInfo = item.DisplayInfo()
        };
    }

    public static OrderResponse ToResponse(Order order)
    {
        return new OrderResponse
        {
            OrderId = order.OrderId,
            CustomerName = order.CustomerName,
            DatePlaced = order.DatePlaced,
            Summary = order.GetOrderSummary(),
            Items = order.OrderItems
                .OrderBy(orderItem => orderItem.ItemId)
                .Select(ToResponse)
                .ToList()
        };
    }

    public static OrderItemResponse ToResponse(OrderItem orderItem)
    {
        InventoryItem? item = orderItem.InventoryItem;
        return new OrderItemResponse
        {
            ItemId = orderItem.ItemId,
            Name = item?.Name ?? string.Empty,
            OrderedQuantity = orderItem.Quantity,
            AvailableQuantity = item?.Quantity ?? 0,
            Location = item?.Location ?? string.Empty
        };
    }
}
