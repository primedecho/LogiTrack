using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LogiTrack.Api.Configuration;
using LogiTrack.Api.Dtos;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace LogiTrack.Tests;

public class CapstoneReviewTests
{
    [Test]
    public async Task InventoryEndpoints_RejectMissingNameAndDuplicateItem()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage missingName = await client.PostAsJsonAsync("/api/inventory", new
        {
            itemId = 50,
            name = "",
            quantity = 2,
            location = "Warehouse A"
        });
        HttpResponseMessage created = await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 50,
            Name = "Review Pallet",
            Quantity = 2,
            Location = "Warehouse A"
        });
        HttpResponseMessage duplicate = await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 50,
            Name = "Review Pallet Copy",
            Quantity = 1,
            Location = "Warehouse B"
        });

        Assert.That(missingName.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(duplicate.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task OrderEndpoints_RejectDuplicatesMissingOrdersAndInvalidLines()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client, "review.ops");

        HttpResponseMessage created = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 3001,
            CustomerName = "Review Customer",
            DatePlaced = new DateTime(2026, 12, 27),
            Items = [new CreateOrderItemRequest { ItemId = 1, Quantity = 1 }]
        });
        HttpResponseMessage duplicate = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 3001,
            CustomerName = "Review Customer",
            Items = [new CreateOrderItemRequest { ItemId = 2, Quantity = 1 }]
        });
        HttpResponseMessage missingOrder = await client.DeleteAsync("/api/orders/9999");
        HttpResponseMessage exceedsStock = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            CustomerName = "Review Customer",
            Items = [new CreateOrderItemRequest { ItemId = 1, Quantity = 99 }]
        });
        HttpResponseMessage duplicateLines = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            CustomerName = "Review Customer",
            Items =
            [
                new CreateOrderItemRequest { ItemId = 1, Quantity = 1 },
                new CreateOrderItemRequest { ItemId = 1, Quantity = 1 }
            ]
        });

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(duplicate.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(missingOrder.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(exceedsStock.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(duplicateLines.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task CreatedInventoryAndOrders_ArePersistedInTheTestDatabase()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 51,
            Name = "Persisted Crate",
            Quantity = 7,
            Location = "Warehouse D"
        });
        await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 3002,
            CustomerName = "Persist Review",
            DatePlaced = new DateTime(2026, 12, 27),
            Items = [new CreateOrderItemRequest { ItemId = 51, Quantity = 2 }]
        });

        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<LogiTrack.Api.Data.LogiTrackContext>();
        var item = context.InventoryItems.Single(existing => existing.ItemId == 51);
        var order = context.Orders.Single(existing => existing.OrderId == 3002);
        var line = context.OrderItems.Single(existing => existing.OrderId == 3002);

        Assert.That(item.Name, Is.EqualTo("Persisted Crate"));
        Assert.That(item.Quantity, Is.EqualTo(7));
        Assert.That(order.CustomerName, Is.EqualTo("Persist Review"));
        Assert.That(order.UserId, Is.Not.Null.And.Not.Empty);
        Assert.That(line.ItemId, Is.EqualTo(51));
        Assert.That(line.Quantity, Is.EqualTo(2));
    }

    [Test]
    public async Task Authentication_RejectsExpiredJwtOnCurrentUserRoute()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        string expiredToken = AuthTestHelper.CreateToken(DateTime.UtcNow.AddMinutes(-10));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);

        HttpResponseMessage response = await client.GetAsync("/api/auth/me");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Authorization_RejectsGuestOrderDeletesAndEnforcesOwnership()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient guest = factory.CreateClient();
        using HttpClient owner = factory.CreateClient();
        using HttpClient manager = factory.CreateClient();

        HttpResponseMessage guestDelete = await guest.DeleteAsync("/api/orders/1001");
        await AuthTestHelper.AuthenticateAsUserAsync(owner, "owner.review");
        HttpResponseMessage created = await owner.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 3003,
            CustomerName = "Owner Review",
            Items = [new CreateOrderItemRequest { ItemId = 3, Quantity = 1 }]
        });
        await AuthTestHelper.AuthenticateAsManagerAsync(manager);
        HttpResponseMessage managerDelete = await manager.DeleteAsync("/api/orders/3003");

        Assert.That(guestDelete.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(managerDelete.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task InventoryCache_MissThenHit_AndRebuildAfterInvalidation()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            IMemoryCache cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
            Assert.That(cache.TryGetValue(InventoryCacheOptions.CacheKey, out _), Is.False);
        }

        HttpResponseMessage miss = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? first = await miss.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            IMemoryCache cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
            Assert.That(cache.TryGetValue(InventoryCacheOptions.CacheKey, out IReadOnlyList<InventoryItemResponse>? cached), Is.True);
            Assert.That(cached, Is.Not.Null);
            Assert.That(cached!, Has.Count.EqualTo(first!.Count));
        }

        HttpResponseMessage hit = await client.GetAsync("/api/inventory");
        await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 52,
            Name = "Cache Review",
            Quantity = 1,
            Location = "Warehouse A"
        });

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            IMemoryCache cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
            Assert.That(cache.TryGetValue(InventoryCacheOptions.CacheKey, out _), Is.False);
        }

        HttpResponseMessage rebuilt = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? items = await rebuilt.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(miss.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(hit.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(rebuilt.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(items!.Any(item => item.ItemId == 52), Is.True);
    }

    [Test]
    public async Task OrderReads_ReturnAssociatedInventoryWithoutMissingLines()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        HttpResponseMessage listResponse = await client.GetAsync("/api/orders");
        HttpResponseMessage detailResponse = await client.GetAsync("/api/orders/1001");
        List<OrderResponse>? orders = await listResponse.Content.ReadFromJsonAsync<List<OrderResponse>>(AuthTestHelper.JsonOptions);
        OrderResponse? order = await detailResponse.Content.ReadFromJsonAsync<OrderResponse>(AuthTestHelper.JsonOptions);

        Assert.That(listResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(detailResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(orders, Is.Not.Null);
        Assert.That(orders!.All(existing => existing.Items.Count > 0), Is.True);
        Assert.That(order, Is.Not.Null);
        Assert.That(order!.Items.Select(item => item.Name), Is.EquivalentTo(new[] { "Pallet Jack", "Forklift" }));
        Assert.That(order.Items.All(item => item.AvailableQuantity > 0), Is.True);
    }

    [Test]
    public async Task InventoryReads_UseCacheAfterTheFirstUncachedRequest()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage uncached = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? first = await uncached.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<LogiTrack.Api.Data.LogiTrackContext>();
            var item = context.InventoryItems.Single(existing => existing.ItemId == 1);
            item.Quantity = 3;
            context.SaveChanges();
        }

        HttpResponseMessage cached = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? second = await cached.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(uncached.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(cached.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(first!.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(12));
        Assert.That(second!.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(12));
    }
}
