using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Validators;

public static class PaymentRequestValidator
{
    public static Dictionary<string, string[]> Validate(
        PostPaymentRequest request, DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();

        if (!IsValidNumericString(request.CardNumber, 14, 19))
        {
            errors[nameof(request.CardNumber)] =
                new[] { "Card number must contain between 14 and 19 digits." };
        }

        if (request.ExpiryMonth is not (>= 1 and <= 12))
        {
            errors[nameof(request.ExpiryMonth)] =
                new[] { "Expiry month must be between 1 and 12." };
        }

        if (request.ExpiryYear is not int year ||
            year < today.Year || year > 9999)
        {
            errors[nameof(request.ExpiryYear)] =
                new[] { "Expiry year must be a valid current or future year." };
        }
        else if (year == today.Year &&
                 request.ExpiryMonth is int month &&
                 month >= 1 && month <= 12 &&
                 month < today.Month)
        {
            errors[nameof(request.ExpiryYear)] =
                new[] { "The card has expired." };
        }

        if (request.Currency is not ("GBP" or "USD" or "EUR"))
        {
            errors[nameof(request.Currency)] =
                new[] { "Currency must be GBP, USD or EUR." };
        }

        if (request.Amount is not > 0)
        {
            errors[nameof(request.Amount)] =
                new[] { "Amount must be greater than zero." };
        }

        if (!IsValidNumericString(request.Cvv, 3, 4))
        {
            errors[nameof(request.Cvv)] =
                new[] { "CVV must contain 3 or 4 digits." };
        }

        return errors;
    }

    private static bool IsValidNumericString(
        string? value, int minLength, int maxLength)
    {
        return value is not null &&
               value.Length >= minLength &&
               value.Length <= maxLength &&
               value.All(char.IsAsciiDigit);
    }
}