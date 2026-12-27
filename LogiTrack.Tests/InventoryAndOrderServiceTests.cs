using LogiTrack.Api.Data;
using LogiTrack.Api.Models;
using LogiTrack.Api.Services;

namespace LogiTrack.Tests;

public class InventoryAndOrderServiceTests
{
    [Test]
    public void Services_ShareOneInventoryRecordAcrossOrders()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);
        var orderService = new OrderService(context);

        inventoryService.CreateItem(1, "Pallet Jack", 12, "Warehouse A");
        inventoryService.CreateItem(2, "Forklift", 4, "Warehouse B");

        orderService.CreateOrder(1001, "Samir", new DateTime(2025, 4, 5));
        orderService.CreateOrder(1002, "Alex", new DateTime(2025, 4, 6));
        orderService.AddItem(1001, 1, 2);
        orderService.AddItem(1001, 2, 1);
        orderService.AddItem(1002, 1, 3);

        Order samirOrder = orderService.GetById(1001);
        Order alexOrder = orderService.GetById(1002);

        Assert.That(inventoryService.DisplayInfo(1), Is.EqualTo("Item: Pallet Jack | Quantity: 12 | Location: Warehouse A"));
        Assert.That(orderService.GetOrderSummary(1001), Is.EqualTo("Order #1001 for Samir | Items: 2 | Placed: 4/5/2025"));
        Assert.That(samirOrder.Items[0].ItemId, Is.EqualTo(1));
        Assert.That(alexOrder.Items[0].ItemId, Is.EqualTo(1));
        Assert.That(samirOrder.OrderItems.First(item => item.ItemId == 1).Quantity, Is.EqualTo(2));
        Assert.That(alexOrder.OrderItems.First(item => item.ItemId == 1).Quantity, Is.EqualTo(3));
        Assert.That(inventoryService.GetById(1).Quantity, Is.EqualTo(12));
        Assert.That(context.InventoryItems.Count(), Is.EqualTo(2));
    }

    [Test]
    public void InventoryService_RejectsDuplicateItemIds()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);
        inventoryService.CreateItem(1, "Pallet Jack", 12, "Warehouse A");

        Assert.Throws<InvalidOperationException>(() =>
            inventoryService.CreateItem(1, "Pallet Jack Copy", 4, "Warehouse B"));
    }

    [Test]
    public void InventoryService_RejectsNullItem()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);

        Assert.Throws<ArgumentNullException>(() => inventoryService.AddItem(null!));
    }

    [Test]
    public void InventoryService_RejectsNullContext()
    {
        Assert.Throws<ArgumentNullException>(() => new InventoryService(null!));
    }

    [Test]
    public void OrderService_RejectsUnknownInventoryItem()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var orderService = new OrderService(context);
        orderService.CreateOrder(1001, "Samir", new DateTime(2025, 4, 5));

        Assert.Throws<InvalidOperationException>(() => orderService.AddItem(1001, 99, 1));
    }

    [Test]
    public void OrderService_RejectsNullContext()
    {
        Assert.Throws<ArgumentNullException>(() => new OrderService(null!));
    }

    [Test]
    public void OrderService_RemoveItem_UpdatesTheOrderSummary()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        var inventoryService = new InventoryService(context);
        var orderService = new OrderService(context);
        inventoryService.CreateItem(1, "Pallet Jack", 12, "Warehouse A");
        inventoryService.CreateItem(2, "Forklift", 4, "Warehouse B");
        orderService.CreateOrder(1001, "Samir", new DateTime(2025, 4, 5));
        orderService.AddItem(1001, 1);
        orderService.AddItem(1001, 2);

        orderService.RemoveItem(1001, 2);

        Assert.That(orderService.GetOrderSummary(1001), Is.EqualTo("Order #1001 for Samir | Items: 1 | Placed: 4/5/2025"));
        Assert.That(context.OrderItems.Count(), Is.EqualTo(1));
    }
}
