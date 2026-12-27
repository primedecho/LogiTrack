namespace LogiTrack.Api.Dtos;

public class OrderItemResponse
{
    public int ItemId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int OrderedQuantity { get; set; }

    public int AvailableQuantity { get; set; }

    public string Location { get; set; } = string.Empty;
}
