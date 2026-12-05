using System.Diagnostics;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Services;
using PaymentGateway.Api.Swagger;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.AllowInputFormatterExceptionMessages = false;
        options.JsonSerializerOptions.NumberHandling =
            JsonNumberHandling.Strict;
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        var defaultFactory = options.InvalidModelStateResponseFactory;

        options.InvalidModelStateResponseFactory = context =>
        {
            var result = defaultFactory(context);

            if (result is ObjectResult
                {
                    Value: ValidationProblemDetails problem
                })
            {
                problem.Title = "Payment rejected";
                problem.Extensions["paymentStatus"] = "Rejected";

                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILogger<Program>>();

                var traceId = Activity.Current?.Id
                    ?? context.HttpContext.TraceIdentifier;

                logger.LogInformation(
                    "Payment rejected due to invalid request body. ErrorCount: {ErrorCount}. TraceId: {TraceId}",
                    context.ModelState.ErrorCount,
                    traceId);
            }

            return result;
        };
    });

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.OperationFilter<PaymentResponsesOperationFilter>();
});

builder.Services.AddHealthChecks();

builder.Services.AddSingleton<PaymentsRepository>();
builder.Services.AddScoped<PaymentService>();

builder.Services.AddHttpClient<AcquiringBankClient>(client =>
{
    var baseUrl = builder.Configuration["AcquiringBank:BaseUrl"]
        ?? throw new InvalidOperationException(
            "Acquiring bank URL is not configured.");

    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(5);
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    var stopwatch = Stopwatch.StartNew();
    var traceId = Activity.Current?.Id
        ?? context.TraceIdentifier;

    await next(context);

    if (context.Response.StatusCode >= 400
        && context.Response.StatusCode < 500)
    {
        app.Logger.LogInformation(
            "HTTP {Method} completed with status {StatusCode} in {ElapsedMs} ms. TraceId: {TraceId}",
            context.Request.Method,
            context.Response.StatusCode,
            stopwatch.ElapsedMilliseconds,
            traceId);
    }
});

app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();