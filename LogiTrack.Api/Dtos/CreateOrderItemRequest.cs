using System.ComponentModel.DataAnnotations;

namespace LogiTrack.Api.Dtos;

public class CreateOrderItemRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "ItemId must be greater than 0.")]
    public int ItemId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Ordered quantity must be greater than 0.")]
    public int Quantity { get; set; }
}
