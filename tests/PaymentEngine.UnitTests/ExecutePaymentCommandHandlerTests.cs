using System.Data;
using FluentAssertions;
using Moq;
using PaymentEngine.Application.Abstractions;
using PaymentEngine.Application.Payments.Commands.ExecutePayment;
using PaymentEngine.Core.Domain.Entities;
using PaymentEngine.Core.Domain.Exceptions;

namespace PaymentEngine.UnitTests;

public class ExecutePaymentCommandHandlerTests
{
    private const string DefaultSenderIban = "DE1234567890";
    private const string DefaultReceiverIban = "DE0987654321";

    private readonly Mock<IPaymentAccountRepository> _accountRepositoryMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly ExecutePaymentCommandHandler _handler;

    public ExecutePaymentCommandHandlerTests()
    {
        _handler = new ExecutePaymentCommandHandler(
            _accountRepositoryMock.Object,
            _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task Handle_WhenAccountsExistAndBalanceIsSufficient_ShouldTransferFundsAndCommitTransaction()
    {
        // Arrange
        var sender = CreateAccount(DefaultSenderIban, balance: 1000m);
        var receiver = CreateAccount(DefaultReceiverIban, balance: 500m);
        var command = new ExecutePaymentCommand(DefaultSenderIban, DefaultReceiverIban, 100m, "Invoice #1");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        sender.Balance.Should().Be(900m);
        receiver.Balance.Should().Be(600m);
        result.Status.Should().Be("Processed");
        result.Amount.Should().Be(100m);

        _unitOfWorkMock.Verify(u => u.BeginTransactionAsync(IsolationLevel.ReadCommitted, It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenSenderHasInsufficientFunds_ShouldRollbackAndThrowInsufficientFundsException()
    {
        // Arrange
        var sender = CreateAccount(DefaultSenderIban, balance: 100m);
        var receiver = CreateAccount(DefaultReceiverIban, balance: 500m);
        var command = new ExecutePaymentCommand(DefaultSenderIban, DefaultReceiverIban, 5000m);

        // Act
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InsufficientFundsException>();
        sender.Balance.Should().Be(100m);
        receiver.Balance.Should().Be(500m);

        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenReceiverAccountDoesNotExist_ShouldRollbackAndThrowDomainException()
    {
        // Arrange
        CreateAccount(DefaultSenderIban, balance: 1000m);
        var command = new ExecutePaymentCommand(DefaultSenderIban, "DE9999999999", 100m);

        // Act
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<DomainException>();
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenSenderAndReceiverAreSame_ShouldRollbackAndThrowDomainException()
    {
        // Arrange
        CreateAccount(DefaultSenderIban, balance: 1000m);
        var command = new ExecutePaymentCommand(DefaultSenderIban, DefaultSenderIban, 100m);

        // Act
        var act = () => _handler.Handle(command, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<DomainException>();
        _unitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(u => u.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private PaymentAccount CreateAccount(
        string iban,
        decimal balance = 1000m,
        string currency = "EUR")
    {
        var account = new PaymentAccount(Guid.NewGuid(), iban, balance, currency);

        _accountRepositoryMock
            .Setup(r => r.GetByIbanAsync(iban, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);

        return account;
    }
}