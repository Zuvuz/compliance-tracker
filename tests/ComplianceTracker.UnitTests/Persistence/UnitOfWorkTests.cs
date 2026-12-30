using ComplianceTracker.Application.Common;
using ComplianceTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ComplianceTracker.UnitTests.Persistence;

// Unit test of the real UnitOfWork (US-238 Q19): what is read after a change is read again. With nothing registered EF Core
// has nothing to send, so the context never opens its connection and no database is needed. Arrange / Act / Assert.
public class UnitOfWorkTests
{
    private sealed record Model(int Read);

    [Fact]
    public async Task Saving_empties_what_the_request_has_read()
    {
        // Port 1: were a connection opened after all, the test would fail and not wait for a server
        var options = new DbContextOptionsBuilder<ComplianceTrackerDbContext>().UseNpgsql("Host=127.0.0.1;Port=1;Timeout=1").Options;
        await using var db = new ComplianceTrackerDbContext(options);
        var cache = new RequestReadCache();
        var reads = 0;
        Task<Model?> ReadAsync() => cache.GetOrReadAsync("requirements", () => Task.FromResult<Model?>(new Model(++reads)));
        await ReadAsync();
        await ReadAsync();
        Assert.Equal(1, reads); // known before the save

        await new UnitOfWork(db, cache).SaveChangesAsync();

        Assert.Equal(2, (await ReadAsync())!.Read);
    }
}
