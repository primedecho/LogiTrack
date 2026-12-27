namespace LogiTrack.Api.Dtos;

public class OrderResponse
{
    public int OrderId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public DateTime DatePlaced { get; set; }

    public string Summary { get; set; } = string.Empty;

    public List<OrderItemResponse> Items { get; set; } = [];
}
