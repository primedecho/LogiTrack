using LogiTrack.Api.Data;
using LogiTrack.Api.Models;
using LogiTrack.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace LogiTrack.Tests;

public class DatabasePersistenceTests
{
    [Test]
    public void InventoryRecords_CanBeCreatedAndRetrieved()
    {
        using var database = new IsolatedSqliteDatabase();

        using (LogiTrackContext writeContext = database.CreateContext())
        {
            var inventoryService = new InventoryService(writeContext);
            inventoryService.CreateItem(1, "Pallet Jack", 12, "Warehouse A");
        }

        using LogiTrackContext readContext = database.CreateContext();
        InventoryItem retrieved = new InventoryService(readContext).GetById(1);

        Assert.That(retrieved.Name, Is.EqualTo("Pallet Jack"));
        Assert.That(retrieved.Quantity, Is.EqualTo(12));
        Assert.That(retrieved.Location, Is.EqualTo("Warehouse A"));
        Assert.That(retrieved.DisplayInfo(), Is.EqualTo("Item: Pallet Jack | Quantity: 12 | Location: Warehouse A"));
    }

    [Test]
    public void InventoryRecords_CanBeUpdated()
    {
        using var database = new IsolatedSqliteDatabase();

        using (LogiTrackContext writeContext = database.CreateContext())
        {
            var inventoryService = new InventoryService(writeContext);
            inventoryService.CreateItem(1, "Pallet Jack", 12, "Warehouse A");
            inventoryService.UpdateItem(1, "Electric Pallet Jack", 9, "Warehouse B");
        }

        using LogiTrackContext readContext = database.CreateContext();
        InventoryItem updated = new InventoryService(readContext).GetById(1);

        Assert.That(updated.Name, Is.EqualTo("Electric Pallet Jack"));
        Assert.That(updated.Quantity, Is.EqualTo(9));
        Assert.That(updated.Location, Is.EqualTo("Warehouse B"));
        Assert.That(updated.DisplayInfo(), Is.EqualTo("Item: Electric Pallet Jack | Quantity: 9 | Location: Warehouse B"));
    }

    [Test]
    public void Orders_CanContainMultipleInventoryItems()
    {
        using var database = new IsolatedSqliteDatabase();

        using (LogiTrackContext writeContext = database.CreateContext())
        {
            var inventoryService = new InventoryService(writeContext);
            var orderService = new OrderService(writeContext);
            inventoryService.CreateItem(1, "Pallet Jack", 12, "Warehouse A");
            inventoryService.CreateItem(2, "Forklift", 4, "Warehouse B");
            orderService.CreateOrder(1001, "Samir", new DateTime(2025, 4, 5));
            orderService.AddItem(1001, 1, 2);
            orderService.AddItem(1001, 2, 1);
        }

        using LogiTrackContext readContext = database.CreateContext();
        Order order = new OrderService(readContext).GetById(1001);

        Assert.That(order.OrderItems, Has.Count.EqualTo(2));
        Assert.That(order.Items.Select(item => item.Name), Is.EquivalentTo(new[] { "Pallet Jack", "Forklift" }));
        Assert.That(order.GetOrderSummary(), Is.EqualTo("Order #1001 for Samir | Items: 2 | Placed: 4/5/2025"));
    }

    [Test]
    public void OrderRelationships_ArePersistedWithoutDuplicatingInventoryRecords()
    {
        using var database = new IsolatedSqliteDatabase();

        using (LogiTrackContext writeContext = database.CreateContext())
        {
            DatabaseSeeder.Seed(writeContext);
        }

        using LogiTrackContext readContext = database.CreateContext();
        Order samirOrder = new OrderService(readContext).GetById(1001);
        Order alexOrder = new OrderService(readContext).GetById(1002);
        InventoryItem palletJack = new InventoryService(readContext).GetById(1);

        Assert.That(readContext.InventoryItems.Count(), Is.EqualTo(5));
        Assert.That(samirOrder.OrderItems.Select(item => item.ItemId), Is.EquivalentTo(new[] { 1, 2 }));
        Assert.That(alexOrder.OrderItems.Select(item => item.ItemId), Is.EquivalentTo(new[] { 1, 4 }));
        Assert.That(samirOrder.OrderItems.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(2));
        Assert.That(alexOrder.OrderItems.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(3));
        Assert.That(samirOrder.Items.Single(item => item.ItemId == 1).ItemId, Is.EqualTo(palletJack.ItemId));
        Assert.That(alexOrder.Items.Single(item => item.ItemId == 1).ItemId, Is.EqualTo(palletJack.ItemId));
        Assert.That(palletJack.Quantity, Is.EqualTo(12));
        Assert.That(palletJack.DisplayInfo(), Is.EqualTo("Item: Pallet Jack | Quantity: 12 | Location: Warehouse A"));
        Assert.That(samirOrder.GetOrderSummary(), Is.EqualTo("Order #1001 for Samir | Items: 2 | Placed: 4/5/2025"));
    }

    [Test]
    public void Seed_IsIdempotentAndIncludesSampleInventoryAndOrders()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();

        DatabaseSeeder.Seed(context);
        int inventoryCount = context.InventoryItems.Count();
        int orderCount = context.Orders.Count();
        int orderItemCount = context.OrderItems.Count();

        DatabaseSeeder.Seed(context);

        Assert.That(context.InventoryItems.Count(), Is.EqualTo(inventoryCount));
        Assert.That(context.Orders.Count(), Is.EqualTo(orderCount));
        Assert.That(context.OrderItems.Count(), Is.EqualTo(orderItemCount));
        Assert.That(inventoryCount, Is.EqualTo(5));
        Assert.That(orderCount, Is.EqualTo(2));
        Assert.That(orderItemCount, Is.EqualTo(4));

        InventoryItem palletJack = context.InventoryItems.Single(item => item.ItemId == 1);
        Assert.That(palletJack.Name, Is.EqualTo("Pallet Jack"));
        Assert.That(palletJack.Quantity, Is.EqualTo(12));
        Assert.That(palletJack.Location, Is.EqualTo("Warehouse A"));
    }

    [Test]
    public void DatabaseConstraints_RejectInvalidForeignKeys()
    {
        using var database = new IsolatedSqliteDatabase();
        using LogiTrackContext context = database.CreateContext();
        DatabaseSeeder.Seed(context);

        context.OrderItems.Add(new OrderItem
        {
            OrderId = 1001,
            ItemId = 99,
            Quantity = 1
        });

        Assert.Throws<DbUpdateException>(() => context.SaveChanges());
    }
}
