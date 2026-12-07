using PaymentEngine.Application.Abstractions;
using StackExchange.Redis;
using System;
using System.Text.Json;
using System.Threading.Tasks;

public class RedisIdempotencyService : IIdempotencyService
{
    private const string ResponsePrefix = "idempotency:response:";
    private const string LockPrefix = "idempotency:lock:";

    private readonly IDatabase _database;

    public RedisIdempotencyService(IConnectionMultiplexer redis)
    {
        _database = redis.GetDatabase();
    }

    public async Task<IdempotencyCachedResponse?> GetCachedResponseAsync(string idempotencyKey)
    {
        var value = await _database.StringGetAsync($"{ResponsePrefix}{idempotencyKey}");

        if (value.IsNullOrEmpty)
        {
            return null;
        }

        return JsonSerializer.Deserialize<IdempotencyCachedResponse>(value.ToString());
    }

    public Task<bool> TryAcquireLockAsync(string idempotencyKey, string lockToken, TimeSpan expiry)
        => _database.LockTakeAsync($"{LockPrefix}{idempotencyKey}", lockToken, expiry);

    public Task ReleaseLockAsync(string idempotencyKey, string lockToken)
        => _database.LockReleaseAsync($"{LockPrefix}{idempotencyKey}", lockToken);

    public Task CacheResponseAsync(string idempotencyKey, IdempotencyCachedResponse response, TimeSpan expiry)
    {
        var json = JsonSerializer.Serialize(response);
        return _database.StringSetAsync($"{ResponsePrefix}{idempotencyKey}", json, expiry);
    }
}