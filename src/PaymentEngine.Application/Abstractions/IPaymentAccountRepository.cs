using PaymentEngine.Core.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Application.Abstractions;
public interface IPaymentAccountRepository
{
    Task<PaymentAccount?> GetByIbanAsync(string iban, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PaymentAccount>> GetAllAsync(CancellationToken cancellationToken = default);
}
