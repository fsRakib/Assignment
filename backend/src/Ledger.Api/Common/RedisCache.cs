using System.Text.Json;
using StackExchange.Redis;

namespace Ledger.Api.Common;

/// <summary>
/// Small read-through cache. Redis is an optimisation only: if it is unreachable every call
/// degrades to a cache miss, so the API keeps working straight from PostgreSQL.
/// Money-moving paths (payments, reversals, due) never read from here.
/// </summary>
public interface IReadCache
{
    Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl);
    Task InvalidateAsync(params string[] keys);
}

public class RedisReadCache(IConnectionMultiplexer redis, ILogger<RedisReadCache> logger) : IReadCache
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan ttl)
    {
        try
        {
            var cached = await redis.GetDatabase().StringGetAsync(key);
            if (cached.HasValue) return JsonSerializer.Deserialize<T>((string)cached!, Json)!;
        }
        catch (Exception ex) when (ex is RedisException or JsonException)
        {
            logger.LogWarning(ex, "Cache read failed for {Key}; falling back to the database", key);
        }

        var value = await factory();
        try
        {
            await redis.GetDatabase().StringSetAsync(key, JsonSerializer.Serialize(value, Json), ttl);
        }
        catch (RedisException ex)
        {
            logger.LogWarning(ex, "Cache write failed for {Key}", key);
        }
        return value;
    }

    public async Task InvalidateAsync(params string[] keys)
    {
        try
        {
            await redis.GetDatabase().KeyDeleteAsync(keys.Select(k => (RedisKey)k).ToArray());
        }
        catch (RedisException ex)
        {
            // Stale data is bounded by the TTL even if this fails.
            logger.LogWarning(ex, "Cache invalidation failed for {Keys}", string.Join(",", keys));
        }
    }
}

public static class CacheKeys
{
    public const string Programs = "ledger:programs:v1";
    public const string Branches = "ledger:branches:v1";
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
}
