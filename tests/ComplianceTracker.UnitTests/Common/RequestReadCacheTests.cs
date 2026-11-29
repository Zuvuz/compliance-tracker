using ComplianceTracker.Application.Common;

namespace ComplianceTracker.UnitTests.Common;

// Edge-case unit tests of US-238: what one request has read is read once (Q18), and saving reads it again (Q19). The keys
// are those of ComplianceQueries: (what, organisation, project). Arrange / Act / Assert.
public class RequestReadCacheTests
{
    private static readonly Guid Acme = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();
    private static readonly Guid Portal = Guid.NewGuid();
    private static readonly Guid Shop = Guid.NewGuid();

    private sealed record Model(int Read);

    private sealed class Reader
    {
        public int Reads { get; private set; }

        public Task<Model?> ReadAsync()
        {
            Reads++;
            return Task.FromResult<Model?>(new Model(Reads));
        }

        public Task<Model?> NothingAsync()
        {
            Reads++;
            return Task.FromResult<Model?>(null);
        }
    }

    private static (string, Guid, Guid) Key(Guid organization, Guid project) => ("ProjectCompliance", organization, project);

    [Fact]
    public async Task The_same_project_in_one_request_is_read_once()
    {
        var cache = new RequestReadCache();
        var reader = new Reader();

        var first = await cache.GetOrReadAsync(Key(Acme, Portal), reader.ReadAsync);
        var second = await cache.GetOrReadAsync(Key(Acme, Portal), reader.ReadAsync);

        Assert.Equal(1, reader.Reads);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task Another_project_is_read_on_its_own()
    {
        var cache = new RequestReadCache();
        var reader = new Reader();

        await cache.GetOrReadAsync(Key(Acme, Portal), reader.ReadAsync);
        var shop = await cache.GetOrReadAsync(Key(Acme, Shop), reader.ReadAsync);

        Assert.Equal(2, reader.Reads);
        Assert.Equal(2, shop!.Read);
    }

    [Fact]
    public async Task The_same_project_id_in_another_organisation_is_never_shared()
    {
        var cache = new RequestReadCache();
        var reader = new Reader();

        var mine = await cache.GetOrReadAsync(Key(Acme, Portal), reader.ReadAsync);
        var theirs = await cache.GetOrReadAsync(Key(Other, Portal), reader.ReadAsync);

        Assert.Equal(2, reader.Reads);
        Assert.NotSame(mine, theirs);
    }

    [Fact]
    public async Task After_a_save_it_is_read_again()
    {
        var cache = new RequestReadCache();
        var reader = new Reader();
        await cache.GetOrReadAsync(Key(Acme, Portal), reader.ReadAsync);

        cache.Clear();
        var after = await cache.GetOrReadAsync(Key(Acme, Portal), reader.ReadAsync);

        Assert.Equal(2, reader.Reads);
        Assert.Equal(2, after!.Read);
    }

    // Another organisation's project is null; that answer is kept too, so it is not looked up again in the same request
    [Fact]
    public async Task A_project_that_is_not_found_is_not_looked_up_again()
    {
        var cache = new RequestReadCache();
        var reader = new Reader();

        Assert.Null(await cache.GetOrReadAsync(Key(Acme, Portal), reader.NothingAsync));
        Assert.Null(await cache.GetOrReadAsync(Key(Acme, Portal), reader.NothingAsync));
        Assert.Equal(1, reader.Reads);
    }
}
