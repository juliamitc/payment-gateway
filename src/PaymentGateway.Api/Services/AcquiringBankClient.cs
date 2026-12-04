using System.Net.Http.Json;
using System.Text.Json;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services;

public sealed class AcquiringBankClient
{
    private readonly HttpClient _httpClient;

    public AcquiringBankClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<bool> AuthorizeAsync(
        BankPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "payments", request, cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<BankPaymentResponse>(
                cancellationToken: cancellationToken);

        if (result?.Authorized is not bool authorized)
        {
            throw new JsonException(
                "The bank returned an invalid payment response.");
        }

        return authorized;
    }
}