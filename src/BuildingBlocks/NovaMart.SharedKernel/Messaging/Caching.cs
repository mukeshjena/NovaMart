namespace NovaMart.SharedKernel.Messaging;

// MARKER INTERFACE with data: "this query's answer may be cached".
public interface ICacheableQuery
{
    string CacheKey { get; }
    TimeSpan Ttl { get; }   // TTL = time to live; after it the entry disappears
}
