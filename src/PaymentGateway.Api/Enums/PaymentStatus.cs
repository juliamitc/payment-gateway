namespace PaymentGateway.Api.Models;

using System.Text.Json.Serialization;

[JsonConverter(typeof(JsonStringEnumConverter<PaymentStatus>))]
public enum PaymentStatus
{
    Authorized,
    Declined,
    Rejected
}