using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LogiTrack.Api.Data;

public class LogiTrackContextFactory : IDesignTimeDbContextFactory<LogiTrackContext>
{
    public LogiTrackContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LogiTrackContext>()
            .UseSqlite("Data Source=App_Data/logitrack.db")
            .Options;

        return new LogiTrackContext(options);
    }
}
