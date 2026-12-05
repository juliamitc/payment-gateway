using System.Globalization;

using PaymentGateway.Api.Models;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests.Services;

public class PaymentsRepositoryTests
{
    [Fact]
    public void StoresPaymentsConcurrentlyWithoutLosingRecords()
    {
        var repository = new PaymentsRepository();

        var payments = Enumerable.Range(0, 100)
            .Select(_ => CreatePayment())
            .ToArray();

        Parallel.ForEach(payments, payment =>
        {
            repository.Add(payment);

            Assert.Same(payment, repository.Get(payment.Id));
        });

        foreach (var payment in payments)
        {
            Assert.Same(payment, repository.Get(payment.Id));
        }
    }

    [Fact]
    public void DoesNotOverwriteAnExistingPayment()
    {
        var repository = new PaymentsRepository();

        var originalPayment = CreatePayment();
        var duplicatePayment = CreatePayment(originalPayment.Id);

        repository.Add(originalPayment);

        Assert.Throws<InvalidOperationException>(
            () => repository.Add(duplicatePayment));

        Assert.Same(originalPayment,
            repository.Get(originalPayment.Id));
    }

    private static Payment CreatePayment(Guid? id = null)
    {
        var currencies = new[] { "GBP", "USD", "EUR" };
        var expiry = DateTime.UtcNow.AddYears(2);

        return new Payment
        {
            Id = id ?? Guid.NewGuid(),
            Status = Random.Shared.Next(2) == 0
                ? PaymentStatus.Authorized
                : PaymentStatus.Declined,
            CardNumberLastFour = Random.Shared.Next(0, 10000)
                .ToString("D4", CultureInfo.InvariantCulture),
            ExpiryMonth = expiry.Month,
            ExpiryYear = expiry.Year,
            Currency = currencies[Random.Shared.Next(currencies.Length)],
            Amount = Random.Shared.Next(1, 100000)
        };
    }
}