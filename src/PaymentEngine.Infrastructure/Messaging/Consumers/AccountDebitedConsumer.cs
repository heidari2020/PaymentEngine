using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PaymentEngine.Core.Domain.Events;
using PaymentEngine.Infrastructure.Persistence;
using PaymentEngine.Infrastructure.Persistence.Inbox;

namespace PaymentEngine.Infrastructure.Messaging.Consumers;

public sealed class AccountDebitedConsumer : IConsumer<AccountDebitedEvent>
{
    private readonly PaymentDbContext _dbContext;
    private readonly ILogger<AccountDebitedConsumer> _logger;

    public AccountDebitedConsumer(
        PaymentDbContext dbContext,
        ILogger<AccountDebitedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<AccountDebitedEvent> context)
    {
        var messageId = context.MessageId ?? Guid.NewGuid();
        const string consumerName = nameof(AccountDebitedConsumer);

        var alreadyProcessed = await _dbContext.InboxMessages
            .AnyAsync(i => i.MessageId == messageId && i.ConsumerName == consumerName, context.CancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogWarning(
                "Duplicate message {MessageId} ignored by {Consumer}.",
                messageId,
                consumerName);
            return;
        }

        // Simulate errors for testing
        if (context.Message.Reason.Contains("simulate-fail", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError(
                "Simulated failure while consuming message {MessageId} for account {AccountId}.",
                messageId,
                context.Message.AccountId);

            throw new InvalidOperationException("Simulated consumer failure to verify retry.");
        }

        _logger.LogInformation(
            "Consumed AccountDebitedEvent: AccountId={AccountId}, Amount={Amount} {Currency}, Reason={Reason}",
            context.Message.AccountId,
            context.Message.Amount,
            context.Message.Currency,
            context.Message.Reason);

        _dbContext.InboxMessages.Add(new InboxMessage
        {
            MessageId = messageId,
            ConsumerName = consumerName,
            ProcessedOnUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(context.CancellationToken);
    }
}