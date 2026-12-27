using System.Net;
using System.Net.Http.Json;
using LogiTrack.Api.Dtos;

namespace LogiTrack.Tests;

public class ApiControllerTests
{
    [Test]
    public async Task GetInventory_ReturnsSeededItems()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage response = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? items = await response.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(items, Is.Not.Null);
        Assert.That(items!, Has.Count.EqualTo(5));
        Assert.That(items.Single(item => item.ItemId == 1).DisplayInfo,
            Is.EqualTo("Item: Pallet Jack | Quantity: 12 | Location: Warehouse A"));
    }

    [Test]
    public async Task PostInventory_CreatesItem()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 20,
            Name = "Dock Plate",
            Quantity = 3,
            Location = "Warehouse A"
        });
        InventoryItemResponse? created = await response.Content.ReadFromJsonAsync<InventoryItemResponse>(AuthTestHelper.JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(response.Headers.Location?.ToString(), Is.EqualTo("/api/inventory/20"));
        Assert.That(created, Is.Not.Null);
        Assert.That(created!.DisplayInfo, Is.EqualTo("Item: Dock Plate | Quantity: 3 | Location: Warehouse A"));
    }

    [Test]
    public async Task PostInventory_RejectsInvalidQuantity()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/inventory", new
        {
            name = "Broken Pallet",
            quantity = -1,
            location = "Warehouse A"
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task DeleteInventory_RemovesUnreferencedItem()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 21,
            Name = "Spare Cone",
            Quantity = 10,
            Location = "Warehouse C"
        });

        HttpResponseMessage deleteResponse = await client.DeleteAsync("/api/inventory/21");
        HttpResponseMessage listResponse = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? items = await listResponse.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(items!.Any(item => item.ItemId == 21), Is.False);
    }

    [Test]
    public async Task DeleteInventory_RejectsItemReferencedByOrders()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage response = await client.DeleteAsync("/api/inventory/1");
        string body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(body, Does.Contain("existing orders still reference it"));
    }

    [Test]
    public async Task DeleteInventory_ReturnsNotFoundForMissingItem()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage response = await client.DeleteAsync("/api/inventory/99");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task GetOrders_ReturnsAccessibleOrdersWithItems()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage response = await client.GetAsync("/api/orders");
        List<OrderResponse>? orders = await response.Content.ReadFromJsonAsync<List<OrderResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(orders, Is.Not.Null);
        Assert.That(orders!, Has.Count.EqualTo(2));
        Assert.That(orders.Single(order => order.OrderId == 1001).Summary,
            Is.EqualTo("Order #1001 for Samir | Items: 2 | Placed: 4/5/2025"));
        Assert.That(orders.Single(order => order.OrderId == 1001).Items, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task GetOrderById_ReturnsAssociatedInventoryItems()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage response = await client.GetAsync("/api/orders/1001");
        OrderResponse? order = await response.Content.ReadFromJsonAsync<OrderResponse>(AuthTestHelper.JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(order, Is.Not.Null);
        Assert.That(order!.CustomerName, Is.EqualTo("Samir"));
        Assert.That(order.Items.Select(item => item.Name), Is.EquivalentTo(new[] { "Pallet Jack", "Forklift" }));
        Assert.That(order.Items.Single(item => item.ItemId == 1).OrderedQuantity, Is.EqualTo(2));
        Assert.That(order.Items.Single(item => item.ItemId == 1).AvailableQuantity, Is.EqualTo(12));
    }

    [Test]
    public async Task GetOrderById_ReturnsNotFoundForMissingOrder()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage response = await client.GetAsync("/api/orders/9999");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task PostOrder_CreatesOrderWithMultipleItemsWithoutDeductingStock()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 1003,
            CustomerName = "Jordan Lee",
            DatePlaced = new DateTime(2025, 4, 7),
            Items =
            [
                new CreateOrderItemRequest { ItemId = 3, Quantity = 2 },
                new CreateOrderItemRequest { ItemId = 5, Quantity = 1 }
            ]
        });
        OrderResponse? created = await response.Content.ReadFromJsonAsync<OrderResponse>(AuthTestHelper.JsonOptions);

        HttpResponseMessage inventoryResponse = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? inventory = await inventoryResponse.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(created, Is.Not.Null);
        Assert.That(created!.Summary, Is.EqualTo("Order #1003 for Jordan Lee | Items: 2 | Placed: 4/7/2025"));
        Assert.That(created.Items, Has.Count.EqualTo(2));
        Assert.That(inventory, Is.Not.Null);
        Assert.That(inventory!.Single(item => item.ItemId == 3).Quantity, Is.EqualTo(8));
        Assert.That(inventory.Single(item => item.ItemId == 5).Quantity, Is.EqualTo(6));
    }

    [Test]
    public async Task PostOrder_RejectsNonexistentInventoryItem()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            CustomerName = "Jordan Lee",
            Items = [new CreateOrderItemRequest { ItemId = 99, Quantity = 1 }]
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task PostOrder_RejectsInvalidQuantity()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/orders", new
        {
            customerName = "Jordan Lee",
            items = new[] { new { itemId = 1, quantity = 0 } }
        });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task DeleteOrder_RemovesOrderAndLines()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage deleteResponse = await client.DeleteAsync("/api/orders/1002");
        HttpResponseMessage getResponse = await client.GetAsync("/api/orders/1002");
        HttpResponseMessage inventoryResponse = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? inventory = await inventoryResponse.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(inventory!.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(12));
    }
}
