using System.Security.Claims;
using StudentCommunity.Business.Exceptions;

namespace StudentCommunity.WebAPI.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(value) || !int.TryParse(value, out var userId))
        {
            throw new AuthenticationFailedException(ErrorCodes.Unauthorized, ErrorMessages.Unauthorized);
        }

        return userId;
    }
}
