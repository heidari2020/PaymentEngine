using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using PaymentEngine.Core.Domain.Events;
using PaymentEngine.Infrastructure.Messaging.Consumers;
using PaymentEngine.Infrastructure.Persistence;
using PaymentEngine.Infrastructure.Persistence.Inbox;

namespace PaymentEngine.UnitTests;

public class AccountDebitedConsumerTests
{
    [Fact]
    public async Task Consume_WhenMessageIsNew_ShouldProcessAndRecordInInbox()
    {
        // Arrange
        await using var dbContext = CreateInMemoryDbContext();
        var loggerMock = new Mock<ILogger<AccountDebitedConsumer>>();
        var consumer = new AccountDebitedConsumer(dbContext, loggerMock.Object);

        var messageId = Guid.NewGuid();
        var domainEvent = new AccountDebitedEvent(Guid.NewGuid(), 50m, "EUR", "Rent", DateTime.UtcNow);
        var contextMock = CreateConsumeContextMock(messageId, domainEvent);

        // Act
        await consumer.Consume(contextMock.Object);

        // Assert
        var inboxEntries = await dbContext.InboxMessages.ToListAsync();
        inboxEntries.Should().ContainSingle();
        inboxEntries[0].MessageId.Should().Be(messageId);
        inboxEntries[0].ConsumerName.Should().Be(nameof(AccountDebitedConsumer));
    }

    [Fact]
    public async Task Consume_WhenMessageWasAlreadyProcessed_ShouldIgnoreDuplicateMessage()
    {
        // Arrange
        await using var dbContext = CreateInMemoryDbContext();
        var messageId = Guid.NewGuid();

        dbContext.InboxMessages.Add(new InboxMessage
        {
            MessageId = messageId,
            ConsumerName = nameof(AccountDebitedConsumer),
            ProcessedOnUtc = DateTime.UtcNow.AddMinutes(-1)
        });
        await dbContext.SaveChangesAsync();

        var loggerMock = new Mock<ILogger<AccountDebitedConsumer>>();
        var consumer = new AccountDebitedConsumer(dbContext, loggerMock.Object);

        var domainEvent = new AccountDebitedEvent(Guid.NewGuid(), 50m, "EUR", "Rent", DateTime.UtcNow);
        var contextMock = CreateConsumeContextMock(messageId, domainEvent);

        // Act
        await consumer.Consume(contextMock.Object);

        // Assert
        var count = await dbContext.InboxMessages.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task Consume_WhenProcessingFails_ShouldThrowAndNotRecordInInbox()
    {
        // Arrange
        await using var dbContext = CreateInMemoryDbContext();
        var loggerMock = new Mock<ILogger<AccountDebitedConsumer>>();
        var consumer = new AccountDebitedConsumer(dbContext, loggerMock.Object);

        var messageId = Guid.NewGuid();
        var domainEvent = new AccountDebitedEvent(Guid.NewGuid(), 50m, "EUR", "simulate-fail", DateTime.UtcNow);
        var contextMock = CreateConsumeContextMock(messageId, domainEvent);

        // Act
        var act = () => consumer.Consume(contextMock.Object);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        (await dbContext.InboxMessages.AnyAsync()).Should().BeFalse();
    }

    private static PaymentDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new PaymentDbContext(options);
    }

    private static Mock<ConsumeContext<AccountDebitedEvent>> CreateConsumeContextMock(
        Guid messageId,
        AccountDebitedEvent message)
    {
        var mock = new Mock<ConsumeContext<AccountDebitedEvent>>();
        mock.Setup(c => c.MessageId).Returns(messageId);
        mock.Setup(c => c.Message).Returns(message);
        mock.Setup(c => c.CancellationToken).Returns(CancellationToken.None);
        return mock;
    }
}