using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Topluluk.Business.Abstractions;
using Topluluk.Business.Common;

namespace Topluluk.WebApi.Infrastructure;

/// <summary>GEÇİCİ — Abidin'in ICurrentUser uygulaması gelince silinir.</summary>
public sealed class TemporaryHttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public int? UserId =>
        int.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public bool IsInRole(string role) => User?.IsInRole(role) == true;
}

/// <summary>
/// GEÇİCİ — Ahmet Yusuf'un genel hata katmanı (NFR-08) gelince silinir.
/// Tipli exception'ları HTTP koduna çevirir; yanıt gövdesi { message } ve hiçbir teknik ayrıntı içermez.
/// </summary>
public sealed class TemporaryAppExceptionFilter(ILogger<TemporaryAppExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var (status, message) = context.Exception switch
        {
            NotFoundException e => (StatusCodes.Status404NotFound, e.Message),
            ForbiddenException e => (StatusCodes.Status403Forbidden, e.Message),
            ValidationException e => (StatusCodes.Status400BadRequest, e.Message),
            BusinessRuleException e => (StatusCodes.Status409Conflict, e.Message),
            TechnicalException e => (StatusCodes.Status500InternalServerError, e.Message),
            _ => (StatusCodes.Status500InternalServerError, Messages.TechnicalError),
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(context.Exception, "İşlem hatası"); // teknik ayrıntı yalnızca günlükte

        context.Result = new ObjectResult(new { message }) { StatusCode = status };
        context.ExceptionHandled = true;
    }
}
