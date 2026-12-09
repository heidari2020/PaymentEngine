using MediatR;
using PaymentEngine.Application.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Application.Payments.Queries.GetAccounts;

public sealed record AccountDto(string Iban, decimal Balance, string Currency);

public sealed record GetAccountsQuery : IRequest<IReadOnlyList<AccountDto>>;

public sealed class GetAccountsQueryHandler : IRequestHandler<GetAccountsQuery, IReadOnlyList<AccountDto>>
{
    private readonly IPaymentAccountRepository _accountRepository;

    public GetAccountsQueryHandler(IPaymentAccountRepository accountRepository)
    {
        _accountRepository = accountRepository;
    }

    public async Task<IReadOnlyList<AccountDto>> Handle(
        GetAccountsQuery request,
        CancellationToken cancellationToken)
    {
        var accounts = await _accountRepository.GetAllAsync(cancellationToken);

        return accounts
            .Select(a => new AccountDto(a.Iban, a.Balance, a.Currency))
            .ToList();
    }
}
