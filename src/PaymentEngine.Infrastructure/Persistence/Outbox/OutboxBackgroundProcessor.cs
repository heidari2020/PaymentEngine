using System.Collections.Concurrent;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentEngine.Core.Domain.Events;

namespace PaymentEngine.Infrastructure.Persistence.Outbox;

public sealed class OutboxBackgroundProcessor : BackgroundService
{
    private const int BatchSize = 20;
    private const int MaxRetries = 5;
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(2);

    private static readonly ConcurrentDictionary<string, Type?> EventTypeCache = new();

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxBackgroundProcessor> _logger;

    public OutboxBackgroundProcessor(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxBackgroundProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("OutboxBackgroundProcessor started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while processing outbox batch.");
            }

            await Task.Delay(PollingInterval, stoppingToken);
        }
    }

    public async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        var publishEndpoint = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var messages = await dbContext.OutboxMessages
            .FromSqlRaw(
                $"""
                 SELECT TOP ({BatchSize}) *
                 FROM OutboxMessages WITH (UPDLOCK, READPAST)
                 WHERE ProcessedOnUtc IS NULL AND RetryCount < {MaxRetries}
                 ORDER BY OccurredOnUtc
                 """)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        foreach (var message in messages)
        {
            try
            {
                var eventType = ResolveDomainEventType(message.Type);
                if (eventType is null)
                {
                    throw new InvalidOperationException($"Unknown domain event type: '{message.Type}'.");
                }

                var domainEvent = JsonSerializer.Deserialize(message.Content, eventType)
                    ?? throw new InvalidOperationException($"Failed to deserialize outboxMessage '{message.Id}'.");

                await publishEndpoint.Publish(domainEvent, eventType, ctx => ctx.MessageId = message.Id, cancellationToken);

                message.ProcessedOnUtc = DateTime.UtcNow;
                message.Error = null;

                _logger.LogInformation(
                    "Published outboxMessage {MessageId} ({EventType}) to RabbitMQ.",
                    message.Id,
                    message.Type);
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                message.Error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

                _logger.LogWarning(
                    ex,
                    "Failed to publish outboxMessage {MessageId} (Attempt {RetryCount}/{MaxRetries}).",
                    message.Id,
                    message.RetryCount,
                    MaxRetries);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Type? ResolveDomainEventType(string typeName)
    {
        return EventTypeCache.GetOrAdd(typeName, name =>
            typeof(IDomainEvent).Assembly
                .GetTypes()
                .FirstOrDefault(t => typeof(IDomainEvent).IsAssignableFrom(t) && !t.IsInterface && t.Name == name));
    }
}