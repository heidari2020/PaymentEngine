using FluentAssertions;
using Microsoft.AspNetCore.Http;
using PaymentEngine.Api.Middleware;

namespace PaymentEngine.UnitTests;

public class CorrelationIdMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_WhenHeaderIsMissing_ShouldGenerateAndStoreCorrelationId()
    {
        // Arrange
        var context = new DefaultHttpContext();
        var nextCalled = false;
        var middleware = new CorrelationIdMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        nextCalled.Should().BeTrue();
        var correlationId = context.Items[CorrelationIdMiddleware.HeaderName] as string;
        correlationId.Should().NotBeNullOrWhiteSpace();
        Guid.TryParse(correlationId, out _).Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_WhenHeaderIsProvided_ShouldPreserveExistingCorrelationId()
    {
        // Arrange
        const string expectedId = "req-german-bank-98765";
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = expectedId;

        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        var correlationId = context.Items[CorrelationIdMiddleware.HeaderName] as string;
        correlationId.Should().Be(expectedId);
    }
}