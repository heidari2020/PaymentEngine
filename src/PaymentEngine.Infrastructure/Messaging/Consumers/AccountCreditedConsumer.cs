using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PaymentEngine.Core.Domain.Events;
using PaymentEngine.Infrastructure.Persistence;
using PaymentEngine.Infrastructure.Persistence.Inbox;

namespace PaymentEngine.Infrastructure.Messaging.Consumers;

public sealed class AccountCreditedConsumer : IConsumer<AccountCreditedEvent>
{
    private readonly PaymentDbContext _dbContext;
    private readonly ILogger<AccountCreditedConsumer> _logger;

    public AccountCreditedConsumer(
        PaymentDbContext dbContext,
        ILogger<AccountCreditedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<AccountCreditedEvent> context)
    {
        var messageId = context.MessageId ?? Guid.NewGuid();
        const string consumerName = nameof(AccountCreditedConsumer);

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

        _logger.LogInformation(
            "Consumed AccountCreditedEvent: AccountId={AccountId}, Amount={Amount} {Currency}, Reason={Reason}",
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