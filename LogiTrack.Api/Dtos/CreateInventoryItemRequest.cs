using System.ComponentModel.DataAnnotations;

namespace LogiTrack.Api.Dtos;

public class CreateInventoryItemRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "ItemId must be greater than 0 when supplied.")]
    public int? ItemId { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative.")]
    public int Quantity { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Location { get; set; } = string.Empty;
}
