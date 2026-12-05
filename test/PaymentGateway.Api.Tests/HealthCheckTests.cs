using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;

using PaymentGateway.Api.Controllers;

namespace PaymentGateway.Api.Tests;

public class HealthCheckTests
{
    [Fact]
    public async Task ReturnsHealthyWhenApplicationIsRunning()
    {
        using var factory =
            new WebApplicationFactory<PaymentsController>();

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal("Healthy", body);
    }
}