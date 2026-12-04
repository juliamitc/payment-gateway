using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Validators;

namespace PaymentGateway.Api.Tests.Validators;

public class PaymentRequestValidatorTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    [Theory]
    [InlineData(14, 3, "GBP")]
    [InlineData(16, 4, "USD")]
    [InlineData(19, 3, "EUR")]
    public void AcceptsValidPaymentRequest(
        int cardNumberLength, int cvvLength, string currency)
    {
        var request = CreateValidRequest();
        request.CardNumber = GenerateDigits(cardNumberLength);
        request.Cvv = "0" + GenerateDigits(cvvLength - 1);
        request.Currency = currency;

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Empty(errors);
    }

    [Fact]
    public void RejectsRequestWithMissingFields()
    {
        var request = new PostPaymentRequest();

        var errors = PaymentRequestValidator.Validate(request, Today);

        var expectedFields = new[]
        {
            nameof(request.CardNumber),
            nameof(request.ExpiryMonth),
            nameof(request.ExpiryYear),
            nameof(request.Currency),
            nameof(request.Amount),
            nameof(request.Cvv)
        };

        Assert.Equal(expectedFields.Length, errors.Count);

        Assert.All(expectedFields,
            field => Assert.Contains(field, errors.Keys));
    }

    [Theory]
    [InlineData(13)]
    [InlineData(20)]
    public void RejectsInvalidCardNumberLength(int length)
    {
        var request = CreateValidRequest();
        request.CardNumber = GenerateDigits(length);

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Contains(nameof(request.CardNumber), errors.Keys);
    }

    [Theory]
    [InlineData('A')]
    [InlineData('１')]
    public void RejectsNonAsciiDigitInCardNumber(char invalidCharacter)
    {
        var request = CreateValidRequest();
        request.CardNumber = GenerateDigits(15) + invalidCharacter;

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Contains(nameof(request.CardNumber), errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void RejectsInvalidExpiryMonth(int month)
    {
        var request = CreateValidRequest();
        request.ExpiryMonth = month;

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Contains(nameof(request.ExpiryMonth), errors.Keys);
    }

    [Theory]
    [InlineData(12, 2025)]
    [InlineData(5, 2026)]
    public void RejectsExpiredCard(int month, int year)
    {
        var request = CreateValidRequest();
        request.ExpiryMonth = month;
        request.ExpiryYear = year;

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Contains(nameof(request.ExpiryYear), errors.Keys);
    }

    [Fact]
    public void AcceptsCardExpiringInCurrentMonth()
    {
        var request = CreateValidRequest();
        request.ExpiryMonth = Today.Month;
        request.ExpiryYear = Today.Year;

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("BRL")]
    [InlineData("gbp")]
    public void RejectsUnsupportedCurrency(string currency)
    {
        var request = CreateValidRequest();
        request.Currency = currency;

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Contains(nameof(request.Currency), errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectsNonPositiveAmount(int amount)
    {
        var request = CreateValidRequest();
        request.Amount = amount;

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Contains(nameof(request.Amount), errors.Keys);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(5, false)]
    [InlineData(3, true)]
    public void RejectsInvalidCvv(int length, bool containsLetter)
    {
        var request = CreateValidRequest();

        request.Cvv = containsLetter
            ? GenerateDigits(length - 1) + "A"
            : GenerateDigits(length);

        var errors = PaymentRequestValidator.Validate(request, Today);

        Assert.Contains(nameof(request.Cvv), errors.Keys);
    }

    private static PostPaymentRequest CreateValidRequest()
    {
        var currencies = new[] { "GBP", "USD", "EUR" };

        return new PostPaymentRequest
        {
            CardNumber = GenerateDigits(Random.Shared.Next(14, 20)),
            ExpiryMonth = Random.Shared.Next(1, 13),
            ExpiryYear = Today.Year + Random.Shared.Next(1, 6),
            Currency = currencies[Random.Shared.Next(currencies.Length)],
            Amount = Random.Shared.Next(1, int.MaxValue),
            Cvv = GenerateDigits(Random.Shared.Next(3, 5))
        };
    }

    private static string GenerateDigits(int length)
    {
        var digits = new char[length];

        for (var i = 0; i < length; i++)
        {
            digits[i] = (char)('0' + Random.Shared.Next(10));
        }

        return new string(digits);
    }
}