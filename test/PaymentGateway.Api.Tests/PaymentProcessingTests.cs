using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests;

public class PaymentProcessingTests
{
    [Theory]
    [InlineData(true, "Authorized")]
    [InlineData(false, "Declined")]
    public async Task ProcessesAndStoresPayment(
        bool authorized, string expectedStatus)
    {
        var request = CreateRequest();
        var bankHandler = new StubBankHandler(
            HttpStatusCode.OK, authorized);

        using var factory = CreateFactory(bankHandler);
        using var client = CreateClient(factory);

        using var response = await client.PostAsJsonAsync(
            "/api/Payments", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(1, bankHandler.RequestCount);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var payment = json.RootElement;

        Assert.Equal(expectedStatus,
            payment.GetProperty("status").GetString());

        Assert.Equal(request.CardNumber![^4..],
            payment.GetProperty("cardNumberLastFour").GetString());

        Assert.Equal(request.ExpiryMonth,
            payment.GetProperty("expiryMonth").GetInt32());

        Assert.Equal(request.ExpiryYear,
            payment.GetProperty("expiryYear").GetInt32());

        Assert.Equal(request.Amount,
            payment.GetProperty("amount").GetInt32());

        Assert.Equal(request.Currency,
            payment.GetProperty("currency").GetString());

        Assert.False(payment.TryGetProperty("cardNumber", out _));
        Assert.False(payment.TryGetProperty("cvv", out _));

        Assert.NotNull(response.Headers.Location);

        using var getResponse = await client.GetAsync(
            response.Headers.Location!);

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var storedPayment = await getResponse.Content
            .ReadFromJsonAsync<GetPaymentResponse>();

        Assert.NotNull(storedPayment);

        Assert.Equal(payment.GetProperty("id").GetGuid(),
            storedPayment!.Id);

        Assert.Equal(expectedStatus,
            storedPayment.Status.ToString());

        Assert.Equal(request.Amount, storedPayment.Amount);
        Assert.Equal(request.Currency, storedPayment.Currency);
        Assert.Equal(request.ExpiryMonth, storedPayment.ExpiryMonth);
        Assert.Equal(request.ExpiryYear, storedPayment.ExpiryYear);

        Assert.Equal(request.CardNumber![^4..],
            storedPayment.CardNumberLastFour);

        using var storedJson = JsonDocument.Parse(
            await getResponse.Content.ReadAsStringAsync());

        Assert.False(
            storedJson.RootElement.TryGetProperty("cardNumber", out _));

        Assert.False(
            storedJson.RootElement.TryGetProperty("cvv", out _));
    }

    [Fact]
    public async Task RejectsInvalidPaymentWithoutCallingBank()
    {
        var request = CreateRequest();
        request.Amount = -request.Amount!.Value;

        var bankHandler = new StubBankHandler(
            HttpStatusCode.OK, true);

        using var factory = CreateFactory(bankHandler);
        using var client = CreateClient(factory);

        using var response = await client.PostAsJsonAsync(
            "/api/Payments", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, bankHandler.RequestCount);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal("Rejected",
            json.RootElement.GetProperty("paymentStatus").GetString());
    }

    [Fact]
    public async Task Returns503WhenBankIsUnavailable()
    {
        var bankHandler = new StubBankHandler(
            HttpStatusCode.ServiceUnavailable, false);

        using var factory = CreateFactory(bankHandler);
        using var client = CreateClient(factory);

        using var response = await client.PostAsJsonAsync(
            "/api/Payments", CreateRequest());

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable, response.StatusCode);

        Assert.Equal(1, bankHandler.RequestCount);
        Assert.Null(response.Headers.Location);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"amount\": {}}")]
    public async Task RejectsInvalidRequestBodyWithoutCallingBank(
        string body)
    {
        var bankHandler = new StubBankHandler(
            HttpStatusCode.OK, true);

        using var factory = CreateFactory(bankHandler);
        using var client = CreateClient(factory);

        using var content = new StringContent(
            body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(
            "/api/Payments", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, bankHandler.RequestCount);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal("Rejected",
            json.RootElement.GetProperty("paymentStatus").GetString());

        Assert.True(json.RootElement.TryGetProperty("errors", out _));
    }

    [Theory]
    [InlineData("amount", "\"1050\"")]
    [InlineData("expiryMonth", "\"01\"")]
    [InlineData("expiryYear", "\"2099\"")]
    [InlineData("amount", "10.50")]
    [InlineData("amount", "2147483648")]
    public async Task RejectsInvalidNumericFieldsWithoutCallingBank(
        string field, string value)
    {
        var request = CreateRequest();

        var payload = JsonSerializer.SerializeToNode(
            request,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!
            .AsObject();

        payload[field] = JsonNode.Parse(value);

        var bankHandler = new StubBankHandler(
            HttpStatusCode.OK, true);

        using var factory = CreateFactory(bankHandler);
        using var client = CreateClient(factory);

        using var content = new StringContent(
            payload.ToJsonString(),
            Encoding.UTF8,
            "application/json");

        using var response = await client.PostAsync(
            "/api/Payments", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, bankHandler.RequestCount);
        Assert.Null(response.Headers.Location);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal("Rejected",
            json.RootElement.GetProperty("paymentStatus").GetString());

        Assert.True(json.RootElement.TryGetProperty("errors", out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "{}")]
    [InlineData(HttpStatusCode.OK, "{}")]
    public async Task Returns502WhenBankResponseIsInvalid(
        HttpStatusCode statusCode, string body)
    {
        var bankHandler = new StubBankHandler(_ =>
            Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(
                    body, Encoding.UTF8, "application/json")
            }));

        using var factory = CreateFactory(bankHandler);
        using var client = CreateClient(factory);

        using var response = await client.PostAsJsonAsync(
            "/api/Payments", CreateRequest());

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(1, bankHandler.RequestCount);
        Assert.Null(response.Headers.Location);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.False(json.RootElement.TryGetProperty("status", out var status)
            && status.ValueKind == JsonValueKind.String);
    }

    [Fact]
    public async Task Returns504WhenBankTimesOutWithoutRetrying()
    {
        var bankHandler = new StubBankHandler(
            async cancellationToken =>
            {
                await Task.Delay(
                    Timeout.InfiniteTimeSpan, cancellationToken);

                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        using var factory = CreateFactory(
            bankHandler, TimeSpan.FromMilliseconds(250));

        using var client = CreateClient(factory);

        using var response = await client.PostAsJsonAsync(
            "/api/Payments", CreateRequest());

        Assert.Equal(
            HttpStatusCode.GatewayTimeout, response.StatusCode);

        Assert.Equal(1, bankHandler.RequestCount);
        Assert.Null(response.Headers.Location);
    }

    private static WebApplicationFactory<PaymentsController> CreateFactory(
        StubBankHandler bankHandler,
        TimeSpan? timeout = null)
    {
        return new WebApplicationFactory<PaymentsController>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.AddHttpClient<AcquiringBankClient>(client =>
                    {
                        if (timeout.HasValue)
                        {
                            client.Timeout = timeout.Value;
                        }
                    })
                    .ConfigurePrimaryHttpMessageHandler(
                        () => bankHandler);
                });
            });
    }

    private static HttpClient CreateClient(
        WebApplicationFactory<PaymentsController> factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
    }

    private static PostPaymentRequest CreateRequest()
    {
        var currencies = new[] { "GBP", "USD", "EUR" };
        var expiry = DateTime.UtcNow.AddYears(2);

        return new PostPaymentRequest
        {
            CardNumber = Random.Shared
                .NextInt64(1000000000000000, 10000000000000000)
                .ToString(CultureInfo.InvariantCulture),
            ExpiryMonth = expiry.Month,
            ExpiryYear = expiry.Year,
            Currency = currencies[Random.Shared.Next(currencies.Length)],
            Amount = Random.Shared.Next(1, 100000),
            Cvv = Random.Shared.Next(0, 1000)
                .ToString("D3", CultureInfo.InvariantCulture)
        };
    }

    private sealed class StubBankHandler : HttpMessageHandler
    {
        private readonly Func<CancellationToken,
            Task<HttpResponseMessage>> _handler;

        public int RequestCount { get; private set; }

        public StubBankHandler(
            HttpStatusCode statusCode, bool authorized)
            : this(_ => Task.FromResult(
                new HttpResponseMessage(statusCode)
                {
                    Content = JsonContent.Create(new
                    {
                        authorized
                    })
                }))
        {
        }

        public StubBankHandler(
            Func<CancellationToken,
                Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;

            return _handler(cancellationToken);
        }
    }
}