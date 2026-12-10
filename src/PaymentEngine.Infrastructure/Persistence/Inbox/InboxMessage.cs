using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Infrastructure.Persistence.Inbox;
public sealed class InboxMessage
{
    public Guid MessageId { get; init; }
    public string ConsumerName { get; init; } = string.Empty;
    public DateTime ProcessedOnUtc { get; init; }
}