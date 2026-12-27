using System.ComponentModel.DataAnnotations;

namespace LogiTrack.Api.Dtos;

public class CreateOrderRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "OrderId must be greater than 0 when supplied.")]
    public int? OrderId { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string CustomerName { get; set; } = string.Empty;

    public DateTime? DatePlaced { get; set; }

    [Required]
    [MinLength(1, ErrorMessage = "An order must contain at least one inventory item.")]
    public List<CreateOrderItemRequest> Items { get; set; } = [];
}
