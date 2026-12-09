using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public enum CredentialFailureReason
{
    InvalidCredentials,
    AccountPassive,
    LockedOut
}

public sealed record CredentialVerificationResult(
    bool Succeeded,
    int? UserId,
    CredentialFailureReason? FailureReason);

public interface IStudentVerificationService
{
    Task<CredentialVerificationResult> VerifyAsync(
        string identifier,
        string password,
        CancellationToken ct = default);
}

public sealed class LocalStudentVerificationService(
    AppDbContext db,
    UserManager<AppUser> userManager) : IStudentVerificationService
{
    public async Task<CredentialVerificationResult> VerifyAsync(
        string identifier,
        string password,
        CancellationToken ct = default)
    {
        var trimmed = identifier.Trim();

        AppUser? user = trimmed.Contains('@')
            ? await userManager.FindByEmailAsync(trimmed)
            : await db.Users.FirstOrDefaultAsync(u => u.StudentNumber == trimmed, ct);

        if (user is null)
        {
            return new CredentialVerificationResult(false, null, CredentialFailureReason.InvalidCredentials);
        }

        if (user.AccountStatus == AccountStatus.Passive)
        {
            return new CredentialVerificationResult(false, null, CredentialFailureReason.AccountPassive);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return new CredentialVerificationResult(false, null, CredentialFailureReason.LockedOut);
        }

        var passwordValid = await userManager.CheckPasswordAsync(user, password);
        if (!passwordValid)
        {
            await userManager.AccessFailedAsync(user);
            var isLockedOut = await userManager.IsLockedOutAsync(user);
            var reason = isLockedOut
                ? CredentialFailureReason.LockedOut
                : CredentialFailureReason.InvalidCredentials;
            return new CredentialVerificationResult(false, null, reason);
        }

        if (await userManager.GetAccessFailedCountAsync(user) > 0)
        {
            await userManager.ResetAccessFailedCountAsync(user);
        }

        return new CredentialVerificationResult(true, user.Id, null);
    }
}
