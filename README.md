# Payment Gateway

A .NET 8 payment gateway built for the Checkout.com engineering assessment.

## Local development

### Prerequisites

- .NET 8 SDK
- Docker with Docker Compose

### Getting started

```bash
dotnet dev-certs https --trust
docker compose up -d
dotnet run --project src/PaymentGateway.Api
```

On Linux, the HTTPS development certificate may need to be trusted manually.

Swagger: https://localhost:7092/swagger/index.html

## API

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/payments` | Process a payment |
| GET | `/api/payments/{id}` | Retrieve a payment |
| GET | `/health` | Gateway liveness check |

### Example request

```json
{
    "cardNumber": "2222405343248877",
    "expiryMonth": 12,
    "expiryYear": 2030,
    "currency": "GBP",
    "amount": 1050,
    "cvv": "007"
}
```

The bank simulator determines the outcome based on the last digit of the card number:

- Odd: authorized.
- Even (excluding zero): declined.
- Zero: bank unavailable.

Both authorized and declined payments return HTTP 201 and can be retrieved using the URL in the `Location` header.

Invalid payment requests return HTTP 400 with a `Rejected` status and are not forwarded to the bank.

## Tests

```bash
dotnet test
```

The automated tests use simulated bank responses and do not require Docker.

## Assumptions and design decisions

- Cards remain valid until the end of their expiry month.
- Supported currencies are GBP, USD and EUR, using uppercase codes.
- Amounts must be positive integers in minor currency units.
- Numeric fields must be JSON integers. Card numbers and CVVs are strings to preserve leading zeros.
- Only the last four digits of the card number are stored. Sensitive card details are not included in application logs.
- I've used a `ConcurrentDictionary` for thread-safe, in-memory payment storage and efficient lookups by ID.
- Bank requests have a five-second timeout. I've avoided automatic retries because the original payment may have been processed even if no response was received.
- Bank communication failures are treated separately from payment declines, as the actual payment outcome may be unknown.
- The health endpoint checks the gateway itself, not the acquiring bank.

## Limitations

Payment records are lost on restart and are not shared across application instances.

Idempotency and payment reconciliation are outside the current implementation but would be essential for production use.