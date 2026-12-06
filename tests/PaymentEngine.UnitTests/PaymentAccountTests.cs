using FluentAssertions;
using PaymentEngine.Core.Domain.Entities;
using PaymentEngine.Core.Domain.Events;
using PaymentEngine.Core.Domain.Exceptions;
namespace PaymentEngine.UnitTests;
public class PaymentAccountTests
{
    [Fact]
    public void Debit_WhenAmountExceedsBalance_ShouldThrowInsufficientFundsException_AndNotRaiseEvent()
    {   // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m, "EUR");
        // Act
        var act = () => account.Debit(150m, "Invoice #101");
        // Assert
        act.Should().Throw<InsufficientFundsException>().WithMessage("Insufficient account balance.");
        account.Balance.Should().Be(100m);
        account.DomainEvents.Should().BeEmpty();
    }
    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void Debit_WhenAmountIsZeroOrNegative_ShouldThrowDomainException(decimal invalidAmount)
    {   // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m);
        // Act
        var act = () => account.Debit(invalidAmount);
        // Assert
        act.Should().Throw<DomainException>().WithMessage("Debit amount must be positive."); account.DomainEvents.Should().BeEmpty();
    }
    [Fact]
    public void Debit_WhenAmountIsValid_ShouldDecreaseBalance_AndRaiseAccountDebitedEvent()
    {  // Arrange
        var accountId = Guid.NewGuid(); var account = new PaymentAccount(accountId, "DE1234567890", 100m, "EUR");
        // Act
        account.Debit(40m, "Rent payment");
        // Assert
        account.Balance.Should().Be(60m);
        account.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<AccountDebitedEvent>().Which.Should().BeEquivalentTo(new { AccountId = accountId, Amount = 40m, Currency = "EUR", Reason = "Rent payment" });
    }
    [Fact]
    public void Credit_WhenAmountIsValid_ShouldIncreaseBalance_AndRaiseAccountCreditedEvent()
    {  // Arrange
        var accountId = Guid.NewGuid(); var account = new PaymentAccount(accountId, "DE1234567890", 100m, "EUR");
        // Act
        account.Credit(50m, "Refund");
        // Assert
        account.Balance.Should().Be(150m);
        account.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<AccountCreditedEvent>().Which.Should().BeEquivalentTo(new { AccountId = accountId, Amount = 50m, Currency = "EUR", Reason = "Refund" });
    }
    [Fact]
    public void ClearDomainEvents_ShouldRemoveAllEvents()
    {  // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m); account.Debit(20m);
        // Act
        account.ClearDomainEvents();
        // Assert
        account.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234567890")]
    [InlineData("DE12")]
    public void Constructor_WhenIbanIsInvalid_ShouldThrowDomainException(string invalidIban)
    {
        var act = () => new PaymentAccount(Guid.NewGuid(), invalidIban, 100m);
        // Assert
        act.Should().Throw<DomainException>().WithMessage("IBAN format is not valid.");
    }

}