using FluentAssertions;
using Moq;
using PaymentEngine.Application.Abstractions;
using PaymentEngine.Application.Payments.Queries.GetAccounts;
using PaymentEngine.Core.Domain.Entities;

namespace PaymentEngine.UnitTests;

public class GetAccountsQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenAccountsExist_ShouldReturnMappedAccountDtos()
    {
        // Arrange
        var accounts = new List<PaymentAccount>
        {
            new(Guid.NewGuid(), "DE1234567890", 1000m, "EUR"),
            new(Guid.NewGuid(), "DE0987654321", 500m, "EUR")
        };

        var repositoryMock = new Mock<IPaymentAccountRepository>();
        repositoryMock
            .Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(accounts);

        var handler = new GetAccountsQueryHandler(repositoryMock.Object);

        // Act
        var result = await handler.Handle(new GetAccountsQuery(), CancellationToken.None);

        // Assert
        result.Should().HaveCount(2);
        result[0].Iban.Should().Be("DE1234567890");
        result[0].Balance.Should().Be(1000m);
        result[1].Iban.Should().Be("DE0987654321");
        result[1].Balance.Should().Be(500m);
    }
}