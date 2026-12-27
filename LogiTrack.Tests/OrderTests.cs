using LogiTrack.Api.Models;

namespace LogiTrack.Tests;

public class OrderTests
{
    [Test]
    public void GetOrderSummary_ReturnsExpectedOrderSummary()
    {
        var order = CreateSampleOrder();
        order.AddItem(new InventoryItem(1, "Pallet Jack", 12, "Warehouse A"));
        order.AddItem(new InventoryItem(2, "Forklift", 4, "Warehouse B"));

        Assert.That(
            order.GetOrderSummary(),
            Is.EqualTo("Order #1001 for Samir | Items: 2 | Placed: 4/5/2025"));
    }

    [Test]
    public void AddItem_StoresOrderedQuantitySeparatelyFromStock()
    {
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");
        var order = CreateSampleOrder();

        order.AddItem(item, 2);

        Assert.That(order.OrderItems, Has.Count.EqualTo(1));
        Assert.That(order.OrderItems[0].Quantity, Is.EqualTo(2));
        Assert.That(item.Quantity, Is.EqualTo(12));
        Assert.That(order.Items[0], Is.SameAs(item));
    }

    [Test]
    public void AddItem_DefaultsOrderedQuantityToOne()
    {
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");
        var order = CreateSampleOrder();

        order.AddItem(item);

        Assert.That(order.OrderItems[0].Quantity, Is.EqualTo(1));
        Assert.That(item.Quantity, Is.EqualTo(12));
    }

    [Test]
    public void AddItem_IncreasesOrderedQuantityWhenTheSameItemIsAddedAgain()
    {
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");
        var order = CreateSampleOrder();

        order.AddItem(item, 2);
        order.AddItem(item, 3);

        Assert.That(order.OrderItems, Has.Count.EqualTo(1));
        Assert.That(order.OrderItems[0].Quantity, Is.EqualTo(5));
    }

    [Test]
    public void AddItem_RejectsNullItem()
    {
        var order = CreateSampleOrder();

        Assert.Throws<ArgumentNullException>(() => order.AddItem(null!));
    }

    [TestCase(0)]
    [TestCase(-2)]
    public void AddItem_RejectsNonPositiveOrderedQuantity(int quantity)
    {
        var order = CreateSampleOrder();
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");

        Assert.Throws<ArgumentOutOfRangeException>(() => order.AddItem(item, quantity));
    }

    [Test]
    public void AddItem_RejectsQuantityGreaterThanAvailableStock()
    {
        var order = CreateSampleOrder();
        var item = new InventoryItem(1, "Pallet Jack", 2, "Warehouse A");

        Assert.Throws<InvalidOperationException>(() => order.AddItem(item, 3));
        Assert.That(order.OrderItems, Is.Empty);
        Assert.That(item.Quantity, Is.EqualTo(2));
    }

    [Test]
    public void RemoveItem_RemovesTheMatchingOrderLine()
    {
        var order = CreateSampleOrder();
        order.AddItem(new InventoryItem(1, "Pallet Jack", 12, "Warehouse A"));
        order.AddItem(new InventoryItem(2, "Forklift", 4, "Warehouse B"));

        order.RemoveItem(1);

        Assert.That(order.OrderItems, Has.Count.EqualTo(1));
        Assert.That(order.OrderItems[0].ItemId, Is.EqualTo(2));
        Assert.That(order.GetOrderSummary(), Is.EqualTo("Order #1001 for Samir | Items: 1 | Placed: 4/5/2025"));
    }

    [Test]
    public void RemoveItem_RejectsUnknownItem()
    {
        var order = CreateSampleOrder();

        Assert.Throws<InvalidOperationException>(() => order.RemoveItem(99));
    }

    [TestCase(0)]
    [TestCase(-8)]
    public void RemoveItem_RejectsNonPositiveItemId(int itemId)
    {
        var order = CreateSampleOrder();

        Assert.Throws<ArgumentOutOfRangeException>(() => order.RemoveItem(itemId));
    }

    [Test]
    public void MultipleOrders_CanReferenceTheSameInventoryItem()
    {
        var sharedItem = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");
        var firstOrder = new Order(1001, "Samir", new DateTime(2025, 4, 5));
        var secondOrder = new Order(1002, "Alex", new DateTime(2025, 4, 6));

        firstOrder.AddItem(sharedItem, 2);
        secondOrder.AddItem(sharedItem, 3);

        Assert.That(firstOrder.Items[0], Is.SameAs(sharedItem));
        Assert.That(secondOrder.Items[0], Is.SameAs(sharedItem));
        Assert.That(firstOrder.OrderItems[0].InventoryItem, Is.SameAs(secondOrder.OrderItems[0].InventoryItem));
        Assert.That(firstOrder.OrderItems[0].Quantity, Is.EqualTo(2));
        Assert.That(secondOrder.OrderItems[0].Quantity, Is.EqualTo(3));
        Assert.That(sharedItem.Quantity, Is.EqualTo(12));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void OrderId_RejectsNonPositiveValues(int orderId)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Order(orderId, "Samir", new DateTime(2025, 4, 5)));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void CustomerName_RejectsMissingValues(string? customerName)
    {
        Assert.Throws<ArgumentException>(() =>
            new Order(1001, customerName!, new DateTime(2025, 4, 5)));
    }

    [Test]
    public void DatePlaced_RejectsDefaultValue()
    {
        Assert.Throws<ArgumentException>(() => new Order(1001, "Samir", default));
    }

    private static Order CreateSampleOrder()
    {
        return new Order(1001, "Samir", new DateTime(2025, 4, 5));
    }
}
