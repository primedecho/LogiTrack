using LogiTrack.Api.Data;
using LogiTrack.Api.Dtos;
using LogiTrack.Api.Exceptions;
using LogiTrack.Api.Models;
using LogiTrack.Api.Services;

namespace LogiTrack.Tests;

public class InventoryAndOrderServiceTests
{
    [Test]
    public async Task Services_ShareOneInventoryRecordAcrossOrders()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);
        var orderService = new OrderService(context);

        await inventoryService.CreateItemAsync(1, "Pallet Jack", 12, "Warehouse A");
        await inventoryService.CreateItemAsync(2, "Forklift", 4, "Warehouse B");

        await orderService.CreateOrderAsync(1001, "Samir", new DateTime(2025, 4, 5));
        await orderService.CreateOrderAsync(1002, "Alex", new DateTime(2025, 4, 6));
        await orderService.AddItemAsync(1001, 1, 2);
        await orderService.AddItemAsync(1001, 2, 1);
        await orderService.AddItemAsync(1002, 1, 3);

        Order samirOrder = await orderService.GetByIdAsync(1001);
        Order alexOrder = await orderService.GetByIdAsync(1002);

        Assert.That(await inventoryService.DisplayInfoAsync(1), Is.EqualTo("Item: Pallet Jack | Quantity: 12 | Location: Warehouse A"));
        Assert.That(await orderService.GetOrderSummaryAsync(1001), Is.EqualTo("Order #1001 for Samir | Items: 2 | Placed: 4/5/2025"));
        Assert.That(samirOrder.Items[0].ItemId, Is.EqualTo(1));
        Assert.That(alexOrder.Items[0].ItemId, Is.EqualTo(1));
        Assert.That(samirOrder.OrderItems.First(item => item.ItemId == 1).Quantity, Is.EqualTo(2));
        Assert.That(alexOrder.OrderItems.First(item => item.ItemId == 1).Quantity, Is.EqualTo(3));
        Assert.That((await inventoryService.GetByIdAsync(1)).Quantity, Is.EqualTo(12));
        Assert.That(context.InventoryItems.Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task InventoryService_RejectsDuplicateItemIds()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);
        await inventoryService.CreateItemAsync(1, "Pallet Jack", 12, "Warehouse A");

        Assert.ThrowsAsync<ConflictException>(() =>
            inventoryService.CreateItemAsync(1, "Pallet Jack Copy", 4, "Warehouse B"));
    }

    [Test]
    public async Task InventoryService_RejectsNullItem()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);

        Assert.ThrowsAsync<ArgumentNullException>(() => inventoryService.AddItemAsync(null!));
    }

    [Test]
    public void InventoryService_RejectsNullContext()
    {
        Assert.Throws<ArgumentNullException>(() => new InventoryService(null!));
    }

    [Test]
    public async Task OrderService_RejectsUnknownInventoryItem()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var orderService = new OrderService(context);
        await orderService.CreateOrderAsync(1001, "Samir", new DateTime(2025, 4, 5));

        Assert.ThrowsAsync<NotFoundException>(() => orderService.AddItemAsync(1001, 99, 1));
    }

    [Test]
    public void OrderService_RejectsNullContext()
    {
        Assert.Throws<ArgumentNullException>(() => new OrderService(null!));
    }

    [Test]
    public async Task OrderService_RemoveItem_UpdatesTheOrderSummary()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);
        var orderService = new OrderService(context);
        await inventoryService.CreateItemAsync(1, "Pallet Jack", 12, "Warehouse A");
        await inventoryService.CreateItemAsync(2, "Forklift", 4, "Warehouse B");
        await orderService.CreateOrderAsync(1001, "Samir", new DateTime(2025, 4, 5));
        await orderService.AddItemAsync(1001, 1);
        await orderService.AddItemAsync(1001, 2);

        await orderService.RemoveItemAsync(1001, 2);

        Assert.That(await orderService.GetOrderSummaryAsync(1001), Is.EqualTo("Order #1001 for Samir | Items: 1 | Placed: 4/5/2025"));
        Assert.That(context.OrderItems.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task OrderService_CreateOrderRequest_RejectsMissingInventoryItem()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var orderService = new OrderService(context);

        Assert.ThrowsAsync<NotFoundException>(() => orderService.CreateOrderAsync(
            new CreateOrderRequest
            {
                CustomerName = "Samir",
                Items = [new CreateOrderItemRequest { ItemId = 99, Quantity = 1 }]
            },
            "user-1"));
    }

    [Test]
    public async Task OrderService_AddItem_RejectsInvalidQuantity()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);
        var orderService = new OrderService(context);
        await inventoryService.CreateItemAsync(1, "Pallet Jack", 12, "Warehouse A");
        await orderService.CreateOrderAsync(1001, "Samir", new DateTime(2025, 4, 5));

        Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => orderService.AddItemAsync(1001, 1, 0));
    }
}
