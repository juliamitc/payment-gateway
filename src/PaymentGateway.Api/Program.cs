using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.AllowInputFormatterExceptionMessages = false;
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
            }

            return result;
        };
    });

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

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

app.UseAuthorization();

app.MapControllers();

app.Run();