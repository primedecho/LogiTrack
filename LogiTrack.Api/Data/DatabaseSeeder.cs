using LogiTrack.Api.Models;

namespace LogiTrack.Api.Data;

/// <summary>
/// Inserts fictional sample inventory and orders when those records are missing.
/// Safe to run more than once.
/// </summary>
public static class DatabaseSeeder
{
    public static void Seed(LogiTrackContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        SeedInventory(context);
        SeedOrders(context);
    }

    private static void SeedInventory(LogiTrackContext context)
    {
        InventoryItem[] sampleItems =
        [
            new InventoryItem(1, "Pallet Jack", 12, "Warehouse A"),
            new InventoryItem(2, "Forklift", 4, "Warehouse B"),
            new InventoryItem(3, "Hand Truck", 8, "Warehouse A"),
            new InventoryItem(4, "Safety Vest", 40, "Warehouse C"),
            new InventoryItem(5, "Barcode Scanner", 6, "Warehouse B")
        ];

        foreach (InventoryItem sample in sampleItems)
        {
            if (context.InventoryItems.Find(sample.ItemId) is null)
            {
                context.InventoryItems.Add(sample);
            }
        }

        context.SaveChanges();
    }

    private static void SeedOrders(LogiTrackContext context)
    {
        if (context.Orders.Find(1001) is null)
        {
            var samirOrder = new Order(1001, "Samir", new DateTime(2025, 4, 5));
            samirOrder.AddItem(RequireItem(context, 1), 2);
            samirOrder.AddItem(RequireItem(context, 2), 1);
            context.Orders.Add(samirOrder);
        }

        if (context.Orders.Find(1002) is null)
        {
            var alexOrder = new Order(1002, "Alex Rivera", new DateTime(2025, 4, 6));
            alexOrder.AddItem(RequireItem(context, 1), 3);
            alexOrder.AddItem(RequireItem(context, 4), 5);
            context.Orders.Add(alexOrder);
        }

        context.SaveChanges();
    }

    private static InventoryItem RequireItem(LogiTrackContext context, int itemId)
    {
        return context.InventoryItems.Find(itemId)
            ?? throw new InvalidOperationException($"Seed inventory item {itemId} was not found.");
    }
}
