using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PaymentEngine.Core.Domain.Entities;
using PaymentEngine.Infrastructure.Persistence;

namespace PaymentEngine.UnitTests;

public class EfUnitOfWorkTests
{
    [Fact]
    public async Task SaveChangesAsync_WhenEntitiesHaveDomainEvents_ShouldPersistOutboxMessagesAndClearEvents()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        await using var dbContext = new PaymentDbContext(options);
        var unitOfWork = new EfUnitOfWork(dbContext);

        var sender = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 1000m, "EUR");
        var receiver = new PaymentAccount(Guid.NewGuid(), "DE0987654321", 500m, "EUR");

        dbContext.PaymentAccounts.AddRange(sender, receiver);
        await dbContext.SaveChangesAsync();

        // Act
        sender.Debit(100m, "RentTest");
        receiver.Credit(100m, "RentTest");
        await unitOfWork.SaveChangesAsync();

        // Assert
        sender.DomainEvents.Should().BeEmpty();
        receiver.DomainEvents.Should().BeEmpty();

        var outboxMessages = await dbContext.OutboxMessages.ToListAsync();
        outboxMessages.Should().HaveCount(2);
        outboxMessages.Should().Contain(m => m.Type == "AccountDebitedEvent" && m.ProcessedOnUtc == null);
        outboxMessages.Should().Contain(m => m.Type == "AccountCreditedEvent" && m.ProcessedOnUtc == null);

        var debitedPayload = JsonDocument.Parse(
            outboxMessages.Single(m => m.Type == "AccountDebitedEvent").Content);
        debitedPayload.RootElement.GetProperty("Amount").GetDecimal().Should().Be(100m);
    }
}