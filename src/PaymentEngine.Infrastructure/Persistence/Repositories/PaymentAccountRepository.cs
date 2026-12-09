using Microsoft.EntityFrameworkCore;
using PaymentEngine.Application.Abstractions;
using PaymentEngine.Core.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Infrastructure.Persistence.Repositories;

public sealed class PaymentAccountRepository : IPaymentAccountRepository
{
    private readonly PaymentDbContext _dbContext;

    public PaymentAccountRepository(PaymentDbContext dbContext)
    {
        _dbContext = dbContext;
    }
    public Task<PaymentAccount?> GetByIbanAsync(string iban, CancellationToken cancellationToken = default)
    {
        var normalized = iban.Trim().Replace(" ", string.Empty).ToUpperInvariant();
        return _dbContext.PaymentAccounts
            .FirstOrDefaultAsync(a => a.Iban == normalized, cancellationToken);
    }
    public async Task<IReadOnlyList<PaymentAccount>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.PaymentAccounts
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }
}