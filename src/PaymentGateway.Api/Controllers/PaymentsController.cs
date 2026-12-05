using System.Diagnostics;
using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;
using PaymentGateway.Api.Validators;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : Controller
{
    private readonly PaymentsRepository _paymentsRepository;
    private readonly PaymentService _paymentService;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(
        PaymentsRepository paymentsRepository,
        PaymentService paymentService,
        ILogger<PaymentsController> logger)
    {
        _paymentsRepository = paymentsRepository;
        _paymentService = paymentService;
        _logger = logger;
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GetPaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public ActionResult<GetPaymentResponse> GetPayment(Guid id)
    {
        var payment = _paymentsRepository.Get(id);

        if (payment is null)
        {
            return NotFound();
        }

        var response = new GetPaymentResponse
        {
            Id = payment.Id,
            Status = payment.Status,
            CardNumberLastFour = payment.CardNumberLastFour,
            ExpiryMonth = payment.ExpiryMonth,
            ExpiryYear = payment.ExpiryYear,
            Currency = payment.Currency,
            Amount = payment.Amount
        };

        return Ok(response);
    }

    [HttpPost]
    [ProducesResponseType(typeof(PostPaymentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout, "application/problem+json")]
    public async Task<ActionResult<PostPaymentResponse>> ProcessPaymentAsync(
        PostPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var traceId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var errors = PaymentRequestValidator.Validate(request, today);

        if (errors.Count > 0)
        {
            _logger.LogInformation(
                "Payment rejected with {ErrorCount} invalid fields. TraceId: {TraceId}",
                errors.Count,
                traceId);

            return BadRequest(new ValidationProblemDetails(errors)
            {
                Title = "Payment rejected",
                Status = StatusCodes.Status400BadRequest,
                Extensions =
                {
                    ["paymentStatus"] = "Rejected",
                    ["traceId"] = traceId
                }
            });
        }

        try
        {
            var payment = await _paymentService.ProcessPaymentAsync(
                request, cancellationToken);

            var response = new PostPaymentResponse
            {
                Id = payment.Id,
                Status = payment.Status,
                CardNumberLastFour = payment.CardNumberLastFour,
                ExpiryMonth = payment.ExpiryMonth,
                ExpiryYear = payment.ExpiryYear,
                Currency = payment.Currency,
                Amount = payment.Amount
            };

            _logger.LogInformation(
                "Payment {PaymentId} processed with status {PaymentStatus} in {ElapsedMs} ms. TraceId: {TraceId}",
                payment.Id,
                payment.Status,
                stopwatch.ElapsedMilliseconds,
                traceId);

            return CreatedAtAction(
                nameof(GetPayment),
                new { id = payment.Id },
                response);
        }
        catch (HttpRequestException exception)
            when (exception.StatusCode == HttpStatusCode.ServiceUnavailable)
        {
            _logger.LogWarning(
                "Acquiring bank unavailable after {ElapsedMs} ms. BankStatusCode: {BankStatusCode}. TraceId: {TraceId}",
                stopwatch.ElapsedMilliseconds,
                (int)HttpStatusCode.ServiceUnavailable,
                traceId);

            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "The acquiring bank is unavailable.");
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError(
                "Acquiring bank communication failed after {ElapsedMs} ms. BankStatusCode: {BankStatusCode}. TraceId: {TraceId}",
                stopwatch.ElapsedMilliseconds,
                (int?)exception.StatusCode,
                traceId);

            return Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "Communication with the acquiring bank failed.");
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Acquiring bank request timed out after {ElapsedMs} ms. TraceId: {TraceId}",
                stopwatch.ElapsedMilliseconds,
                traceId);

            return Problem(
                statusCode: StatusCodes.Status504GatewayTimeout,
                title: "The acquiring bank did not respond in time.");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Payment request cancelled by the client after {ElapsedMs} ms. TraceId: {TraceId}",
                stopwatch.ElapsedMilliseconds,
                traceId);

            throw;
        }
        catch (JsonException)
        {
            _logger.LogError(
                "Acquiring bank returned an invalid response after {ElapsedMs} ms. TraceId: {TraceId}",
                stopwatch.ElapsedMilliseconds,
                traceId);

            return Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "The acquiring bank returned an invalid response.");
        }
    }
}