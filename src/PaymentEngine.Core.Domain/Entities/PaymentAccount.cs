using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PaymentEngine.Core.Domain.Events;
using PaymentEngine.Core.Domain.Exceptions;

namespace PaymentEngine.Core.Domain.Entities;
public class PaymentAccount : IHasDomainEvents
{
    public Guid Id { get; private set; }
    public string Iban { get; private set; } = string.Empty;
    public decimal Balance { get; private set; }
    public string Currency { get; private set; } = "EUR";
    public byte[] RowVersion { get; private set; } = Array.Empty<byte>();
    private readonly List<IDomainEvent> _domainEvents = new();
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();
    private PaymentAccount() { }
    public PaymentAccount(Guid id, string iban, decimal initialBalance, string currency = "EUR")
    {
        if (id == Guid.Empty)
            throw new DomainException("Account ID cannot be empty.");
        if (!IsValidIban(iban))
            throw new DomainException("IBAN format is not valid.");
        if (initialBalance < 0)
            throw new DomainException("Initial balance cannot be negative.");
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            throw new DomainException("Currency must be a valid 3-letter ISO code.");

        Id = id;
        Iban = NormalizeIban(iban);
        Balance = initialBalance;
        Currency = currency.Trim().ToUpperInvariant();
    }
    public void Debit(decimal amount, string reason = "Payment transfer")
    {
        if (amount <= 0)
            throw new DomainException("Debit amount must be positive.");
        if (Balance - amount < 0)
            throw new InsufficientFundsException("Insufficient account balance.");
        Balance -= amount;
        _domainEvents.Add(new AccountDebitedEvent(Id, amount, Currency, reason, DateTime.UtcNow));
    }
    public void Credit(decimal amount, string reason = "Payment transfer")
    {
        if (amount <= 0)
            throw new DomainException("Credit amount must be positive.");
        Balance += amount;
        _domainEvents.Add(new AccountCreditedEvent(Id, amount, Currency, reason, DateTime.UtcNow));
    }
    public void ClearDomainEvents() => _domainEvents.Clear();
    private static bool IsValidIban(string iban)
    {
        if (string.IsNullOrWhiteSpace(iban))
            return false;

        var normalized = NormalizeIban(iban);
        return normalized.Length is >= 10 and <= 34
            && char.IsLetter(normalized[0])
            && char.IsLetter(normalized[1])
            && normalized[2..].All(char.IsLetterOrDigit);
    }
    private static string NormalizeIban(string iban) => iban.Trim().Replace(" ", string.Empty).ToUpperInvariant();
}