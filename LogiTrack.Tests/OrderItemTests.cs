using LogiTrack.Api.Models;

namespace LogiTrack.Tests;

public class OrderItemTests
{
    [Test]
    public void Constructor_LinksOrderAndInventoryItem()
    {
        var order = new Order(1001, "Samir", new DateTime(2025, 4, 5));
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");

        var orderItem = new OrderItem(order, item, 4);

        Assert.That(orderItem.OrderId, Is.EqualTo(1001));
        Assert.That(orderItem.ItemId, Is.EqualTo(1));
        Assert.That(orderItem.Quantity, Is.EqualTo(4));
        Assert.That(orderItem.Order, Is.SameAs(order));
        Assert.That(orderItem.InventoryItem, Is.SameAs(item));
    }

    [Test]
    public void Constructor_RejectsNullOrder()
    {
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");

        Assert.Throws<ArgumentNullException>(() => new OrderItem(null!, item, 1));
    }

    [Test]
    public void Constructor_RejectsNullInventoryItem()
    {
        var order = new Order(1001, "Samir", new DateTime(2025, 4, 5));

        Assert.Throws<ArgumentNullException>(() => new OrderItem(order, null!, 1));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void Quantity_RejectsNonPositiveOrderedAmounts(int quantity)
    {
        var order = new Order(1001, "Samir", new DateTime(2025, 4, 5));
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");

        Assert.Throws<ArgumentOutOfRangeException>(() => new OrderItem(order, item, quantity));
    }
}
