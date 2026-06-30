using System;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OktaSamlIntegration.Core.Exceptions;

namespace OktaSamlIntegration.Web.Middleware
{
    public class SamlExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<SamlExceptionMiddleware> _logger;

        public SamlExceptionMiddleware(RequestDelegate next, ILogger<SamlExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (SamlValidationException ex)
            {
                _logger.LogError(ex, "SAML Validation Exception caught by middleware: {Message} [Code: {Code}]", ex.Message, ex.ErrorCode);
                await HandleExceptionAsync(context, ex.Message, ex.ErrorCode, StatusCodes.Status401Unauthorized);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception occurred during authentication flow.");
                await HandleExceptionAsync(context, "An unexpected authentication error occurred.", "INTERNAL_AUTH_ERROR", StatusCodes.Status500InternalServerError);
            }
        }

        private static Task HandleExceptionAsync(HttpContext context, string message, string errorCode, int statusCode)
        {
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = statusCode;

            var errorResponse = new
            {
                Title = "Authentication Failure",
                Message = message,
                ErrorCode = errorCode,
                Timestamp = DateTime.UtcNow,
                CorrelationId = Guid.NewGuid().ToString("D").Substring(0, 8).ToUpper()
            };

            string json = JsonSerializer.Serialize(errorResponse);
            return context.Response.WriteAsync(json);
        }
    }
}
