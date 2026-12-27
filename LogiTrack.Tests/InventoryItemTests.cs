using LogiTrack.Api.Models;

namespace LogiTrack.Tests;

public class InventoryItemTests
{
    [Test]
    public void DisplayInfo_ReturnsExpectedInventorySummary()
    {
        var item = new InventoryItem(1, "Pallet Jack", 12, "Warehouse A");

        Assert.That(item.DisplayInfo(), Is.EqualTo("Item: Pallet Jack | Quantity: 12 | Location: Warehouse A"));
    }

    [Test]
    public void Constructor_TrimsNameAndLocation()
    {
        var item = new InventoryItem(2, "  Forklift  ", 3, "  Warehouse B  ");

        Assert.That(item.Name, Is.EqualTo("Forklift"));
        Assert.That(item.Location, Is.EqualTo("Warehouse B"));
    }

    [Test]
    public void Constructor_AllowsZeroStock()
    {
        var item = new InventoryItem(3, "Hand Truck", 0, "Warehouse A");

        Assert.That(item.Quantity, Is.EqualTo(0));
    }

    [TestCase(0)]
    [TestCase(-4)]
    public void ItemId_RejectsNonPositiveValues(int itemId)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new InventoryItem(itemId, "Pallet Jack", 12, "Warehouse A"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Name_RejectsMissingValues(string? name)
    {
        Assert.Throws<ArgumentException>(() =>
            new InventoryItem(1, name!, 12, "Warehouse A"));
    }

    [Test]
    public void Quantity_RejectsNegativeStock()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new InventoryItem(1, "Pallet Jack", -1, "Warehouse A"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Location_RejectsMissingValues(string? location)
    {
        Assert.Throws<ArgumentException>(() =>
            new InventoryItem(1, "Pallet Jack", 12, location!));
    }
}
