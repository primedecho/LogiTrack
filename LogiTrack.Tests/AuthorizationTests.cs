using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LogiTrack.Api.Data;
using LogiTrack.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LogiTrack.Tests;

public class AuthorizationTests
{
    [Test]
    public async Task GuestRequests_ReturnUnauthorizedForInventoryAndOrders()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage inventory = await client.GetAsync("/api/inventory");
        HttpResponseMessage createInventory = await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 30,
            Name = "Guest Crate",
            Quantity = 1,
            Location = "Warehouse A"
        });
        HttpResponseMessage orders = await client.GetAsync("/api/orders");
        HttpResponseMessage order = await client.GetAsync("/api/orders/1001");

        Assert.That(inventory.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(createInventory.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(orders.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(order.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task InvalidAndExpiredTokens_ReturnUnauthorized()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-valid-token");
        HttpResponseMessage invalid = await client.GetAsync("/api/inventory");

        string expiredToken = AuthTestHelper.CreateToken(DateTime.UtcNow.AddMinutes(-10));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);
        HttpResponseMessage expired = await client.GetAsync("/api/orders");

        string wrongKeyToken = AuthTestHelper.CreateToken(
            DateTime.UtcNow.AddMinutes(10),
            signingKey: "DifferentSigningKey_AtLeast32Chars!!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", wrongKeyToken);
        HttpResponseMessage wrongSignature = await client.GetAsync("/api/inventory");

        Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(expired.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(wrongSignature.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task OrdinaryUser_CanViewInventoryAndManageOwnOrders()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client, "jordan.ops");

        HttpResponseMessage inventory = await client.GetAsync("/api/inventory");
        HttpResponseMessage createOrder = await client.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 2001,
            CustomerName = "Jordan Lee",
            DatePlaced = new DateTime(2025, 4, 7),
            Items = [new CreateOrderItemRequest { ItemId = 3, Quantity = 1 }]
        });
        HttpResponseMessage ownOrders = await client.GetAsync("/api/orders");
        List<OrderResponse>? orders = await ownOrders.Content.ReadFromJsonAsync<List<OrderResponse>>(AuthTestHelper.JsonOptions);
        HttpResponseMessage ownOrder = await client.GetAsync("/api/orders/2001");
        HttpResponseMessage deleteOwn = await client.DeleteAsync("/api/orders/2001");

        Assert.That(inventory.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(createOrder.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(ownOrders.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(orders, Is.Not.Null);
        Assert.That(orders!, Has.Count.EqualTo(1));
        Assert.That(orders[0].OrderId, Is.EqualTo(2001));
        Assert.That(ownOrder.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(deleteOwn.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task OrdinaryUser_CannotAccessAnotherUsersOrder()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient ownerClient = factory.CreateClient();
        using HttpClient otherClient = factory.CreateClient();

        await AuthTestHelper.AuthenticateAsUserAsync(ownerClient, "owner.ops");
        HttpResponseMessage created = await ownerClient.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 2002,
            CustomerName = "Owner User",
            Items = [new CreateOrderItemRequest { ItemId = 5, Quantity = 1 }]
        });
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        await AuthTestHelper.AuthenticateAsUserAsync(otherClient, "other.ops");
        HttpResponseMessage getOther = await otherClient.GetAsync("/api/orders/2002");
        HttpResponseMessage deleteOther = await otherClient.DeleteAsync("/api/orders/2002");
        HttpResponseMessage seeded = await otherClient.GetAsync("/api/orders/1001");
        string body = await getOther.Content.ReadAsStringAsync();

        Assert.That(getOther.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(deleteOther.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(seeded.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(body, Does.Contain("You do not have access to this order."));
    }

    [Test]
    public async Task OrdinaryUser_CannotCreateOrDeleteInventory()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();
        await AuthTestHelper.AuthenticateAsUserAsync(client);

        HttpResponseMessage create = await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 31,
            Name = "User Crate",
            Quantity = 2,
            Location = "Warehouse B"
        });
        HttpResponseMessage delete = await client.DeleteAsync("/api/inventory/5");

        Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Manager_CanManageInventoryAndAccessAllOrders()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient userClient = factory.CreateClient();
        using HttpClient managerClient = factory.CreateClient();

        await AuthTestHelper.AuthenticateAsUserAsync(userClient, "casey.ops");
        HttpResponseMessage created = await userClient.PostAsJsonAsync("/api/orders", new CreateOrderRequest
        {
            OrderId = 2003,
            CustomerName = "Casey Ng",
            Items = [new CreateOrderItemRequest { ItemId = 4, Quantity = 1 }]
        });
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        await AuthTestHelper.AuthenticateAsManagerAsync(managerClient);
        HttpResponseMessage createInventory = await managerClient.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 32,
            Name = "Dock Bumper",
            Quantity = 4,
            Location = "Warehouse A"
        });
        HttpResponseMessage orders = await managerClient.GetAsync("/api/orders");
        List<OrderResponse>? allOrders = await orders.Content.ReadFromJsonAsync<List<OrderResponse>>(AuthTestHelper.JsonOptions);
        HttpResponseMessage userOrder = await managerClient.GetAsync("/api/orders/2003");
        HttpResponseMessage seededOrder = await managerClient.GetAsync("/api/orders/1001");
        HttpResponseMessage deleteInventory = await managerClient.DeleteAsync("/api/inventory/32");

        Assert.That(createInventory.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(orders.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(allOrders, Is.Not.Null);
        Assert.That(allOrders!.Select(order => order.OrderId), Does.Contain(1001).And.Contain(1002).And.Contain(2003));
        Assert.That(userOrder.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(seededOrder.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(deleteInventory.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task Register_AssignsUserRoleAndIgnoresPrivilegedRoleRequests()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "self.promote",
            email = "self.promote@example.com",
            password = AuthTestHelper.ValidPassword,
            role = "Manager"
        });
        Assert.That(register.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using IServiceScope scope = factory.Services.CreateScope();
        LogiTrackContext context = scope.ServiceProvider.GetRequiredService<LogiTrackContext>();
        string userId = await context.Users
            .Where(user => user.UserName == "self.promote")
            .Select(user => user.Id)
            .SingleAsync();
        List<string> roleNames = await (
            from userRole in context.UserRoles
            join role in context.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == userId
            select role.Name!).ToListAsync();

        LoginResponse login = await AuthTestHelper.LoginAsync(client, "self.promote");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        HttpResponseMessage createInventory = await client.PostAsJsonAsync("/api/inventory", new CreateInventoryItemRequest
        {
            ItemId = 33,
            Name = "Privilege Crate",
            Quantity = 1,
            Location = "Warehouse C"
        });

        Assert.That(roleNames, Is.EqualTo(new[] { "User" }));
        Assert.That(createInventory.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }
}
