using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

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
        using var client = factory.CreateClient(
    new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost")
    });

        var response = await client.PostAsJsonAsync(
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

        Assert.False(payment.TryGetProperty("cardNumber", out _));
        Assert.False(payment.TryGetProperty("cvv", out _));

        Assert.NotNull(response.Headers.Location);

        var getResponse = await client.GetAsync(
            response.Headers.Location!);

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var storedPayment = await getResponse.Content
            .ReadFromJsonAsync<PostPaymentResponse>();

        Assert.NotNull(storedPayment);
        Assert.Equal(payment.GetProperty("id").GetGuid(),
            storedPayment!.Id);
        Assert.Equal(expectedStatus, storedPayment.Status.ToString());
        Assert.Equal(request.Amount, storedPayment.Amount);
        Assert.Equal(request.Currency, storedPayment.Currency);
    }

    [Fact]
    public async Task RejectsInvalidPaymentWithoutCallingBank()
    {
        var request = CreateRequest();
        request.Amount = -request.Amount!.Value;

        var bankHandler = new StubBankHandler(
            HttpStatusCode.OK, true);

        using var factory = CreateFactory(bankHandler);
        using var client = factory.CreateClient(
    new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost")
    });

        var response = await client.PostAsJsonAsync(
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
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        var response = await client.PostAsJsonAsync(
            "/api/Payments", CreateRequest());

        Assert.Equal(
            HttpStatusCode.ServiceUnavailable, response.StatusCode);

        Assert.Equal(1, bankHandler.RequestCount);
        Assert.Null(response.Headers.Location);
    }

    private static WebApplicationFactory<PaymentsController> CreateFactory(
        StubBankHandler bankHandler)
    {
        return new WebApplicationFactory<PaymentsController>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.AddHttpClient<AcquiringBankClient>()
                        .ConfigurePrimaryHttpMessageHandler(
                            () => bankHandler);
                });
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
        private readonly HttpStatusCode _statusCode;
        private readonly bool _authorized;

        public int RequestCount { get; private set; }

        public StubBankHandler(
            HttpStatusCode statusCode, bool authorized)
        {
            _statusCode = statusCode;
            _authorized = authorized;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;

            return Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                Content = JsonContent.Create(new
                {
                    authorized = _authorized
                })
            });
        }
    }
}