using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using PaymentEngine.Application.Abstractions;

namespace PaymentEngine.Api.Middleware;

public class IdempotencyMiddleware
{
    private const string IdempotencyHeader = "Idempotency-Key";
    private const string CacheLookupHeader = "X-Cache-Lookup";
    private static readonly TimeSpan LockExpiry = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan CacheExpiry = TimeSpan.FromHours(24);

    private readonly RequestDelegate _next;

    public IdempotencyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IIdempotencyService idempotencyService,
        ILogger<IdempotencyMiddleware> logger)
    {
        if (!IsMutatingMethod(context.Request.Method))
        {
            await _next(context);
            return;
        }

        if (!TryGetIdempotencyKey(context, out var idempotencyKey))
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "A valid GUID Idempotency-Key header is required.");

            return;
        }

        var cachedResponse = await idempotencyService.GetCachedResponseAsync(idempotencyKey);
        if (cachedResponse is not null)
        {
            logger.LogInformation(
                "Idempotency cache HIT for key {Key}", idempotencyKey);

            context.Response.StatusCode = cachedResponse.StatusCode;
            context.Response.Headers[CacheLookupHeader] = "Hit";
            context.Response.ContentType = "application/json";

            await context.Response.WriteAsync(cachedResponse.Body);
            return;
        }


        var lockToken = Guid.NewGuid().ToString();
        var lockAcquired = await idempotencyService.TryAcquireLockAsync(
            idempotencyKey, lockToken, LockExpiry);

        if (!lockAcquired)
        {
            logger.LogWarning(
                "Idempotency lock NOT acquired for key {Key} — concurrent request",
                idempotencyKey);

            await WriteErrorAsync(
                context,
                StatusCodes.Status409Conflict,
                "Transaction currently being processed.");

            return;
        }

        try
        {
            await ProcessAndCacheAsync(
                context, idempotencyService, logger, idempotencyKey);
        }
        finally
        {
            await idempotencyService.ReleaseLockAsync(idempotencyKey, lockToken);
        }
    }

    // Private 

    private async Task ProcessAndCacheAsync(
        HttpContext context,
        IIdempotencyService idempotencyService,
        ILogger<IdempotencyMiddleware> logger,
        string idempotencyKey)
    {
        var originalBodyStream = context.Response.Body;

        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;

        try
        {
            await _next(context);

            buffer.Seek(0, SeekOrigin.Begin);
            var responseBody = await ReadStreamAsync(buffer);
            buffer.Seek(0, SeekOrigin.Begin);

            if (context.Response.StatusCode is >= 200 and < 300)
            {
                await idempotencyService.CacheResponseAsync(
                    idempotencyKey,
                    new IdempotencyCachedResponse(
                        context.Response.StatusCode,
                        responseBody),
                    CacheExpiry);

                logger.LogInformation(
                    "Idempotency cache STORED for key {Key}", idempotencyKey);
            }

            await buffer.CopyToAsync(originalBodyStream);
        }
        finally
        {
            context.Response.Body = originalBodyStream;
        }
    }

    private static bool IsMutatingMethod(string method)
        => HttpMethods.IsPost(method)
        || HttpMethods.IsPut(method)
        || HttpMethods.IsPatch(method)
        || HttpMethods.IsDelete(method);

    private static bool TryGetIdempotencyKey(HttpContext context, out string idempotencyKey)
    {
        idempotencyKey = string.Empty;

        if (!context.Request.Headers.TryGetValue(IdempotencyHeader, out var values))
            return false;

        var rawValue = values.FirstOrDefault();
        if (!Guid.TryParse(rawValue, out var parsed))
            return false;

        idempotencyKey = parsed.ToString();
        return true;
    }

    private static async Task<string> ReadStreamAsync(Stream stream)
    {
        using var reader = new StreamReader(
            stream,
            encoding: System.Text.Encoding.UTF8,
            detectEncodingFromByteOrderMarks: false,
            leaveOpen: true);

        return await reader.ReadToEndAsync();
    }

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        return context.Response.WriteAsJsonAsync(new { error = message });
    }
}