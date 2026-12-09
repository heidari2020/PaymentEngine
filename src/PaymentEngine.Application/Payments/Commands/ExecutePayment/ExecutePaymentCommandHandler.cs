using MediatR;
using PaymentEngine.Application.Abstractions;
using PaymentEngine.Core.Domain.Exceptions;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Application.Payments.Commands.ExecutePayment;

public sealed class ExecutePaymentCommandHandler
    : IRequestHandler<ExecutePaymentCommand, ExecutePaymentResult>
{
    private readonly IPaymentAccountRepository _accountRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ExecutePaymentCommandHandler(
        IPaymentAccountRepository accountRepository,
        IUnitOfWork unitOfWork)
    {
        _accountRepository = accountRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<ExecutePaymentResult> Handle(
        ExecutePaymentCommand request,
        CancellationToken cancellationToken)
    {
        await _unitOfWork.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            var sender = await _accountRepository.GetByIbanAsync(request.FromAccount, cancellationToken)
                ?? throw new DomainException($"Sender account '{request.FromAccount}' not found.");

            var receiver = await _accountRepository.GetByIbanAsync(request.ToAccount, cancellationToken)
                ?? throw new DomainException($"Receiver account '{request.ToAccount}' not found.");

            if (sender.Id == receiver.Id)
                throw new DomainException("Sender and receiver accounts must be different.");

            sender.Debit(request.Amount, request.Reason);
            receiver.Credit(request.Amount, request.Reason);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return new ExecutePaymentResult(
                "Processed",
                sender.Iban,
                receiver.Iban,
                request.Amount,
                DateTime.UtcNow);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}