using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using PaymentEngine.Api.Middleware;
using PaymentEngine.Application.Abstractions;

namespace PaymentEngine.UnitTests;

public class IdempotencyMiddlewareTests
{
    private readonly Mock<IIdempotencyService> _idempotencyServiceMock = new();
    private readonly Mock<ILogger<IdempotencyMiddleware>> _loggerMock = new();

    [Fact]
    public async Task InvokeAsync_WhenIdempotencyKeyIsMissing_ShouldReturn400BadRequest()
    {
        // Arrange
        var nextCalled = false;
        var middleware = new IdempotencyMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Response.Body = new MemoryStream();

        // Act
        await middleware.InvokeAsync(context, _idempotencyServiceMock.Object, _loggerMock.Object);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task InvokeAsync_WhenResponseIsCached_ShouldReturnCachedResponseWithHitHeader()
    {
        // Arrange
        var key = Guid.NewGuid().ToString();
        var cached = new IdempotencyCachedResponse(StatusCodes.Status200OK, "{\"status\":\"Processed\"}");

        _idempotencyServiceMock
            .Setup(s => s.GetCachedResponseAsync(key))
            .ReturnsAsync(cached);

        var nextCalled = false;
        var middleware = new IdempotencyMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Headers["Idempotency-Key"] = key;
        context.Response.Body = new MemoryStream();

        // Act
        await middleware.InvokeAsync(context, _idempotencyServiceMock.Object, _loggerMock.Object);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        context.Response.Headers["X-Cache-Lookup"].ToString().Should().Be("Hit");
        nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task InvokeAsync_WhenLockCannotBeAcquired_ShouldReturn409Conflict()
    {
        // Arrange
        var key = Guid.NewGuid().ToString();

        _idempotencyServiceMock
            .Setup(s => s.GetCachedResponseAsync(key))
            .ReturnsAsync((IdempotencyCachedResponse?)null);

        _idempotencyServiceMock
            .Setup(s => s.TryAcquireLockAsync(key, It.IsAny<string>(), It.IsAny<TimeSpan>()))
            .ReturnsAsync(false);

        var nextCalled = false;
        var middleware = new IdempotencyMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Headers["Idempotency-Key"] = key;
        context.Response.Body = new MemoryStream();

        // Act
        await middleware.InvokeAsync(context, _idempotencyServiceMock.Object, _loggerMock.Object);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task InvokeAsync_WhenNewRequestSucceeds_ShouldCacheResponseAndReleaseLock()
    {
        // Arrange
        var key = Guid.NewGuid().ToString();

        _idempotencyServiceMock
            .Setup(s => s.GetCachedResponseAsync(key))
            .ReturnsAsync((IdempotencyCachedResponse?)null);

        _idempotencyServiceMock
            .Setup(s => s.TryAcquireLockAsync(key, It.IsAny<string>(), It.IsAny<TimeSpan>()))
            .ReturnsAsync(true);

        var middleware = new IdempotencyMiddleware(async ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            await ctx.Response.WriteAsync("{\"status\":\"Processed\"}");
        });

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Headers["Idempotency-Key"] = key;
        context.Response.Body = new MemoryStream();

        // Act
        await middleware.InvokeAsync(context, _idempotencyServiceMock.Object, _loggerMock.Object);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        _idempotencyServiceMock.Verify(
            s => s.CacheResponseAsync(key, It.IsAny<IdempotencyCachedResponse>(), It.IsAny<TimeSpan>()),
            Times.Once);
        _idempotencyServiceMock.Verify(
            s => s.ReleaseLockAsync(key, It.IsAny<string>()),
            Times.Once);
    }
}