using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.WebAPI.Errors;
using StudentCommunity.WebAPI.Middleware;

namespace StudentCommunity.WebAPI.Extensions;

public static class ErrorHandlingExtensions
{
    public static IServiceCollection AddApiControllersWithErrorHandling(this IServiceCollection services)
    {
        services
            .AddControllers(options =>
            {
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    // Alan zorunluluğu servislerde Türkçe denetlenir; buraya yalnızca biçim/tip (JSON ayrıştırma,
                    // model bağlama) hataları düşer. Ayrıştırıcının İngilizce teknik mesajı istemciye yansıtılmaz (NFR-08).
                    var errors = context.ModelState
                        .Where(kvp => kvp.Value?.Errors.Count > 0)
                        .GroupBy(kvp => ToCamelCaseField(kvp.Key))
                        .ToDictionary(
                            g => g.Key,
                            _ => new[] { "Geçersiz değer veya biçim." });

                    var traceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
                    var payload = new ApiErrorResponse(
                        StatusCodes.Status400BadRequest,
                        ErrorCodes.ValidationFailed,
                        ErrorMessages.ValidationFailed,
                        errors.Count > 0 ? errors : null,
                        traceId);

                    return new BadRequestObjectResult(payload);
                };
            });

        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        return services;
    }

    private static string ToCamelCaseField(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return "request";
        }

        var cleaned = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        if (cleaned.Length == 0 || cleaned == "$")
        {
            return "request";
        }

        return char.ToLowerInvariant(cleaned[0]) + cleaned[1..];
    }
}
