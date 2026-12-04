## Local development

### Prerequisites

- .NET 8 SDK
- Docker with Docker Compose

### Getting started

Restore the project dependencies:

```bash
dotnet restore
```

Start the bank simulator:

```bash
docker compose up -d
```

Build and run the API:

```bash
dotnet build
dotnet run --project src/PaymentGateway.Api
```

The Swagger UI is available at:

http://localhost:5067/swagger/index.html

### Running tests

```bash
dotnet test
```

### Stopping the application

Stop the API using `Ctrl+C` and shut down the bank simulator:

```bash
docker compose down
```

## Assumptions and design decisions

- I've assumed that a card is still valid during its expiry month, so it will only be considered expired once that month has passed.
- I've chosen GBP, USD and EUR as the three supported currencies, and expect currency codes to be uppercase.
- I've assumed that payment amounts must be greater than zero.
- I'm using strings for card numbers and CVVs to avoid losing leading zeros.
- I've kept the validation simple by using a custom validator, as I didn't think an external library was necessary for the current requirements.
