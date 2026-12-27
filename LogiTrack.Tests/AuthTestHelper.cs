using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using LogiTrack.Api.Dtos;
using Microsoft.IdentityModel.Tokens;

namespace LogiTrack.Tests;

internal static class AuthTestHelper
{
    internal const string ValidPassword = "Warehouse!2026";

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    internal static async Task RegisterAsync(HttpClient client, string username, string email)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Username = username,
            Email = email,
            Password = ValidPassword
        });
        Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Created));
    }

    internal static async Task<LoginResponse> LoginAsync(HttpClient client, string username, string password = ValidPassword)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            Username = username,
            Password = password
        });
        LoginResponse? login = await response.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.OK));
        Assert.That(login, Is.Not.Null);
        return login!;
    }

    internal static async Task AuthenticateAsUserAsync(HttpClient client, string username = "samir.ops")
    {
        await RegisterAsync(client, username, $"{username}@example.com");
        LoginResponse login = await LoginAsync(client, username);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
    }

    internal static async Task AuthenticateAsManagerAsync(HttpClient client)
    {
        LoginResponse login = await LoginAsync(
            client,
            LogiTrackApiFactory.TestManagerUsername,
            LogiTrackApiFactory.TestManagerPassword);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
    }

    internal static string CreateToken(
        DateTime expires,
        string? signingKey = null,
        string issuer = "LogiTrack",
        string audience = "LogiTrack.Api")
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey ?? LogiTrackApiFactory.TestJwtSigningKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
                new Claim(ClaimTypes.Role, "User")
            ],
            notBefore: expires.AddMinutes(-30),
            expires: expires,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
