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