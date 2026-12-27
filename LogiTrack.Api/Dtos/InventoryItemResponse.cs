namespace LogiTrack.Api.Dtos;

public class InventoryItemResponse
{
    public int ItemId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public string Location { get; set; } = string.Empty;

    public string DisplayInfo { get; set; } = string.Empty;
}
