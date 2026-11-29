namespace ComplianceTracker.Application.Common
{
    // US-238: what one request has read already, so a read model that several parts of a page need (ComplianceQueries) is
    // read once. Scoped: it lives in one request (or one background job's scope) and is never shared between users or
    // requests. Saving empties it (IUnitOfWork, Q19), so what is read after a change is read again.
    public class RequestReadCache
    {
        private readonly Dictionary<object, object?> _read = [];

        public async Task<T?> GetOrReadAsync<T>(object key, Func<Task<T?>> read) where T : class
        {
            if (_read.TryGetValue(key, out var known))
            {
                return (T?)known;
            }

            var value = await read();
            _read[key] = value;
            return value;
        }

        public void Clear() => _read.Clear();
    }
}
