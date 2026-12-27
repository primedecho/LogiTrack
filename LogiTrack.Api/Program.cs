using LogiTrack.Api.Data;
using LogiTrack.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("LogiTrack")
    ?? "Data Source=App_Data/logitrack.db";

EnsureSqliteDirectoryExists(connectionString);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddDbContext<LogiTrackContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<OrderService>();

var app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    LogiTrackContext context = scope.ServiceProvider.GetRequiredService<LogiTrackContext>();
    context.Database.Migrate();
    DatabaseSeeder.Seed(context);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "LogiTrack API v1");
    });
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();

static void EnsureSqliteDirectoryExists(string connectionString)
{
    const string prefix = "Data Source=";
    if (!connectionString.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
    {
        return;
    }

    string dataSource = connectionString[prefix.Length..].Trim();
    string? directory = Path.GetDirectoryName(dataSource);
    if (!string.IsNullOrWhiteSpace(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

public partial class Program;
