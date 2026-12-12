using FluentAssertions;
using PaymentEngine.Core.Domain.Entities;
using PaymentEngine.Core.Domain.Events;
using PaymentEngine.Core.Domain.Exceptions;

namespace PaymentEngine.UnitTests;

public class PaymentAccountTests
{
    #region Constructor Tests

    [Fact]
    public void Constructor_WhenParametersAreValid_ShouldInitializePropertiesCorrectly()
    {
        // Arrange
        var id = Guid.NewGuid();
        const string iban = "DE89370400440532013000";
        const decimal initialBalance = 250.75m;

        // Act
        var account = new PaymentAccount(id, iban, initialBalance, "EUR");

        // Assert
        account.Id.Should().Be(id);
        account.Iban.Should().Be(iban);
        account.Balance.Should().Be(initialBalance);
        account.Currency.Should().Be("EUR");
        account.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_WhenCurrencyIsOmitted_ShouldDefaultToEur()
    {
        // Act
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m);

        // Assert
        account.Currency.Should().Be("EUR");
    }

    [Fact]
    public void Constructor_WhenInitialBalanceIsZero_ShouldSucceed()
    {
        // Act
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 0m);

        // Assert
        account.Balance.Should().Be(0m);
        account.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-100)]
    public void Constructor_WhenInitialBalanceIsNegative_ShouldThrowDomainException(decimal negativeBalance)
    {
        // Act
        var act = () => new PaymentAccount(Guid.NewGuid(), "DE1234567890", negativeBalance);

        // Assert
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1234567890")]
    [InlineData("DE12")]
    public void Constructor_WhenIbanIsInvalid_ShouldThrowDomainException(string invalidIban)
    {
        // Act
        var act = () => new PaymentAccount(Guid.NewGuid(), invalidIban, 100m);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("IBAN format is not valid.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("EU")]
    [InlineData("EURO")]
    public void Constructor_WhenCurrencyIsInvalid_ShouldThrowDomainException(string invalidCurrency)
    {
        // Act
        var act = () => new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m, invalidCurrency);

        // Assert
        act.Should().Throw<DomainException>();
    }

    #endregion

    #region Debit Tests

    [Fact]
    public void Debit_WhenAmountExceedsBalance_ShouldThrowInsufficientFundsException_AndNotRaiseEvent()
    {
        // Arrange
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
    {
        // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m);

        // Act
        var act = () => account.Debit(invalidAmount);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("Debit amount must be positive.");
        account.Balance.Should().Be(100m);
        account.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Debit_WhenAmountEqualsExactBalance_ShouldReduceBalanceToZero_AndRaiseEvent()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var account = new PaymentAccount(accountId, "DE1234567890", 100m, "EUR");

        // Act
        account.Debit(100m, "Full withdrawal");

        // Assert
        account.Balance.Should().Be(0m);
        var domainEvent = account.DomainEvents.Should().ContainSingle().Which;
        var debitedEvent = Assert.IsType<AccountDebitedEvent>(domainEvent);
        debitedEvent.AccountId.Should().Be(accountId);
        debitedEvent.Amount.Should().Be(100m);
    }

    [Fact]
    public void Debit_WhenAmountIsValid_ShouldDecreaseBalance_AndRaiseAccountDebitedEvent()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var account = new PaymentAccount(accountId, "DE1234567890", 100.50m, "EUR");

        // Act
        account.Debit(40.25m, "Rent payment");

        // Assert
        account.Balance.Should().Be(60.25m);
        var domainEvent = account.DomainEvents.Should().ContainSingle().Which;
        var debitedEvent = Assert.IsType<AccountDebitedEvent>(domainEvent);
        debitedEvent.AccountId.Should().Be(accountId);
        debitedEvent.Amount.Should().Be(40.25m);
        debitedEvent.Currency.Should().Be("EUR");
        debitedEvent.Reason.Should().Be("Rent payment");
    }

    #endregion

    #region Credit Tests

    [Theory]
    [InlineData(0)]
    [InlineData(-25)]
    public void Credit_WhenAmountIsZeroOrNegative_ShouldThrowDomainException_AndNotRaiseEvent(decimal invalidAmount)
    {
        // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m);

        // Act
        var act = () => account.Credit(invalidAmount, "Invalid top-up");

        // Assert
        act.Should().Throw<DomainException>();
        account.Balance.Should().Be(100m);
        account.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Credit_WhenBalanceIsZero_ShouldIncreaseBalance_AndRaiseEvent()
    {
        // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 0m, "EUR");

        // Act
        account.Credit(75.50m, "Initial deposit");

        // Assert
        account.Balance.Should().Be(75.50m);
        var domainEvent = account.DomainEvents.Should().ContainSingle().Which;
        Assert.IsType<AccountCreditedEvent>(domainEvent);
    }

    [Fact]
    public void Credit_WhenAmountIsValid_ShouldIncreaseBalance_AndRaiseAccountCreditedEvent()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var account = new PaymentAccount(accountId, "DE1234567890", 100m, "EUR");

        // Act
        account.Credit(50m, "Refund");

        // Assert
        account.Balance.Should().Be(150m);
        var domainEvent = account.DomainEvents.Should().ContainSingle().Which;
        var creditedEvent = Assert.IsType<AccountCreditedEvent>(domainEvent);
        creditedEvent.AccountId.Should().Be(accountId);
        creditedEvent.Amount.Should().Be(50m);
        creditedEvent.Currency.Should().Be("EUR");
        creditedEvent.Reason.Should().Be("Refund");
    }

    #endregion

    #region Domain Events Lifecycle Tests

    [Fact]
    public void MultipleOperations_ShouldCalculateFinalBalance_AndPreserveEventOrder()
    {
        // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 200m, "EUR");

        // Act
        account.Credit(50m, "Salary bonus");
        account.Debit(80m, "Utility bill");
        account.Debit(20m, "Groceries");

        // Assert
        account.Balance.Should().Be(150m);
        account.DomainEvents.Should().HaveCount(3);
        var events = account.DomainEvents.ToList();
        Assert.IsType<AccountCreditedEvent>(events[0]);
        Assert.IsType<AccountDebitedEvent>(events[1]);
        Assert.IsType<AccountDebitedEvent>(events[2]);
    }

    [Fact]
    public void FailedOperationAfterValidOperation_ShouldNotRollbackPreviousValidState()
    {
        // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m, "EUR");
        account.Credit(50m, "Deposit");

        // Act
        var act = () => account.Debit(500m, "Overdraft attempt");

        // Assert
        act.Should().Throw<InsufficientFundsException>();
        account.Balance.Should().Be(150m);
        var domainEvent = account.DomainEvents.Should().ContainSingle().Which;
        Assert.IsType<AccountCreditedEvent>(domainEvent);
    }

    [Fact]
    public void ClearDomainEvents_ShouldRemoveAllEvents_AndAllowRecordingNewOnesLater()
    {
        // Arrange
        var account = new PaymentAccount(Guid.NewGuid(), "DE1234567890", 100m);
        account.Debit(20m, "First");

        // Act
        account.ClearDomainEvents();
        account.DomainEvents.Should().BeEmpty();

        account.Credit(10m, "Second");

        // Assert
   
        var domainEvent = account.DomainEvents.Should().ContainSingle().Which;
        Assert.IsType<AccountCreditedEvent>(domainEvent);
    }

    #endregion
}