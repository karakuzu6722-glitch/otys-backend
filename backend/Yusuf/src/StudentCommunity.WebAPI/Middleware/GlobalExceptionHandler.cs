using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.WebAPI.Errors;

namespace StudentCommunity.WebAPI.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        ApiErrorResponse response;

        switch (exception)
        {
            case ValidationFailedException validationEx:
                response = new ApiErrorResponse(
                    validationEx.StatusCode,
                    validationEx.Code,
                    validationEx.Message,
                    validationEx.Errors.Count > 0 ? validationEx.Errors : null,
                    traceId);
                break;

            case BusinessException businessEx:
                response = new ApiErrorResponse(
                    businessEx.StatusCode,
                    businessEx.Code,
                    businessEx.Message,
                    null,
                    traceId);
                break;

            case DbUpdateConcurrencyException:
                response = new ApiErrorResponse(
                    StatusCodes.Status409Conflict,
                    ErrorCodes.ConcurrencyConflict,
                    ErrorMessages.ConcurrencyConflict,
                    null,
                    traceId);
                break;

            case DbUpdateException:
                // Benzersiz indeks ihlali gibi veri çakışmaları; ayrıntı yalnızca loglanır (NFR-08).
                logger.LogWarning(exception, "Veri çakışması. TraceId: {TraceId}", traceId);
                response = new ApiErrorResponse(
                    StatusCodes.Status409Conflict,
                    ErrorCodes.DataConflict,
                    ErrorMessages.DataConflict,
                    null,
                    traceId);
                break;

            default:
                logger.LogError(exception, "Beklenmeyen bir hata oluştu. TraceId: {TraceId}", traceId);
                response = new ApiErrorResponse(
                    StatusCodes.Status500InternalServerError,
                    ErrorCodes.InternalError,
                    ErrorMessages.InternalError,
                    null,
                    traceId);
                break;
        }

        httpContext.Response.StatusCode = response.Status;
        httpContext.Response.ContentType = "application/json; charset=utf-8";
        await httpContext.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions), cancellationToken);
        return true;
    }
}
