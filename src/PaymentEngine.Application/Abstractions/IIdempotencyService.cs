using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Application.Abstractions;
public sealed record IdempotencyCachedResponse(int StatusCode, string Body);
public interface IIdempotencyService
{
    Task<IdempotencyCachedResponse?> GetCachedResponseAsync(string idempotencyKey);
    Task<bool> TryAcquireLockAsync(string idempotencyKey, string lockToken, TimeSpan expiry);
    Task ReleaseLockAsync(string idempotencyKey, string lockToken);
    Task CacheResponseAsync(string idempotencyKey, IdempotencyCachedResponse response, TimeSpan expiry);
}
