using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Core.Domain.Events;
public sealed record AccountDebitedEvent(
    Guid AccountId,
    decimal Amount,
    string Currency,
    string Reason,
    DateTime OccurredAt) : IDomainEvent;
