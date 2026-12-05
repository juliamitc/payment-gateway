using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;

using PaymentGateway.Api.Controllers;

using Swashbuckle.AspNetCore.SwaggerGen;

namespace PaymentGateway.Api.Swagger;

public sealed class PaymentResponsesOperationFilter : IOperationFilter
{
    public void Apply(
        OpenApiOperation operation,
        OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType != typeof(PaymentsController))
        {
            return;
        }

        foreach (var response in operation.Responses)
        {
            switch (response.Key)
            {
                case "400":
                    SetProblemResponse(
                        response.Value,
                        typeof(ValidationProblemDetails),
                        context);
                    break;

                case "404":
                case "415":
                case "502":
                case "503":
                case "504":
                    SetProblemResponse(
                        response.Value,
                        typeof(ProblemDetails),
                        context);
                    break;

                case "200":
                case "201":
                    response.Value.Content.Remove("text/plain");
                    break;
            }
        }
    }

    private static void SetProblemResponse(
        OpenApiResponse response,
        Type responseType,
        OperationFilterContext context)
    {
        response.Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/problem+json"] = new OpenApiMediaType
            {
                Schema = context.SchemaGenerator.GenerateSchema(
                    responseType,
                    context.SchemaRepository)
            }
        };
    }
}