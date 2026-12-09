using MediatR;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PaymentEngine.Application.Payments.Commands.ExecutePayment;
public sealed record ExecutePaymentCommand(
    string FromAccount,
    string ToAccount,
    decimal Amount,
    string Reason = "Payment transfer") : IRequest<ExecutePaymentResult>;

public sealed record ExecutePaymentResult(
    string Status,
    string FromAccount,
    string ToAccount,
    decimal Amount,
    DateTime ProcessedAtUtc);
