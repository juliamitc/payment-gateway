using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests.Services;

public class AcquiringBankClientTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReturnsBankAuthorizationResult(bool authorized)
    {
        var request = CreateRequest();

        using var httpClient = CreateHttpClient(async (message, cancellationToken) =>
        {
            Assert.Equal(HttpMethod.Post, message.Method);
            Assert.Equal("/payments", message.RequestUri!.AbsolutePath);

            var body = await message.Content!
                .ReadAsStringAsync(cancellationToken);

            using var json = JsonDocument.Parse(body);
            var payload = json.RootElement;

            Assert.Equal(request.CardNumber,
                payload.GetProperty("card_number").GetString());
            Assert.Equal(request.ExpiryDate,
                payload.GetProperty("expiry_date").GetString());
            Assert.Equal(request.Currency,
                payload.GetProperty("currency").GetString());
            Assert.Equal(request.Amount,
                payload.GetProperty("amount").GetInt32());
            Assert.Equal(request.Cvv,
                payload.GetProperty("cvv").GetString());

            var response = JsonSerializer.Serialize(new
            {
                authorized,
                authorization_code = authorized
                    ? Guid.NewGuid().ToString()
                    : string.Empty
            });

            return CreateResponse(HttpStatusCode.OK, response);
        });

        var bankClient = new AcquiringBankClient(httpClient);

        var result = await bankClient.AuthorizeAsync(request);

        Assert.Equal(authorized, result);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task ThrowsWhenBankReturnsHttpError(HttpStatusCode statusCode)
    {
        using var httpClient = CreateHttpClient((_, _) =>
            Task.FromResult(CreateResponse(statusCode, "{}")));

        var bankClient = new AcquiringBankClient(httpClient);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => bankClient.AuthorizeAsync(CreateRequest()));

        Assert.Equal(statusCode, exception.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("invalid json")]
    public async Task ThrowsWhenBankReturnsInvalidResponse(string body)
    {
        using var httpClient = CreateHttpClient((_, _) =>
            Task.FromResult(CreateResponse(HttpStatusCode.OK, body)));

        var bankClient = new AcquiringBankClient(httpClient);

        await Assert.ThrowsAnyAsync<JsonException>(
            () => bankClient.AuthorizeAsync(CreateRequest()));
    }

    private static BankPaymentRequest CreateRequest()
    {
        var currencies = new[] { "GBP", "USD", "EUR" };

        return new BankPaymentRequest
        {
            CardNumber = Random.Shared
                .NextInt64(1000000000000000, 10000000000000000)
                .ToString(CultureInfo.InvariantCulture),
            ExpiryDate = new DateTime(2028, Random.Shared.Next(1, 13), 1)
                .ToString("MM/yyyy", CultureInfo.InvariantCulture),
            Currency = currencies[Random.Shared.Next(currencies.Length)],
            Amount = Random.Shared.Next(1, 100000),
            Cvv = Random.Shared.Next(0, 1000)
                .ToString("D3", CultureInfo.InvariantCulture)
        };
    }

    private static HttpClient CreateHttpClient(
        Func<HttpRequestMessage, CancellationToken,
            Task<HttpResponseMessage>> handler)
    {
        return new HttpClient(new StubHttpMessageHandler(handler))
        {
            BaseAddress = new Uri("http://localhost:8080/")
        };
    }

    private static HttpResponseMessage CreateResponse(
        HttpStatusCode statusCode, string body)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(
                body, Encoding.UTF8, "application/json")
        };
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken,
            Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(
            Func<HttpRequestMessage, CancellationToken,
                Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return _handler(request, cancellationToken);
        }
    }
}