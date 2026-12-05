using System.Collections.Concurrent;

using PaymentGateway.Api.Models;

namespace PaymentGateway.Api.Services;

public class PaymentsRepository
{
    private readonly ConcurrentDictionary<Guid, Payment> _payments = new();

    public void Add(Payment payment)
    {
        if (!_payments.TryAdd(payment.Id, payment))
        {
            throw new InvalidOperationException(
                "A payment with the same ID already exists.");
        }
    }

    public Payment? Get(Guid id)
    {
        return _payments.TryGetValue(id, out var payment)
            ? payment
            : null;
    }
}