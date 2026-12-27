using LogiTrack.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace LogiTrack.Tests;

/// <summary>
/// Creates a unique SQLite file for one test and deletes it afterwards.
/// </summary>
internal sealed class IsolatedSqliteDatabase : IDisposable
{
    private readonly string _directory;

    public IsolatedSqliteDatabase()
    {
        _directory = Path.Combine(Path.GetTempPath(), "logitrack-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        DatabasePath = Path.Combine(_directory, "logitrack-test.db");
    }

    public string DatabasePath { get; }

    public LogiTrackContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<LogiTrackContext>()
            .UseSqlite($"Data Source={DatabasePath}")
            .Options;

        var context = new LogiTrackContext(options);
        context.Database.Migrate();
        return context;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // SQLite can keep a short-lived file lock after the last context is disposed.
        }
    }
}
