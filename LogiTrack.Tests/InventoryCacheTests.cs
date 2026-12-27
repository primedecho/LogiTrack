using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LogiTrack.Api.Data;
using LogiTrack.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LogiTrack.Tests;

public class InventoryCacheTests
{
    [Test]
    public async Task GetInventory_ReturnsCachedDataOnSubsequentRequests()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage firstResponse = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? first = await firstResponse.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            LogiTrackContext context = scope.ServiceProvider.GetRequiredService<LogiTrackContext>();
            var item = await context.InventoryItems.SingleAsync(existing => existing.ItemId == 1);
            item.Quantity = 99;
            await context.SaveChangesAsync();
        }

        HttpResponseMessage secondResponse = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? second = await secondResponse.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(firstResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(secondResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(first, Is.Not.Null);
        Assert.That(second, Is.Not.Null);
        Assert.That(first!.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(12));
        Assert.That(second!.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(12));
    }

    [Test]
    public async Task GetInventory_ReturnsFreshDataAfterCacheExpires()
    {
        await using var factory = new LogiTrackApiFactory(cacheDurationSeconds: 1);
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        await client.GetAsync("/api/inventory");

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            LogiTrackContext context = scope.ServiceProvider.GetRequiredService<LogiTrackContext>();
            var item = await context.InventoryItems.SingleAsync(existing => existing.ItemId == 1);
            item.Quantity = 21;
            await context.SaveChangesAsync();
        }

        await Task.Delay(TimeSpan.FromMilliseconds(1200));

        HttpResponseMessage response = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? items = await response.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(items, Is.Not.Null);
        Assert.That(items!.Single(item => item.ItemId == 1).Quantity, Is.EqualTo(21));
    }

    [Test]
    public async Task CreateInventory_InvalidatesCache()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        await client.GetAsync("/api/inventory");
        HttpResponseMessage createResponse = await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 40,
            Name = "Cache Pallet",
            Quantity = 2,
            Location = "Warehouse A"
        });
        HttpResponseMessage listResponse = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? items = await listResponse.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(items, Is.Not.Null);
        Assert.That(items!.Any(item => item.ItemId == 40), Is.True);
    }

    [Test]
    public async Task DeleteInventory_InvalidatesCache()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsManagerAsync(client);

        await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 41,
            Name = "Temp Cone",
            Quantity = 3,
            Location = "Warehouse C"
        });
        await client.GetAsync("/api/inventory");

        HttpResponseMessage deleteResponse = await client.DeleteAsync("/api/inventory/41");
        HttpResponseMessage listResponse = await client.GetAsync("/api/inventory");
        List<InventoryItemResponse>? items = await listResponse.Content.ReadFromJsonAsync<List<InventoryItemResponse>>(AuthTestHelper.JsonOptions);

        Assert.That(deleteResponse.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(items, Is.Not.Null);
        Assert.That(items!.Any(item => item.ItemId == 41), Is.False);
    }

    [Test]
    public async Task GetInventory_StillRequiresAuthenticationWhenCached()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient authenticated = factory.CreateClient();
        using HttpClient guest = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(authenticated);

        HttpResponseMessage primed = await authenticated.GetAsync("/api/inventory");
        HttpResponseMessage guestResponse = await guest.GetAsync("/api/inventory");

        authenticated.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-valid-token");
        HttpResponseMessage invalidToken = await authenticated.GetAsync("/api/inventory");

        Assert.That(primed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(guestResponse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(invalidToken.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
