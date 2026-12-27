using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LogiTrack.Tests;

internal sealed class LogiTrackApiFactory : WebApplicationFactory<Program>
{
    internal const string TestJwtSigningKey = "LogiTrackTestSigningKey_AtLeast32Chars!";
    internal const string TestManagerUsername = "manager.ops";
    internal const string TestManagerEmail = "manager.ops@example.com";
    internal const string TestManagerPassword = "Warehouse!2026";

    private readonly string _directory;
    private readonly int _cacheDurationSeconds;

    public LogiTrackApiFactory(int cacheDurationSeconds = 30)
    {
        _directory = Path.Combine(Path.GetTempPath(), "logitrack-api-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        DatabasePath = Path.Combine(_directory, "logitrack-api.db");
        _cacheDurationSeconds = cacheDurationSeconds;
    }

    public string DatabasePath { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:LogiTrack", $"Data Source={DatabasePath}");
        builder.UseSetting("Jwt:Issuer", "LogiTrack");
        builder.UseSetting("Jwt:Audience", "LogiTrack.Api");
        builder.UseSetting("Jwt:SigningKey", TestJwtSigningKey);
        builder.UseSetting("Jwt:ExpiresMinutes", "60");
        builder.UseSetting("Manager:Username", TestManagerUsername);
        builder.UseSetting("Manager:Email", TestManagerEmail);
        builder.UseSetting("Manager:Password", TestManagerPassword);
        builder.UseSetting("InventoryCache:DurationSeconds", _cacheDurationSeconds.ToString());
        builder.UseEnvironment("Development");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }
}
