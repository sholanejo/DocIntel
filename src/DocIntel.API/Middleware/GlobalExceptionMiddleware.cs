using System.Net;
using System.Text.Json;
using DocIntel.Domain.Exceptions;

namespace DocIntel.API.Middleware;

public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            var (statusCode, message) = ex switch
            {
                DocumentDomainException domainEx => (HttpStatusCode.BadRequest, domainEx.Message),
                InvalidOperationException opEx => (HttpStatusCode.BadRequest, opEx.Message),
                FileNotFoundException => (HttpStatusCode.NotFound, "File not found."),
                HttpRequestException httpEx => (HttpStatusCode.BadGateway, $"LLM provider error: {httpEx.Message}"),
                _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred.")
            };

            if (statusCode == HttpStatusCode.InternalServerError)
                logger.LogError(ex, "Unhandled exception");

            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)statusCode;

            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                status = (int)statusCode,
                error = message,
                traceId = context.TraceIdentifier
            }));
        }
    }
}
