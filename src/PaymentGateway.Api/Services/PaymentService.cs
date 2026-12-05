using System.Globalization;

using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services;

public class PaymentService
{
    private readonly AcquiringBankClient _bankClient;
    private readonly PaymentsRepository _paymentsRepository;

    public PaymentService(
        AcquiringBankClient bankClient,
        PaymentsRepository paymentsRepository)
    {
        _bankClient = bankClient;
        _paymentsRepository = paymentsRepository;
    }

    public async Task<PostPaymentResponse> ProcessPaymentAsync(
        PostPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var bankRequest = new BankPaymentRequest
        {
            CardNumber = request.CardNumber!,
            ExpiryDate = string.Format(
                CultureInfo.InvariantCulture,
                "{0:D2}/{1:D4}",
                request.ExpiryMonth!.Value,
                request.ExpiryYear!.Value),
            Currency = request.Currency!,
            Amount = request.Amount!.Value,
            Cvv = request.Cvv!
        };

        var authorized = await _bankClient.AuthorizeAsync(
            bankRequest, cancellationToken);

        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            Status = authorized
                ? PaymentStatus.Authorized
                : PaymentStatus.Declined,
            CardNumberLastFour = bankRequest.CardNumber[^4..],
            ExpiryMonth = request.ExpiryMonth.Value,
            ExpiryYear = request.ExpiryYear.Value,
            Currency = bankRequest.Currency,
            Amount = bankRequest.Amount
        };

        _paymentsRepository.Add(payment);

        return payment;
    }
}