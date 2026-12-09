using Microsoft.AspNetCore.Identity;
using StudentCommunity.Business.Dtos.Auth;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities;

namespace StudentCommunity.Business.Services;

public interface IPasswordService
{
    Task ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default);
}

public sealed class PasswordService(UserManager<AppUser> userManager) : IPasswordService
{
    public async Task ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
        {
            errors["currentPassword"] = ["Mevcut parola zorunludur."];
        }

        if (string.IsNullOrWhiteSpace(request.NewPassword))
        {
            errors["newPassword"] = ["Yeni parola zorunludur."];
        }

        if (string.IsNullOrWhiteSpace(request.ConfirmNewPassword))
        {
            errors["confirmNewPassword"] = ["Yeni parola tekrarı zorunludur."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors);
        }

        if (!string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
        {
            throw new ValidationFailedException(
                ErrorCodes.PasswordConfirmationMismatch,
                ErrorMessages.PasswordConfirmationMismatch);
        }

        if (string.Equals(request.NewPassword, request.CurrentPassword, StringComparison.Ordinal))
        {
            throw new ValidationFailedException(
                ErrorCodes.PasswordSameAsOld,
                ErrorMessages.PasswordSameAsOld);
        }

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException(ErrorCodes.UserNotFound, ErrorMessages.UserNotFound);

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword!, request.NewPassword!);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => string.Equals(e.Code, "PasswordMismatch", StringComparison.Ordinal)))
            {
                throw new ValidationFailedException(
                    ErrorCodes.CurrentPasswordInvalid,
                    ErrorMessages.CurrentPasswordInvalid);
            }

            throw new ValidationFailedException(
                ErrorCodes.PasswordPolicyViolation,
                ErrorMessages.PasswordPolicyViolation);
        }
    }
}
