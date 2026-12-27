using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using LogiTrack.Api.Data;
using LogiTrack.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LogiTrack.Tests;

public class AuthControllerTests
{
    private const string ValidPassword = "Warehouse!2026";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [Test]
    public async Task Register_CreatesAccount()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Username = "samir.ops",
            Email = "samir.ops@example.com",
            Password = ValidPassword
        });
        RegisterResponse? created = await response.Content.ReadFromJsonAsync<RegisterResponse>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(created, Is.Not.Null);
        Assert.That(created!.Username, Is.EqualTo("samir.ops"));
        Assert.That(created.Email, Is.EqualTo("samir.ops@example.com"));
    }

    [Test]
    public async Task Register_RejectsDuplicateUsernameOrEmail()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        await RegisterAsync(client, "samir.ops", "samir.ops@example.com");

        HttpResponseMessage duplicateUsername = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Username = "samir.ops",
            Email = "other@example.com",
            Password = ValidPassword
        });
        HttpResponseMessage duplicateEmail = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Username = "other.ops",
            Email = "samir.ops@example.com",
            Password = ValidPassword
        });

        Assert.That(duplicateUsername.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(duplicateEmail.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Register_RejectsInvalidEmailAndWeakPassword()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage invalidEmail = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "samir.ops",
            email = "not-an-email",
            password = ValidPassword
        });
        HttpResponseMessage weakPassword = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Username = "samir.ops",
            Email = "samir.ops@example.com",
            Password = "short"
        });

        Assert.That(invalidEmail.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(weakPassword.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Register_StoresHashedPassword()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        await RegisterAsync(client, "samir.ops", "samir.ops@example.com");

        using IServiceScope scope = factory.Services.CreateScope();
        LogiTrackContext context = scope.ServiceProvider.GetRequiredService<LogiTrackContext>();
        string? passwordHash = await context.Users
            .Where(user => user.UserName == "samir.ops")
            .Select(user => user.PasswordHash)
            .SingleAsync();

        Assert.That(passwordHash, Is.Not.Null.And.Not.Empty);
        Assert.That(passwordHash, Is.Not.EqualTo(ValidPassword));
        Assert.That(passwordHash, Does.Not.Contain(ValidPassword));
    }

    [Test]
    public async Task Login_ReturnsJwtForValidCredentials()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        await RegisterAsync(client, "samir.ops", "samir.ops@example.com");

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = "samir.ops",
            Password = ValidPassword
        });
        LoginResponse? login = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(login, Is.Not.Null);
        Assert.That(login!.TokenType, Is.EqualTo("Bearer"));
        Assert.That(login.AccessToken, Is.Not.Null.And.Not.Empty);
        Assert.That(login.ExpiresAt, Is.GreaterThan(DateTime.UtcNow));
    }

    [Test]
    public async Task Login_ReturnsGenericFailureForInvalidCredentials()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        await RegisterAsync(client, "samir.ops", "samir.ops@example.com");

        HttpResponseMessage unknownUser = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = "missing.user",
            Password = ValidPassword
        });
        HttpResponseMessage wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = "samir.ops",
            Password = "WrongPassword!2026"
        });
        string unknownBody = await unknownUser.Content.ReadAsStringAsync();
        string wrongBody = await wrongPassword.Content.ReadAsStringAsync();

        Assert.That(unknownUser.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(wrongPassword.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(unknownBody, Does.Contain("Invalid username or password."));
        Assert.That(wrongBody, Does.Contain("Invalid username or password."));
        Assert.That(unknownBody, Does.Not.Contain("missing.user"));
        Assert.That(wrongBody, Does.Not.Contain("samir.ops"));
    }

    [Test]
    public async Task Login_LocksAccountAfterRepeatedFailures()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        await RegisterAsync(client, "samir.ops", "samir.ops@example.com");

        for (int attempt = 0; attempt < 5; attempt++)
        {
            HttpResponseMessage failed = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
            {
                Username = "samir.ops",
                Password = "WrongPassword!2026"
            });
            Assert.That(failed.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        HttpResponseMessage locked = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = "samir.ops",
            Password = ValidPassword
        });
        string body = await locked.Content.ReadAsStringAsync();

        Assert.That(locked.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(body, Does.Contain("Invalid username or password."));
    }

    [Test]
    public async Task Me_ReturnsCurrentUserForValidToken()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        await RegisterAsync(client, "samir.ops", "samir.ops@example.com");
        LoginResponse login = await LoginAsync(client, "samir.ops");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        HttpResponseMessage response = await client.GetAsync("/api/auth/me");
        CurrentUserResponse? currentUser = await response.Content.ReadFromJsonAsync<CurrentUserResponse>(JsonOptions);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(currentUser, Is.Not.Null);
        Assert.That(currentUser!.Username, Is.EqualTo("samir.ops"));
        Assert.That(currentUser.Email, Is.EqualTo("samir.ops@example.com"));
    }

    [Test]
    public async Task Me_RejectsMissingInvalidAndTamperedTokens()
    {
        await using var factory = new LogiTrackApiFactory();
        using HttpClient client = factory.CreateClient();

        await RegisterAsync(client, "samir.ops", "samir.ops@example.com");
        LoginResponse login = await LoginAsync(client, "samir.ops");
        string tamperedToken = login.AccessToken[..^4] + "xxxx";

        HttpResponseMessage missing = await client.GetAsync("/api/auth/me");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-valid-token");
        HttpResponseMessage invalid = await client.GetAsync("/api/auth/me");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tamperedToken);
        HttpResponseMessage tampered = await client.GetAsync("/api/auth/me");

        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(tampered.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    private static async Task RegisterAsync(HttpClient client, string username, string email)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Username = username,
            Email = email,
            Password = ValidPassword
        });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    private static async Task<LoginResponse> LoginAsync(HttpClient client, string username)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = username,
            Password = ValidPassword
        });
        LoginResponse? login = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(login, Is.Not.Null);
        return login!;
    }
}
