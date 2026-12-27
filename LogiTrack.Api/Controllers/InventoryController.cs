using LogiTrack.Api.Dtos;
using LogiTrack.Api.Models;
using LogiTrack.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace LogiTrack.Api.Controllers;

[ApiController]
[Route("api/inventory")]
public class InventoryController : ControllerBase
{
    private readonly InventoryService _inventoryService;

    public InventoryController(InventoryService inventoryService)
    {
        _inventoryService = inventoryService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<InventoryItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<InventoryItemResponse>>> GetAll(CancellationToken cancellationToken)
    {
        IReadOnlyCollection<InventoryItem> items = await _inventoryService.GetAllAsync(cancellationToken);
        return Ok(items.Select(DtoMapper.ToResponse));
    }

    [HttpPost]
    [ProducesResponseType(typeof(InventoryItemResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InventoryItemResponse>> Create(
        [FromBody] CreateInventoryItemRequest request,
        CancellationToken cancellationToken)
    {
        InventoryItem item = await _inventoryService.CreateItemAsync(request, cancellationToken);
        InventoryItemResponse response = DtoMapper.ToResponse(item);
        return Created($"/api/inventory/{item.ItemId}", response);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _inventoryService.DeleteItemAsync(id, cancellationToken);
        return NoContent();
    }
}
